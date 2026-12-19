using AnimationEditor.App.Controls;
using AnimationEditor.App.Services;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.App.Tests;

/// <summary>
/// The sequence filmstrip's atlas cells and a reference clip's composite cells draw a frame through the shared
/// <see cref="ThumbnailService.RenderFrameThumbnail"/>, so flips and frame scale (#2314) look the same as every other
/// thumbnail and the preview.
/// </summary>
public class FilmstripThumbnailTests
{
    private const int SheetW = 40, SheetH = 20;

    // Four distinct quadrants on a non-square sheet, so any transposition or mirror is visible.
    private static SKBitmap Sheet()
    {
        var bm = new SKBitmap(SheetW, SheetH);
        var colors = new[] { SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow };
        for (int y = 0; y < SheetH; y++)
            for (int x = 0; x < SheetW; x++)
                bm.SetPixel(x, y, colors[(y < SheetH / 2 ? 0 : 2) + (x < SheetW / 2 ? 0 : 1)]);
        return bm;
    }

    public static TheoryData<bool, bool, bool, float, float> FlipsAndScales()
    {
        var data = new TheoryData<bool, bool, bool, float, float>();
        foreach (var h in new[] { false, true })
            foreach (var v in new[] { false, true })
                foreach (var d in new[] { false, true })
                {
                    data.Add(h, v, d, 1f, 1f);
                    data.Add(h, v, d, 1.5f, -0.6f);
                }
        return data;
    }

    private static AnimationFrameSave Frame(bool h, bool v, bool d) => new()
    {
        RightCoordinate = SheetW, BottomCoordinate = SheetH, FlipHorizontal = h, FlipVertical = v, FlipDiagonal = d,
    };

    private static void AssertSamePixels(SKBitmap expected, SKBitmap actual, int x0 = 0, int y0 = 0)
    {
        for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x0 + x, y0 + y));
    }

    [Theory]
    [MemberData(nameof(FlipsAndScales))]
    public void AtlasGet_FlippedAndScaledFrame_IsTheSharedThumbnailCopiedOneToOne(bool h, bool v, bool d, float scaleX, float scaleY)
    {
        using var sheet = Sheet();
        var frame = Frame(h, v, d);
        var scale = new FrameScale(scaleX, scaleY);
        var atlas = new FilmstripAtlas();

        var entry = atlas.Get(sheet, "sheet.png", frame, default, scale, 24, out _)!.Value;

        using var expected = ThumbnailService.RenderFrameThumbnail(sheet, frame, default, scale, 2048, 24)!;
        Assert.Equal((expected.Width, expected.Height), (entry.Width, entry.Height));
        using var page = SKBitmap.FromImage(atlas.Snapshot()[entry.Page]);
        AssertSamePixels(expected, page, entry.X, entry.Y);
    }

    [Theory]
    [MemberData(nameof(FlipsAndScales))]
    public void ReferenceCellRender_OneSprite_IsTheSharedThumbnail(bool h, bool v, bool d, float scaleX, float scaleY)
    {
        using var sheet = Sheet();
        var frame = Frame(h, v, d);
        var scale = new FrameScale(scaleX, scaleY);
        var pose = new ScenePose([new PoseLayer("sheet.png", 0, SheetW, 0, SheetH, h, v, d, default, 7, -3, scale)]);

        using var cell = ReferenceCellRenderer.Render(pose, 24, _ => sheet)!;

        using var expected = ThumbnailService.RenderFrameThumbnail(sheet, frame, default, scale, 24, 24)!;
        Assert.Equal((expected.Width, expected.Height), (cell.Width, cell.Height));
        AssertSamePixels(expected, cell);
    }
}
