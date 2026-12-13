using System;
using FlatRedBall2.Rendering;
using Microsoft.Xna.Framework;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests;

// Gum Forms polls the pointer itself, in CSS pixels, so its cursor needs the same CSS -> buffer
// scale as the engine cursor or taps miss Gum buttons on high-DPI phones.
// Writes Gum's static cursor slot, so it lives with the other Gum-static tests.
[Collection(HeadlessGumFormsCollection.Name)]
public class BrowserCanvasGumCursorTests
{
    private sealed class FakeCanvasApi : IBrowserCanvasApi
    {
        public int CssWidth => 375;
        public int CssHeight => 812;
        public double DevicePixelRatio => 2;
        public int BufferWidth { get; private set; }
        public int BufferHeight { get; private set; }
        public void SetBufferSize(int width, int height) { BufferWidth = width; BufferHeight = height; }
    }

    [Fact]
    public void Update_DevicePixelRatio2_ScalesGumCursorToBufferPixels()
    {
        var previous = Gum.Forms.FormsUtilities.Cursor;
        var gumCursor = new Gum.Input.Cursor(gameWindow: null);
        Gum.Forms.FormsUtilities.SetCursor(gumCursor);
        try
        {
            var engine = new FlatRedBallService { IsBrowserHost = true, BrowserCanvas = new FakeCanvasApi() };

            engine.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1 / 60.0)));

            gumCursor.TransformMatrix.M11.ShouldBe(2f);
            gumCursor.TransformMatrix.M22.ShouldBe(2f);
        }
        finally
        {
            Gum.Forms.FormsUtilities.SetCursor(previous);
        }
    }
}
