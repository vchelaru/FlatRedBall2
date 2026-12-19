using AnimationEditor.App.Controls;
using AnimationEditor.Core.IO;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.App.Tests;

/// <summary>
/// A frame's scale (#2314) is around its center, so the preview grabs and scrolls to the sprite where it is drawn: the
/// scaled footprint, not the unscaled region.
/// </summary>
public class PreviewFrameScaleHitTestTests
{
    private const int TextureSize = 64; // the frame is the whole texture: 64 x 64 on screen at 100%

    private static (TestServices Ctx, string Dir) Build(float scaleX, float scaleY, int width = TextureSize, int height = TextureSize, float relativeX = 0f)
    {
        var ctx = TestHelpers.BuildServices();
        ctx.ProjectManager.AnimationChainListSave = new AnimationChainListSave();
        ctx.ProjectManager.FileName = null;
        ctx.SelectedState.SelectedNodes = new System.Collections.Generic.List<object>();
        ctx.AppCommands.DoOnUiThread = a => a();
        ctx.AppCommands.FileDialogService = NullFileDialogService.Instance;
        ctx.AppState.OffsetMultiplier = 1f;

        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        var texPath = System.IO.Path.Combine(dir, "sprite.png");
        using (var bm = new SKBitmap(width, height))
        {
            bm.Erase(SKColors.CornflowerBlue);
            using var data = bm.Encode(SKEncodedImageFormat.Png, 100);
            System.IO.File.WriteAllBytes(texPath, data.ToArray());
        }

        var frame = new AnimationFrameSave { TextureName = texPath, FrameLength = 0.1f, RightCoordinate = width, BottomCoordinate = height, RelativeX = relativeX, RelativeY = relativeX, ScaleX = scaleX, ScaleY = scaleY, ShapesSave = new ShapesSave() };
        var chain = new AnimationChainSave { Name = "Test" };
        chain.Frames.Add(frame);
        ctx.ProjectManager.AnimationChainListSave!.AnimationChains.Add(chain);
        ctx.SelectedState.SelectedChain = chain;
        ctx.SelectedState.SelectedFrame = frame;
        ctx.ThumbnailService.GetBitmap(texPath);
        return (ctx, dir);
    }

    private static (PreviewControl Preview, MainWindow Window, float CenterX, float CenterY) Show(TestServices ctx)
    {
        var window = ctx.CreateMainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var preview = window.FindControl<PreviewControl>("PreviewCtrl")!;
        float centerX = (float)((preview.Bounds.Width - 20) / 2 + 20);
        float centerY = (float)((preview.Bounds.Height - 20) / 2 + 20);
        return (preview, window, centerX, centerY);
    }

    [AvaloniaFact]
    public void ASquashedFrame_IsGrabbedWhereItIsDrawn()
    {
        var (ctx, dir) = Build(scaleX: 1.5f, scaleY: 0.6f);
        try
        {
            var (preview, window, cx, cy) = Show(ctx);

            // Drawn 96 x 38.4 around the center; unscaled 64 x 64.
            preview.GetHoverCursorTypeForTest(cx + 40f, cy).ShouldBe(StandardCursorType.SizeAll);
            preview.GetHoverCursorTypeForTest(cx, cy + 25f).ShouldBeNull();

            window.Close();
        }
        finally { System.IO.Directory.Delete(dir, true); }
    }

    [AvaloniaFact]
    public void AScaledFrame_ScrollsLikeTheSizeItIsDrawn()
    {
        object Ranges(float scaleX, float scaleY, int width, int height)
        {
            // Off to the side, so the sprite reaches past the viewport and its size moves the scroll range.
            var (ctx, dir) = Build(scaleX, scaleY, width, height, relativeX: 100f);
            try
            {
                var (preview, window, _, _) = Show(ctx);
                preview.SetZoomPercent(3200);
                var ranges = preview.GetScrollBarRanges();
                window.Close();
                return ranges;
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        Ranges(4f, 0.5f, 16, 16).ShouldBe(Ranges(1f, 1f, 64, 8));
        Ranges(1f, 1f, 16, 16).ShouldNotBe(Ranges(1f, 1f, 64, 8));
    }

    [AvaloniaFact]
    public void AFrameWithItsOffsetKeyframeOff_ScrollsWhereItIsGlided()
    {
        // Frames at x = 0, (off), 40, gliding linearly: the middle frame starts at x = 20 whatever its stored offset.
        object Ranges(float middleX, bool middleSkipsOffset)
        {
            var (ctx, dir) = Build(1f, 1f);
            try
            {
                var chain = ctx.SelectedState.SelectedChain!;
                chain.Loop = false;
                var first = chain.Frames[0];
                first.OffsetInterpolation = "Linear";
                AnimationFrameSave Copy(float x) => new()
                {
                    TextureName = first.TextureName, FrameLength = first.FrameLength, RightCoordinate = first.RightCoordinate,
                    BottomCoordinate = first.BottomCoordinate, RelativeX = x, OffsetInterpolation = "Linear", ShapesSave = new ShapesSave()
                };
                var middle = Copy(middleX);
                middle.SkipOffsetKeyframe = middleSkipsOffset;
                chain.Frames.Add(middle);
                chain.Frames.Add(Copy(40f));
                ctx.SelectedState.SelectedChain = chain;

                var (preview, window, _, _) = Show(ctx);
                preview.SetZoomPercent(3200);
                var ranges = preview.GetScrollBarRanges();
                window.Close();
                return ranges;
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        Ranges(500f, middleSkipsOffset: true).ShouldBe(Ranges(20f, middleSkipsOffset: false));
    }
}
