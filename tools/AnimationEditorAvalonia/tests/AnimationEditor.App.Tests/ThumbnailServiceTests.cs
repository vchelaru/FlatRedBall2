using AnimationEditor.Core.Rendering;
using System.Collections.Generic;
using System;
using System.IO;
using AnimationEditor.App.Services;
using AnimationEditor.Core.CommandsAndState;
using Avalonia.Headless.XUnit;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.App.Tests;

/// <summary>
/// Issue #261: <see cref="ThumbnailService.RenderFrameThumbnail"/> crops a frame region out
/// of a sprite sheet and scales it for the tree preview icon. It must (a) bake at the
/// requested size so the icon is not upscaled and blurry, (b) isolate the region so the
/// sampler does not bleed in neighbouring frames, and (c) pick its sampler from the scale
/// (issue #1013): nearest-neighbour ("point") when magnifying so game art stays crisp,
/// filtered when minifying so a large frame does not alias into noise.
///
/// These tests drive the pure SkiaSharp core directly with in-memory <see cref="SKBitmap"/>
/// sources — no file I/O, no PNG decode, no Avalonia bitmap wrapping — so they are
/// deterministic across platforms (the headless Linux CI runner included).
/// </summary>
public class ThumbnailServiceTests
{
    /// <summary>A frame showing the top-left <paramref name="width"/>x<paramref name="height"/> pixels of its source.</summary>
    private static AnimationFrameSave Frame(int width, int height, bool flipH = false, bool flipV = false)
        => new()
        {
            RightCoordinate = width, BottomCoordinate = height,
            FlipHorizontal  = flipH, FlipVertical     = flipV,
        };

