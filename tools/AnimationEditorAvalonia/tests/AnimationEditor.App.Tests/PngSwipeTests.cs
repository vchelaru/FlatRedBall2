using AnimationEditor.App.Controls;
using AnimationEditor.Core.Diff;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Shouldly;
using SkiaSharp;
using System.Linq;
using Xunit;

namespace AnimationEditor.App.Tests;

/// <summary>
/// Before/after swipe divider on the PNG diff view (#2262). The divider math is covered by Core
/// <c>SwipeDividerTests</c>; these cover the control: which image draws on which side, and that a
/// real drag on the divider moves it.
/// </summary>
public class PngSwipeTests
{
    private const int Width = 400, Height = 300;

    private static ImageData Solid(int w, int h, byte r, byte g, byte b)
    {
        var rgba = new byte[w * h * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = r; rgba[i + 1] = g; rgba[i + 2] = b; rgba[i + 3] = 255;
        }
        return new ImageData(w, h, rgba);
    }

    [AvaloniaFact]
    public void RenderToBitmap_SwipeBeforeSet_BeforeLeftOfDividerAfterRight()
    {
        var ctrl = new PngPreviewControl();
        ctrl.ShowRevisionImage(Solid(40, 40, 0, 0, 255));     // after = blue
        ctrl.SetSwipeBefore(PngPreviewControl.CreateImage(Solid(40, 40, 255, 0, 0)));       // before = red
        ctrl.CenterFitForSize(Width, Height);

        using var bmp = ctrl.RenderToBitmap(Width, Height);

        // Divider defaults to the middle; sample well clear of it on each side, inside the image.
        var left = bmp.GetPixel(Width / 2 - 40, Height / 2);
        var right = bmp.GetPixel(Width / 2 + 40, Height / 2);
        left.ShouldBe(new SKColor(255, 0, 0));
        right.ShouldBe(new SKColor(0, 0, 255));
    }

    [AvaloniaFact]
    public void RenderToBitmap_SwipeBeforeCleared_AfterImageOnBothSides()
    {
        var ctrl = new PngPreviewControl();
        ctrl.ShowRevisionImage(Solid(40, 40, 0, 0, 255));
        ctrl.SetSwipeBefore(PngPreviewControl.CreateImage(Solid(40, 40, 255, 0, 0)));
        ctrl.SetSwipeBefore(null);
        ctrl.CenterFitForSize(Width, Height);

        using var bmp = ctrl.RenderToBitmap(Width, Height);

        bmp.GetPixel(Width / 2 - 40, Height / 2).ShouldBe(new SKColor(0, 0, 255));
        ctrl.IsSwipeActive.ShouldBeFalse();
    }

    [AvaloniaFact]
    public void DividerDrag_RealPointer_MovesDividerToPointer()
    {
        var ctrl = new PngPreviewControl();
        var window = new Window { Width = Width, Height = Height, Content = ctrl };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        ctrl.ShowRevisionImage(Solid(40, 40, 0, 0, 255));
        ctrl.SetSwipeBefore(PngPreviewControl.CreateImage(Solid(40, 40, 255, 0, 0)));
        float w = (float)ctrl.Bounds.Width;
        float y = (float)ctrl.Bounds.Height / 2;

        window.MouseDown(new Point(w / 2, y), MouseButton.Left);
        window.MouseMove(new Point(w / 4, y));
        window.MouseUp(new Point(w / 4, y), MouseButton.Left);

        ctrl.SwipeFraction.ShouldBe(0.25f, tolerance: 0.01f);
        window.Close();
    }
}
