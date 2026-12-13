using System;
using System.Numerics;
using FlatRedBall2.Input;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Shouldly;
using Xunit;

using XnaVector2 = Microsoft.Xna.Framework.Vector2;

namespace FlatRedBall2.Tests.Input;

// On the web, the browser reports pointers in CSS pixels while the back buffer is CSS size times
// devicePixelRatio; PointerScale maps the former onto the latter.
public class CursorPointerScaleTests
{
    private static MouseState MouseAt(int x, int y) =>
        new MouseState(x, y, 0, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);

    [Fact]
    public void ScreenPosition_PointerScale2_MouseIsScaledToBufferPixels()
    {
        var cursor = new Cursor { PointerScale = new Vector2(2f, 2f) };

        cursor.Update(MouseAt(100, 50), default, TimeSpan.Zero);

        cursor.ScreenPosition.ShouldBe(new Vector2(200, 100));
    }

    [Fact]
    public void ScreenPosition_PointerScale2_TouchIsScaledToBufferPixels()
    {
        var cursor = new Cursor { PointerScale = new Vector2(2f, 2f) };
        var touch = new TouchCollection(new[] { new TouchLocation(1, TouchLocationState.Pressed, new XnaVector2(30, 40)) });

        cursor.Update(MouseAt(0, 0), touch, TimeSpan.Zero);

        cursor.ScreenPosition.ShouldBe(new Vector2(60, 80));
    }
}