    /// <summary>A sheet of alternating 1px black/white pixels — the worst case for a downscale,
    /// since any sampler that keeps one texel per destination pixel returns a solid colour.</summary>
    private static SKBitmap CheckerSheet(int size)
    {
        var bm = new SKBitmap(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                bm.SetPixel(x, y, (x + y) % 2 == 0 ? SKColors.Black : SKColors.White);
        return bm;
    }

    /// <summary>A sprite sheet whose left half is <paramref name="left"/> and right half <paramref name="right"/>.</summary>
    private static SKBitmap SplitSheet(int width, int height, SKColor left, SKColor right)
    {
        var bm = new SKBitmap(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                bm.SetPixel(x, y, x < width / 2 ? left : right);
        return bm;
    }

    [Fact]
    public void RenderFrameThumbnail_SquareSource_BakesAtTheRequestedSize()
    {
        // Regression (#261): the chain preview was baked at 14px then shown larger — blurry.
        // A square source asked for 56×56 must come back 56×56, never tiny.
        using var source = new SKBitmap(64, 64);
        source.Erase(SKColors.Red);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(64, 64), default, FrameScale.One, 56, 56);

        Assert.NotNull(thumb);
        Assert.Equal(56, thumb!.Width);
        Assert.Equal(56, thumb.Height);
    }

    [Fact]
    public void RenderFrameThumbnail_CroppingOneRegion_DoesNotBleedTheNeighbouringRegion()
    {
        // Left half red, right half blue. Cropping exactly the left half must yield pure red —
        // no blue pulled in from across the seam.
        using var source = SplitSheet(16, 8, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(
            source, Frame(8, 8), default, FrameScale.One, 56, 56);

        Assert.NotNull(thumb);
        for (int y = 0; y < thumb!.Height; y++)
            for (int x = 0; x < thumb.Width; x++)
            {
                var p = thumb.GetPixel(x, y);
                if (p.Alpha == 0) continue;
                Assert.True(p.Red >= p.Blue,
                    $"Pixel ({x},{y}) = {p} — blue from the neighbouring region bled into the red crop.");
            }
    }

    [Fact]
    public void RenderFrameThumbnail_UsesPointSampling_SoUpscaledArtStaysCrisp()
    {
        // A 2×1 red|blue source upscaled hugely must stay a hard seam — linear filtering
        // would smear a band of blended pixels across the middle.
        using var source = SplitSheet(2, 1, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(2, 1), default, FrameScale.One, 40, 40);

        Assert.NotNull(thumb);
        for (int y = 0; y < thumb!.Height; y++)
            for (int x = 0; x < thumb.Width; x++)
            {
                var p = thumb.GetPixel(x, y);
                if (p.Alpha == 0) continue;
                bool pureRed  = p is { Red: > 200, Blue: < 55 };
                bool pureBlue = p is { Blue: > 200, Red: < 55 };
                Assert.True(pureRed || pureBlue,
                    $"Pixel ({x},{y}) = {p} — point sampling should leave a hard seam, not a blended pixel.");
            }
    }

    // -- Fractional-magnification band tests (Issue #1014) -------------------
    //
    // Between roughly 1.1x and 1.9x, nearest-neighbour gives source pixels uneven destination
    // widths (some 1px, some 2px), which reads as visible unevenness. SelectSampling filters in
    // that band while keeping exact/near-integer magnification (1x, 2x, ...) crisp.

    [Fact]
    public void RenderFrameThumbnail_FractionalMagnificationInBand_BlendsAcrossTheSeam()
    {
        // 40px red|blue source magnified to 60px (scale = 1.5x, inside the 1.1-1.9 band) must
        // blend at the seam instead of leaving a hard red/blue edge like point sampling would.
        using var source = SplitSheet(40, 2, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(40, 2), default, FrameScale.One, 60, 1000);

        Assert.NotNull(thumb);
        var middle = thumb!.GetPixel(thumb.Width / 2, 0);
        Assert.True(middle.Red > 40 && middle.Blue > 40,
            $"Seam pixel {middle} at 1.5x magnification should be a red/blue blend, not a hard edge.");
    }

    [Fact]
    public void RenderFrameThumbnail_MagnificationJustBelowBand_StaysCrisp()
    {
        // 40px source magnified to 42px (scale = 1.05x) sits below the 1.1x band floor and must
        // stay point-sampled — no blending near 1x.
        using var source = SplitSheet(40, 2, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(40, 2), default, FrameScale.One, 42, 1000);

        Assert.NotNull(thumb);
        AssertNoBlendedPixels(thumb!, "1.05x magnification");
    }

    [Fact]
    public void RenderFrameThumbnail_MagnificationJustAboveBand_StaysCrisp()
    {
        // 40px source magnified to 78px (scale = 1.95x) sits above the 1.9x band ceiling and must
        // stay point-sampled — no needless blur just because 2x is close.
        using var source = SplitSheet(40, 2, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(40, 2), default, FrameScale.One, 78, 1000);

        Assert.NotNull(thumb);
        AssertNoBlendedPixels(thumb!, "1.95x magnification");
    }

    [Fact]
    public void RenderFrameThumbnail_ExactDoubleMagnification_StaysCrisp()
    {
        // Exactly 2x is an integer magnification and must stay point-sampled even though it
        // borders the filtered band.
        using var source = SplitSheet(40, 2, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(40, 2), default, FrameScale.One, 80, 1000);

        Assert.NotNull(thumb);
        AssertNoBlendedPixels(thumb!, "exact 2x magnification");
    }

    [Fact]
    public void RenderFrameThumbnail_FractionalMagnificationAboveBand_StaysCrisp()
    {
        // 2.3x is a non-integer magnification but outside the 1x-2x band the issue scopes this
        // fix to (the unevenness artifact shrinks as scale grows past 2x) — must stay crisp.
        using var source = SplitSheet(40, 2, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(40, 2), default, FrameScale.One, 92, 1000);

        Assert.NotNull(thumb);
        AssertNoBlendedPixels(thumb!, "2.3x magnification");
    }

    /// <summary>Every pixel must be purely one side's colour (Red>200/Blue&lt;55 or vice versa) —
    /// the point-sampling hard-seam signature used by <see cref="RenderFrameThumbnail_UsesPointSampling_SoUpscaledArtStaysCrisp"/>.</summary>
    private static void AssertNoBlendedPixels(SKBitmap thumb, string scenario)
    {
        for (int y = 0; y < thumb.Height; y++)
            for (int x = 0; x < thumb.Width; x++)
            {
                var p = thumb.GetPixel(x, y);
                if (p.Alpha == 0) continue;
                bool pureRed  = p is { Red: > 200, Blue: < 55 };
                bool pureBlue = p is { Blue: > 200, Red: < 55 };
                Assert.True(pureRed || pureBlue,
                    $"Pixel ({x},{y}) = {p} at {scenario} should be a hard seam, not a blended pixel.");
            }
    }

    [Fact]
    public void RenderFrameThumbnail_DownscalingALargeFrame_FiltersInsteadOfAliasing()
    {
        // Issue #1013: a 64px frame squashed into an 8px icon is drawn at 1/8 scale, so
        // nearest-neighbour keeps one texel per destination pixel and throws the other 63
        // away. On this checkerboard that returns solid black — every pixel lands on the
        // same phase. Filtering must average, giving mid-grey.
        using var source = CheckerSheet(64);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(64, 64), default, FrameScale.One, 8, 8);

        Assert.NotNull(thumb);
        for (int y = 0; y < thumb!.Height; y++)
            for (int x = 0; x < thumb.Width; x++)
            {
                var p = thumb.GetPixel(x, y);
                Assert.InRange(p.Red, 64, 191);
            }
    }

    [Fact]
    public void RenderFrameThumbnail_FlipHorizontal_MirrorsImageHorizontally()
    {
        // Left half red, right half blue. With FlipHorizontal=true the right side of the
        // thumbnail must be red and the left side blue — opposite of the unflipped crop.
        using var source = SplitSheet(16, 8, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(
            source, Frame(16, 8, flipH: true), default, FrameScale.One, 16, 8);

        Assert.NotNull(thumb);
        // Leftmost pixel should be blue (was originally on the right).
        var leftPx = thumb!.GetPixel(0, 4);
        Assert.True(leftPx.Blue > leftPx.Red,
            $"Left edge pixel {leftPx} should be blue after horizontal flip.");
        // Rightmost pixel should be red (was originally on the left).
        var rightPx = thumb.GetPixel(thumb.Width - 1, 4);
        Assert.True(rightPx.Red > rightPx.Blue,
            $"Right edge pixel {rightPx} should be red after horizontal flip.");
    }

    // -- Frame scale (#2314): the scaled footprint is fitted into the box, like offset never clipped ------

    [Fact]
    public void RenderFrameThumbnail_SquashScale_FitsTheWiderFootprint()
    {
        // A 32x32 frame at scale (1.5, 0.6) shows 48x19.2; fitted into 50x50 it is 50 wide and 20 tall.
        using var source = SplitSheet(32, 32, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(32, 32), default, new FrameScale(1.5f, 0.6f), 50, 50)!;

        Assert.Equal((50, 20), (thumb.Width, thumb.Height));
        Assert.Equal(SKColors.Red, thumb.GetPixel(2, 10));
        Assert.Equal(SKColors.Blue, thumb.GetPixel(47, 10));
    }

    [Fact]
    public void RenderFrameThumbnail_NegativeScaleX_MirrorsWithoutChangingTheSize()
    {
        using var source = SplitSheet(16, 8, SKColors.Red, SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(16, 8), default, new FrameScale(-1f, 1f), 16, 8)!;

        Assert.Equal((16, 8), (thumb.Width, thumb.Height));
        Assert.Equal(SKColors.Blue, thumb.GetPixel(1, 4));
        Assert.Equal(SKColors.Red, thumb.GetPixel(14, 4));
    }

    [AvaloniaFact]
    public void GetFrameThumbnail_DifferentScale_ProducesDifferentCachedInstance()
    {
        var svc   = MakeSvc();
        var path  = WriteTempPng(8, 8);
        var frame = Frame(8, 8);
        frame.TextureName = path;

        var plain = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);
        var squashed = svc.GetFrameThumbnail(frame, default, new FrameScale(1.5f, 0.6f), 56, 56);

        Assert.NotSame(plain, squashed);
        Assert.Equal(22, squashed!.PixelSize.Height);
    }

    // -- Effective-color tint tests (Issue #528) ------------------------------
    //
    // RenderFrameThumbnail applies the frame's effective (sticky) color/alpha via the same
    // FrameColorFilter + FramePreviewOpacity the preview panel uses, so a timeline/tree cell
    // renders a tinted frame identically to the preview.

    [Fact]
    public void RenderFrameThumbnail_MultiplyColor_TintsTheCrop()
    {
        // A white source multiplied by (0,0,255) must come back pure blue — red/green zeroed out.
        using var source = new SKBitmap(8, 8);
        source.Erase(SKColors.White);
        var blue = new ResolvedFrameColor(0, 0, 255, null, ColorOperation.Multiply);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(8, 8), blue, FrameScale.One, 8, 8);

        Assert.NotNull(thumb);
        var p = thumb!.GetPixel(4, 4);
        Assert.True(p.Blue > 200 && p.Red < 55 && p.Green < 55,
            $"Center pixel {p} — a Multiply-blue tint should zero red/green and keep blue.");
    }

