using FlatRedBall2.Animation;
using AnimationEditor.Core.IO;
using Avalonia.Headless.XUnit;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.App.Tests;

/// <summary>
/// The onion skin draws the previous frame with the offset, scale and color the preview shows for it at the start of
/// that frame. A frame whose keyframe is off shows values glided from its neighbours, not its stored ones.
/// </summary>
public class OnionSkinSampledValueTests
{
    private const int Size = 128;
    // The origin sits in the middle of the area right of and below the 20 px rulers.
    private const int Center = (Size - 20) / 2 + 20;

    private static TestServices ResetSingletons()
    {
        var ctx = TestHelpers.BuildServices();
        ctx.ProjectManager.AnimationChainListSave = new AnimationChainListSave();
        ctx.SelectedState.SelectedNodes = new List<object>();
        ctx.AppCommands.DoOnUiThread = a => a();
        ctx.AppCommands.FileDialogService = NullFileDialogService.Instance;
        ctx.AppState.OffsetMultiplier = 1f;
        return ctx;
    }

    private static AnimationFrameSave Frame(string texture) => new()
    {
        TextureName = texture, FrameLength = 0.1f,
        LeftCoordinate = 0f, TopCoordinate = 0f, RightCoordinate = 16f, BottomCoordinate = 16f,
        ShapesSave = new ShapesSave(),
    };

    /// <summary>
    /// Renders a three-frame chain with frame 2 selected, so frame 1 (a non-keyframe for whatever
    /// <paramref name="configure"/> turns off) is the onion skin. The main frame is green, the onion frame red.
    /// </summary>
    private static SKBitmap RenderOnion(Action<AnimationChainSave> configure)
    {
        var ctx = ResetSingletons();
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var green = new SKBitmap(16, 16); green.Erase(SKColors.Lime);
            File.WriteAllBytes(Path.Combine(dir, "green.png"), green.Encode(SKEncodedImageFormat.Png, 100).ToArray());
            var white = new SKBitmap(16, 16); white.Erase(SKColors.White);
            File.WriteAllBytes(Path.Combine(dir, "white.png"), white.Encode(SKEncodedImageFormat.Png, 100).ToArray());
            ctx.ProjectManager.FileName = Path.Combine(dir, "test.achx");

            var chain = new AnimationChainSave { Name = "Test", Loop = false };
            chain.Frames.Add(Frame("white.png"));
            chain.Frames.Add(Frame("white.png"));
            chain.Frames.Add(Frame("green.png"));
            configure(chain);
            ctx.ProjectManager.AnimationChainListSave!.AnimationChains.Add(chain);
            ctx.SelectedState.SelectedChain = chain;
            ctx.SelectedState.SelectedFrame = chain.Frames[2];

            var ctrl = ctx.CreatePreviewControl();
            ctrl.SetZoomPercent(100);
            ctrl.SetPan(0f, 0f);
            ctrl.ShowOnionSkin = true;
            return ctrl.RenderToBitmap(Size, Size);
        }
        finally
        {
            ctx.ProjectManager.FileName = string.Empty;
            ctx.SelectedState.SelectedFrame = null;
            ctx.SelectedState.SelectedChain = null;
            Directory.Delete(dir, recursive: true);
        }
    }

    // A white onion frame at 40% over the background is clearly brighter than the background.
    private static bool IsOnion(SKBitmap bm, int x, int y, SKColor background) => bm.GetPixel(x, y).Red > background.Red + 40;

    [AvaloniaFact]
    public void OnionFrame_OffsetNotKeyframe_DrawsAtGlidedOffset()
    {
        using var bm = RenderOnion(chain =>
        {
            chain.Frames[0].OffsetInterpolation = "Linear";
            chain.Frames[1].SkipOffsetKeyframe = true; // stored 0, glides to 20 halfway between 0 and 40
            chain.Frames[2].RelativeY = 40f;
        });
        var background = bm.GetPixel(Size - 4, Size - 4);

        // Glided onion centred 20 px above the origin; the stored value would centre it on the origin.
        Assert.True(IsOnion(bm, Center, Center - 20, background), $"onion at the glided offset; got {bm.GetPixel(Center, Center - 20)}");
        Assert.False(IsOnion(bm, Center, Center + 4, background), $"no onion at the stored offset; got {bm.GetPixel(Center, Center + 4)}");
    }

    [AvaloniaFact]
    public void OnionFrame_ScaleNotKeyframe_DrawsAtGlidedScale()
    {
        using var bm = RenderOnion(chain =>
        {
            chain.Frames[0].ScaleInterpolation = "Linear";
            chain.Frames[1].SkipScaleKeyframe = true; // stored 1, glides to 2 halfway between 1 and 3
            chain.Frames[2].ScaleX = 3f;
            chain.Frames[2].ScaleY = 3f;
            chain.Frames[2].RelativeY = 50f; // keep the main frame clear of the onion
        });
        var background = bm.GetPixel(Size - 4, Size - 4);

        // At scale 2 the 16 px onion spans 32 px (±16); at its stored scale 1 only ±8.
        Assert.True(IsOnion(bm, Center + 13, Center, background), $"onion reaches 13 px right at the glided scale; got {bm.GetPixel(Center + 13, Center)}");
        Assert.False(IsOnion(bm, Center + 20, Center, background), $"onion stops before 20 px; got {bm.GetPixel(Center + 20, Center)}");
    }

    [AvaloniaFact]
    public void OnionFrame_ColorNotKeyframe_DrawsGlidedColor()
    {
        using var bm = RenderOnion(chain =>
        {
            void SetColor(AnimationFrameSave f, int v) { f.Red = v; f.Green = v; f.Blue = v; f.Alpha = 255; f.ColorOperation = ColorOperation.Multiply; }
            SetColor(chain.Frames[0], 255);
            chain.Frames[0].ColorInterpolation = "Linear";
            SetColor(chain.Frames[1], 255);
            chain.Frames[1].SkipColorKeyframe = true; // stored white, glides to mid grey halfway between white and black
            SetColor(chain.Frames[2], 0);
            chain.Frames[2].RelativeY = 40f; // keep the main frame clear of the onion
        });
        var background = bm.GetPixel(Size - 4, Size - 4);
        var onion = bm.GetPixel(Center, Center);

        // 40% of a ~128 grey over the background, not 40% of white.
        float expected = background.Red * 0.6f + 127.5f * 0.4f;
        Assert.InRange(onion.Red, (byte)(expected - 8), (byte)(expected + 8));
    }
}
