using AnimationEditor.Core.Rendering;
using AnimationEditor.App.Controls;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.App.Tests;

/// <summary>
/// Tests for <see cref="PreviewControl.ComputeSourceRect"/> — the pixel source-rect
/// calculation that feeds <c>DrawFrameCore</c>.
///
/// Root cause of issue #260: the old inline code used <c>(int)</c> truncation on
/// UV-coordinate arithmetic. For non-power-of-2 textures, floating-point rounding
/// means <c>(RightUV - LeftUV) * texWidth</c> can be slightly below the integer
/// (e.g. 79.9999… instead of 80), causing sw to truncate to 79. That one-pixel
/// jitter in sw makes <c>dw = sw * zoom</c> jitter, which shifts the centred
/// destination rect by 0.5 px every time the region moves.
///
/// The fix: use <c>FrameDisplayValues</c> (Math.Round) for all four components
/// and derive sw/sh from rounded endpoints so width is always stable.
/// </summary>
public class PreviewSourceRectTests
{
    private static AnimationFrameSave Frame(float left, float right, float top, float bottom)
        => new()
        {
            LeftCoordinate   = left,
            RightCoordinate  = right,
            TopCoordinate    = top,
            BottomCoordinate = bottom,
        };

    // ── sx/sy — rounding, not truncation ─────────────────────────────────────

    [Fact]
    public void ComputeSourceRect_OriginFrame_SxSyAreZero()
    {
        var frame = Frame(0f, 128f, 0f, 128f);
        var (sx, sy, _, _) = PreviewControl.ComputeSourceRect(frame);
        Assert.Equal(0, sx);
        Assert.Equal(0, sy);
    }

    [Fact]
    public void ComputeSourceRect_Sx_RoundsNotTruncates()
    {
        // 0.1f * 100 = 10.0000001... → rounds to 10, not truncates to 10 (coincidentally fine)
        // More illustrative: a UV that is slightly below its integer on a 100px texture.
        // Left = 11/100 = 0.11f → float ≈ 0.10999999940... → * 100 ≈ 10.999...
        // (int) truncation → sx = 10  (WRONG)
        // Math.Round         → sx = 11 (correct)
        var frame = Frame(11f / 100f * 100f, 91f / 100f * 100f, 0f, 100f);
        var (sx, _, _, _) = PreviewControl.ComputeSourceRect(frame);
        Assert.Equal(11, sx);
    }

    // ── sw/sh — stable width across positions (the jitter bug) ───────────────

    [Fact]
    public void ComputeSourceRect_NonPowerOfTwoTexture_SwStableAcrossPositions()
    {
        // 80-pixel wide region on a 100-pixel wide texture at five positions.
        // With old (int) truncation: (0.9f - 0.1f) * 100 = 79.9999... → sw = 79 (jitter).
        // With Math.Round (correct): sw = 80 at every position.
        int[] lefts = { 0, 5, 10, 15, 20 };
        foreach (int left in lefts)
        {
            var frame = Frame(left / 100f * 100f, (left + 80) / 100f * 100f, 0f, 100f);
            var (_, _, sw, _) = PreviewControl.ComputeSourceRect(frame);
            Assert.True(sw == 80, $"sw should be 80 for left={left} but got {sw}");
        }
    }

    [Fact]
    public void ComputeSourceRect_NonPowerOfTwoTexture_ShStableAcrossPositions()
    {
        // Same test for height dimension.
        int[] tops = { 0, 3, 7, 12, 20 };
        foreach (int top in tops)
        {
            var frame = Frame(0f, 100f, top / 100f * 100f, (top + 60) / 100f * 100f);
            var (_, _, _, sh) = PreviewControl.ComputeSourceRect(frame);
            Assert.True(sh == 60, $"sh should be 60 for top={top} but got {sh}");
        }
    }

    [Fact]
    public void ComputeSourceRect_ZeroSizeRegion_ClampsToOne()
    {
        var frame = Frame(128f, 128f, 128f, 128f);
        var (_, _, sw, sh) = PreviewControl.ComputeSourceRect(frame);
        Assert.Equal(1, sw);
        Assert.Equal(1, sh);
    }

