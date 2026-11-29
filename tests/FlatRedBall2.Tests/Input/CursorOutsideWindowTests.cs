using System;
using System.Numerics;
using FlatRedBall2.Input;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Input;

// Desktop (KNI SDL2) reports the global mouse position and global button state, so the cursor
// sees the mouse, and clicks made in other apps, while it is outside the game window.
public class CursorOutsideWindowTests
{
    private static MouseState Mouse(int x, int y, bool left = false, bool right = false) =>
        new MouseState(x, y, 0,
            left ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
            right ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released);

    private static Cursor WindowedCursor() => new Cursor { WindowClientSize = (800, 600) };

    private static void Step(Cursor cursor, MouseState mouse, double seconds) =>
        cursor.Update(mouse, default(TouchCollection), TimeSpan.FromSeconds(seconds));

    [Fact]
    public void ScreenPosition_MouseOutsideWindow_KeepsUpdating()
    {
        var cursor = WindowedCursor();
        Step(cursor, Mouse(400, 300), 0);

        Step(cursor, Mouse(-50, 700), 0.01);

        cursor.ScreenPosition.ShouldBe(new Vector2(-50, 700));
    }

    [Fact]
    public void PrimaryClick_PressStartsOutsideWindow_DoesNotRegister()
    {
        var cursor = WindowedCursor();
        Step(cursor, Mouse(900, 300), 0);

        Step(cursor, Mouse(900, 300, left: true, right: true), 0.01);
        cursor.PrimaryPressed.ShouldBeFalse();
        cursor.SecondaryPressed.ShouldBeFalse();

        // Dragged into the window and released there: still not a click.
        Step(cursor, Mouse(400, 300, left: true, right: true), 0.02);
        cursor.PrimaryDown.ShouldBeFalse();
        Step(cursor, Mouse(400, 300), 0.03);
        cursor.PrimaryClick.ShouldBeFalse();
        cursor.SecondaryClick.ShouldBeFalse();
    }

    [Fact]
    public void PrimaryClick_PressInsideReleasedOutside_Fires()
    {
        var cursor = WindowedCursor();
        Step(cursor, Mouse(400, 300), 0);
        Step(cursor, Mouse(400, 300, left: true), 0.01);

        Step(cursor, Mouse(900, -20, left: true), 0.02);
        cursor.PrimaryDown.ShouldBeTrue();
        cursor.ScreenPosition.ShouldBe(new Vector2(900, -20));

        Step(cursor, Mouse(900, -20), 0.03);
        cursor.PrimaryClick.ShouldBeTrue();
    }

    [Fact]
    public void PrimaryPressed_WindowUnfocused_DoesNotRegister()
    {
        // A click in another app over the game window's area must not reach the game.
        var cursor = WindowedCursor();
        cursor.IsWindowFocused = false;
        Step(cursor, Mouse(400, 300), 0);

        Step(cursor, Mouse(400, 300, left: true), 0.01);

        cursor.PrimaryPressed.ShouldBeFalse();
    }
}