    [Fact]
    public void RenderFrameThumbnail_EffectiveAlpha_ReducesOpacity()
    {
        // An opaque source drawn at effective alpha 64 must come back semi-transparent, matching
        // FramePreviewOpacity's reference interpretation.
        using var source = new SKBitmap(8, 8);
        source.Erase(SKColors.White);
        var faded = new ResolvedFrameColor(null, null, null, 64, null);

        using var thumb = ThumbnailService.RenderFrameThumbnail(source, Frame(8, 8), faded, FrameScale.One, 8, 8);

        Assert.NotNull(thumb);
        var p = thumb!.GetPixel(4, 4);
        Assert.True(p.Alpha is > 20 and < 128,
            $"Center pixel alpha {p.Alpha} — effective alpha 64 should render roughly 64, not opaque.");
    }

    [AvaloniaFact]
    public void GetFrameThumbnail_DifferentEffectiveColor_ProducesDifferentCachedInstance()
    {
        // The cache key must include the effective color: two calls for the same crop but different
        // tints must not collide on one cached bitmap (that would show a stale/wrong color).
        var svc   = MakeSvc();
        var path  = WriteTempPng(8, 8);
        var frame = Frame(8, 8);
        frame.TextureName = path;

        var plain = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);
        var tinted = svc.GetFrameThumbnail(
            frame, new ResolvedFrameColor(255, 0, 0, null, ColorOperation.Multiply), FrameScale.One, 56, 56);