    // ── full round-trip on a power-of-2 texture ───────────────────────────────

    [Fact]
    public void ComputeSourceRect_PowerOfTwoTexture_ExactValues()
    {
        // 32×32 frame starting at (64, 48)
        var frame = Frame(64f, 96f, 48f, 80f);
        var (sx, sy, sw, sh) = PreviewControl.ComputeSourceRect(frame);
        Assert.Equal(64, sx);
        Assert.Equal(48, sy);
        Assert.Equal(32, sw);
        Assert.Equal(32, sh);
    }

    // ── ComputeSpriteRect — the on-screen footprint the outline and hit tests share ──────

    [Fact]
    public void ComputeSpriteRect_NoFlipNoScale_IsTheZoomedRegionAroundTheCenter()
    {
        var frame = Frame(0f, 20f, 0f, 30f); // 20 x 30
        var rect = PreviewControl.ComputeSpriteRect(frame, cx: 30, cy: 50, zoom: 2, FrameScale.One);
        Assert.Equal(SKRect.Create(10, 20, 40, 60), rect);
    }

    [Fact]
    public void ComputeSpriteRect_DiagonalFlip_SwapsWidthAndHeightAboutTheCenter()
    {
        var frame = Frame(0f, 20f, 0f, 30f);
        frame.FlipDiagonal = true;
        var rect = PreviewControl.ComputeSpriteRect(frame, cx: 30, cy: 50, zoom: 2, FrameScale.One);
        Assert.Equal(60, rect.Width);
        Assert.Equal(40, rect.Height);
        Assert.Equal(30, rect.MidX);
        Assert.Equal(50, rect.MidY);
    }

    [Fact]
    public void ComputeSpriteRect_FrameScale_ScalesTheFootprintAboutTheCenter_NegativeMirrorsWithoutShrinking()
    {
        var frame = Frame(0f, 20f, 0f, 30f);
        var rect = PreviewControl.ComputeSpriteRect(frame, cx: 30, cy: 50, zoom: 2, new FrameScale(-1.5f, 0.5f));
        Assert.Equal(60, rect.Width, 3);
        Assert.Equal(30, rect.Height, 3);
        Assert.Equal(30, rect.MidX, 3);
        Assert.Equal(50, rect.MidY, 3);
    }

    // ── ComputeFlipMatrix — diagonal-only must reflect about the top-left/bottom-right
    // diagonal, matching Tiled's actual diagonal-flip semantics (verified against
    // TileMapCollisionsTests.GenerateFromClass_PolygonTileFlippedDiagonally_...): top-left and
    // bottom-right corners (on the axis) stay in place; top-right swaps with bottom-left. ──────

    [Fact]
    public void ComputeFlipMatrix_DiagonalOnly_LeavesTopLeftAndBottomRightInPlace()
    {
        var matrix = PreviewControl.ComputeFlipMatrix(
            flipHorizontal: false, flipVertical: false, flipDiagonal: true, cx: 10, cy: 10);

        var topLeft = matrix.MapPoint(new SKPoint(5, 5));       // offset (-5,-5) from pivot
        var bottomRight = matrix.MapPoint(new SKPoint(15, 15)); // offset (+5,+5) from pivot

        Assert.Equal(new SKPoint(5, 5), topLeft);        // on the diagonal axis — unchanged
        Assert.Equal(new SKPoint(15, 15), bottomRight);  // on the diagonal axis — unchanged
    }

    [Fact]
    public void ComputeFlipMatrix_DiagonalOnly_SwapsTopRightAndBottomLeft()
    {
        var matrix = PreviewControl.ComputeFlipMatrix(
            flipHorizontal: false, flipVertical: false, flipDiagonal: true, cx: 10, cy: 10);

        var topRight = matrix.MapPoint(new SKPoint(15, 5));   // offset (+5,-5) from pivot
        var bottomLeft = matrix.MapPoint(new SKPoint(5, 15)); // offset (-5,+5) from pivot

        Assert.Equal(new SKPoint(5, 15), topRight);    // top-right corner moves to bottom-left
        Assert.Equal(new SKPoint(15, 5), bottomLeft);  // bottom-left corner moves to top-right
    }
}
