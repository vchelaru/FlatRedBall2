using System;
using Vector2 = System.Numerics.Vector2;
using FlatRedBall2.Rendering;
using Microsoft.Xna.Framework;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests;

// On the web the canvas back buffer must be CSS size times devicePixelRatio, or phones upscale a
// low-resolution buffer and everything looks pixelated.
public class BrowserCanvasTests
{
    private sealed class FakeCanvasApi : IBrowserCanvasApi
    {
        public int CssWidth { get; set; }
        public int CssHeight { get; set; }
        public double DevicePixelRatio { get; set; } = 1;
        public int BufferWidth { get; set; }
        public int BufferHeight { get; set; }
        public int SetCount;
        public void SetBufferSize(int width, int height)
        {
            SetCount++;
            BufferWidth = width;
            BufferHeight = height;
        }
    }

    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(1 / 60.0));

    [Fact]
    public void Update_DevicePixelRatio2_BufferIsCssSizeTimesRatio()
    {
        var api = new FakeCanvasApi { CssWidth = 375, CssHeight = 812, DevicePixelRatio = 2, BufferWidth = 375, BufferHeight = 812 };
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserCanvas = api };

        engine.Update(Frame);

        api.BufferWidth.ShouldBe(750);
        api.BufferHeight.ShouldBe(1624);
        engine.Input.InternalCursor.PointerScale.ShouldBe(new Vector2(2f, 2f));
    }

    [Fact]
    public void Update_FractionalRatio_BufferRoundsAndPointerScaleIsBufferOverCss()
    {
        // 412 * 2.625 = 1081.5, 915 * 2.625 = 2401.875
        var api = new FakeCanvasApi { CssWidth = 412, CssHeight = 915, DevicePixelRatio = 2.625 };
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserCanvas = api };

        engine.Update(Frame);

        api.BufferWidth.ShouldBe(1082);
        api.BufferHeight.ShouldBe(2402);
        engine.Input.InternalCursor.PointerScale.X.ShouldBe(1082f / 412f, tolerance: 0.0001f);
    }

    [Fact]
    public void Update_BufferAlreadyMatches_DoesNotResetCanvas()
    {
        // Assigning canvas.width clears the drawing buffer, so it must only happen on a change.
        var api = new FakeCanvasApi { CssWidth = 375, CssHeight = 812, DevicePixelRatio = 2, BufferWidth = 750, BufferHeight = 1624 };
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserCanvas = api };

        engine.Update(Frame);

        api.SetCount.ShouldBe(0);
    }
}