        Assert.NotNull(plain);
        Assert.NotNull(tinted);
        Assert.NotSame(plain, tinted);
    }

    [AvaloniaFact]
    public void GetFrameThumbnail_SameEffectiveColor_ReturnsSameCachedInstance()
    {
        // A tinted thumbnail must be rendered once and reused (no per-playback-frame re-render).
        var svc   = MakeSvc();
        var path  = WriteTempPng(8, 8);
        var frame = Frame(8, 8);
        frame.TextureName = path;
        var color = new ResolvedFrameColor(255, 0, 0, null, ColorOperation.Multiply);

        var first  = svc.GetFrameThumbnail(frame, color, FrameScale.One, 56, 56);
        var second = svc.GetFrameThumbnail(frame, color, FrameScale.One, 56, 56);

        Assert.NotNull(first);
        Assert.Same(first, second);
    }

    // -- Finished-thumbnail cache tests (Issue #474) --------------------------
    //
    // GetFrameThumbnail caches the finished Avalonia Bitmap keyed by (resolved texture
    // path + UV region + flips + target size) and wraps the Skia crop directly as a
    // WriteableBitmap — no PNG encode/decode round-trip. These tests use [AvaloniaFact]
    // because constructing an Avalonia Bitmap needs the headless platform's render
    // interface. They write a real PNG to a temp file so ResolveTexturePath finds it.

    /// <summary>Writes a solid-green PNG to a unique temp file and returns its absolute path.</summary>
    private static string WriteTempPng(int width, int height)
    {
        var dir  = Path.Combine(Path.GetTempPath(), "AnimationEditorTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "sheet.png");
        using var bm = new SKBitmap(width, height);
        bm.Erase(SKColors.Green);
        using var img  = SKImage.FromBitmap(bm);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var fs   = File.OpenWrite(path);
        data.SaveTo(fs);
        return path;
    }

    [AvaloniaFact]
    public void GetFrameThumbnail_AfterInvalidatePath_ReturnsDifferentInstance()
    {
        var svc   = MakeSvc();
        var path  = WriteTempPng(8, 8);
        var frame = Frame(8, 8);
        frame.TextureName = path;

        var first = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);
        svc.InvalidatePath(path);
        var afterInvalidate = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);

        Assert.NotNull(first);
        Assert.NotNull(afterInvalidate);
        // Invalidation must drop the cached finished thumbnail so the next call re-renders.
        Assert.NotSame(first, afterInvalidate);
    }

    [AvaloniaFact]
    public void GetFrameThumbnail_CalledTwiceForSameFrame_ReturnsSameCachedInstance()
    {
        var svc   = MakeSvc();
        var path  = WriteTempPng(8, 8);
        var frame = Frame(8, 8);
        frame.TextureName = path;

        var first  = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);
        var second = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);

        Assert.NotNull(first);
        // Second call must hit the finished-thumbnail cache, not crop+wrap a fresh bitmap.
        Assert.Same(first, second);
    }

    [AvaloniaFact]
    public void GetFrameThumbnail_SquareSource_ReturnsBitmapAtRequestedSize()
    {
        // Exercises the WriteableBitmap conversion (no PNG round-trip): a 64×64 source
        // asked for 56×56 must come back 56×56.
        var svc   = MakeSvc();
        var path  = WriteTempPng(64, 64);
        var frame = Frame(64, 64);
        frame.TextureName = path;

        var thumb = svc.GetFrameThumbnail(frame, default, FrameScale.One, 56, 56);

        Assert.NotNull(thumb);
        Assert.Equal(56, thumb!.PixelSize.Width);
        Assert.Equal(56, thumb.PixelSize.Height);
    }

    // -- Full-image thumbnail cache tests (Issue #615) ------------------------
    //
    // GetFullImageThumbnail (Files panel) downscales a whole PNG. It caches the finished
    // Avalonia Bitmap keyed by (path + target size) so flipping the Files-panel scope toggle
    // — which rebuilds the tree — re-uses icons instead of re-running SKImage.FromBitmap on
    // every source atlas each time. InvalidatePath must drop it so a hot-reloaded PNG re-renders.

    [AvaloniaFact]
    public void GetFullImageThumbnail_CalledTwiceForSamePath_ReturnsSameCachedInstance()
    {
        var svc  = MakeSvc();
        var path = WriteTempPng(64, 64);

        var first  = svc.GetFullImageThumbnail(path, 28, 28);
        var second = svc.GetFullImageThumbnail(path, 28, 28);

        Assert.NotNull(first);
        // Second call must hit the cache, not re-crop/re-wrap — the scope-toggle rebuild path.
        Assert.Same(first, second);
    }

    [AvaloniaFact]
    public void GetFullImageThumbnail_AfterInvalidatePath_ReturnsDifferentInstance()
    {
        var svc  = MakeSvc();
        var path = WriteTempPng(64, 64);

        var first = svc.GetFullImageThumbnail(path, 28, 28);
        svc.InvalidatePath(path);
        var afterInvalidate = svc.GetFullImageThumbnail(path, 28, 28);

        Assert.NotNull(first);
        Assert.NotNull(afterInvalidate);
        // A hot-reloaded PNG must re-render its Files-panel thumbnail, not show the stale crop.
        Assert.NotSame(first, afterInvalidate);
    }

    // -- Immutable-image cache tests (Issue #514) -----------------------------
    //
    // The preview render path draws a cached SKImage per texture instead of rebuilding one
    // from the source bitmap every frame. For a 4096×4096 sheet that per-frame
    // SKImage.FromBitmap was a 67 MB copy + GPU re-upload 60×/sec — the framerate bottleneck.
    // SKImage.FromBitmap is pure SkiaSharp, so these are plain [Fact] (no Avalonia needed).

    [Fact]
    public void GetImage_AfterInvalidatePath_ReturnsDifferentInstance()
    {
        var svc  = MakeSvc();
        var path = WriteTempPng(8, 8);

        var first = svc.GetImage(path);
        svc.InvalidatePath(path);
        var afterInvalidate = svc.GetImage(path);

        Assert.NotNull(first);
        Assert.NotNull(afterInvalidate);
        // Invalidation must drop the cached image so a hot-reloaded sheet re-uploads.
        Assert.NotSame(first, afterInvalidate);
    }

    // #1624: views that keep their own copy of what they drew (laid-out cells, a chip's image) need to hear which
    // texture was dropped, with the path in the same forward-slash form the caches key on.
    [Fact]
    public void InvalidatePath_RaisesPathInvalidated_ForThatPathOnly_AndKeepsOtherPathsCached()
    {
        var svc    = MakeSvc();
        var path   = WriteTempPng(8, 8);
        var other  = WriteTempPng(4, 4);
        var kept   = svc.GetBitmap(other);
        var raised = new List<string>();
        svc.PathInvalidated += raised.Add;

        svc.InvalidatePath(path.Replace('/', '\\'));

        Assert.Equal(new[] { path.Replace('\\', '/') }, raised);
        Assert.Same(kept, svc.GetBitmap(other));
    }

    [Fact]
    public void GetImage_CalledTwiceForSamePath_ReturnsSameCachedInstance()
    {
        var svc  = MakeSvc();
        var path = WriteTempPng(8, 8);

        var first  = svc.GetImage(path);
        var second = svc.GetImage(path);

        Assert.NotNull(first);
        // Second call must hit the image cache, not rebuild the SKImage (the #514 hot path).
        Assert.Same(first, second);
    }

    [Fact]
    public void GetImage_NullPath_ReturnsNull()
    {
        var svc = MakeSvc();

        Assert.Null(svc.GetImage(null));
    }

    // -- InvalidatePath path-normalization tests (Issue #310) -----------------

    private static ThumbnailService MakeSvc() => new(new TestServices().ProjectManager);

    /// <summary>
    /// BitmapCache stores paths in forward-slash format (from FilePath.Standardized).
    /// FSW e.FullPath on Windows uses backslashes. InvalidatePath must evict the cache
    /// entry regardless of which separator style the caller passes.
    /// </summary>
    [Fact]
    public void InvalidatePath_BackslashPath_EvictsForwardSlashCacheKey()
    {
        var svc = MakeSvc();
        var fwdKey = TestPaths.AltAbs("Downloads", "capybara.png").Replace('\\', '/');
        svc.BitmapCache[fwdKey] = null;

        svc.InvalidatePath(TestPaths.AltAbs("Downloads", "capybara.png"));

        Assert.False(svc.BitmapCache.ContainsKey(fwdKey),
            "InvalidatePath with backslash path must evict the forward-slash cache key.");
    }

    [Fact]
    public void InvalidatePath_ForwardSlashPath_EvictsForwardSlashCacheKey()
    {
        var svc = MakeSvc();
        var fwdKey = TestPaths.AltAbs("Downloads", "capybara.png").Replace('\\', '/');
        svc.BitmapCache[fwdKey] = null;

        svc.InvalidatePath(fwdKey);

        Assert.False(svc.BitmapCache.ContainsKey(fwdKey));
    }

    [Fact]
    public void InvalidatePath_MixedCase_EvictsCacheKeyRegardlessOfCase()
    {
        var svc = MakeSvc();
        var lowerKey = TestPaths.AltAbs("Downloads", "capybara.png").Replace('\\', '/').ToLowerInvariant();
        svc.BitmapCache[lowerKey] = null;

        svc.InvalidatePath(TestPaths.AltAbs("Downloads", "Capybara.png"));

        Assert.False(svc.BitmapCache.ContainsKey(lowerKey),
            "OrdinalIgnoreCase + slash normalization must handle mixed-case backslash paths.");
    }

    /// <summary>
    /// Regression test for the hot-reload stale-preview bug (Issue #310).
    ///
    /// Before the fix: <see cref="ThumbnailService.GetBitmap"/> stored cache keys verbatim,
    /// so a Windows drag-drop path like <c>D:\Downloads\capybara.png</c> was stored with
    /// backslashes.  <see cref="ThumbnailService.InvalidatePath"/> converts backslashes to
    /// forward slashes before calling Remove, so the remove missed the backslash-keyed entry.
    /// The old bitmap stayed in the cache and the tree view / preview / timeline showed the
    /// stale image even after the PNG changed on disk.
    ///
    /// After the fix: GetBitmap normalizes the key to forward slashes at storage time, so
    /// InvalidatePath's normalized Remove always hits.
    /// </summary>
    [Fact]
    public void GetBitmap_BackslashPath_ThenInvalidate_EmptiesCache()
    {
        var svc = MakeSvc();
        var absPath = TestPaths.AltAbs("Downloads", "capybara.png");
        var fwdKey  = absPath.Replace('\\', '/');
        // Simulate GetBitmap being called with a raw Windows drag-drop path (non-existent
        // file — GetBitmap caches null for decode failures; the key format is what matters).
        svc.GetBitmap(absPath);

        // GetBitmap must have stored the entry under a forward-slash key.
        Assert.True(svc.BitmapCache.ContainsKey(fwdKey),
            "GetBitmap should store the cache key with forward slashes.");
        // On Windows (where absPath uses backslashes), the backslash form must NOT be the key.
        if (absPath != fwdKey)
            Assert.False(svc.BitmapCache.ContainsKey(absPath),
                "GetBitmap must NOT store a backslash key — InvalidatePath would then miss it.");

        // Now invalidate (as OnPngChangedOnDisk does, with the raw path).
        svc.InvalidatePath(absPath);

        Assert.Empty(svc.BitmapCache);
    }

    [Fact]
    public void GetBitmap_BackslashPath_IsRetrievableByForwardSlashKey()
    {
        // Calling GetBitmap twice — once with backslash (Windows) or the canonical path,
        // once with forward slash — must hit the same cache entry (not decode twice).
        var svc = MakeSvc();
        var absPath = TestPaths.AltAbs("Downloads", "capybara.png");
        var fwdKey  = absPath.Replace('\\', '/');
        svc.GetBitmap(absPath);

        // Forward-slash lookup must hit the entry stored by the first call.
        var _ = svc.GetBitmap(fwdKey);

        Assert.Single(svc.BitmapCache);
    }

    [Fact]
    public void RenderFrameThumbnail_FlipVertical_MirrorsImageVertically()
    {
        // Top half red, bottom half blue. With FlipVertical=true the bottom must be red and
        // the top must be blue.
        using var source = new SKBitmap(8, 16);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 8; x++)
                source.SetPixel(x, y, y < 8 ? SKColors.Red : SKColors.Blue);

        using var thumb = ThumbnailService.RenderFrameThumbnail(
            source, Frame(8, 16, flipV: true), default, FrameScale.One, 8, 16);

        Assert.NotNull(thumb);
        // Top pixel should be blue (was originally at the bottom).
        var topPx = thumb!.GetPixel(4, 0);
        Assert.True(topPx.Blue > topPx.Red,
            $"Top edge pixel {topPx} should be blue after vertical flip.");
        // Bottom pixel should be red (was originally at the top).
        var bottomPx = thumb.GetPixel(4, thumb.Height - 1);
        Assert.True(bottomPx.Red > bottomPx.Blue,
            $"Bottom edge pixel {bottomPx} should be red after vertical flip.");
    }
}
