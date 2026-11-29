using System;
using System.Numerics;
using FlatRedBall2.Input;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Input;

public class CursorRelativeModeTests
{
    private sealed class FakeWindow : ICursorWindow
    {
        public bool IsMouseVisible { get; set; } = true;
        public (int X, int Y)? LastWarp;
        public void WarpMouse(int x, int y) => LastWarp = (x, y);
    }

    private static MouseState Mouse(int x, int y) =>
        new MouseState(x, y, 0, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);

    private static void Step(Cursor cursor, int x, int y) =>
        cursor.Update(Mouse(x, y), default(TouchCollection), TimeSpan.Zero);

    private static (Cursor, FakeWindow) Setup()
    {
        var window = new FakeWindow();
        var cursor = new Cursor { WindowClientSize = (800, 600), Window = window };
        return (cursor, window);
    }

    [Fact]
    public void IsRelativeMode_Enabled_HidesMouseAndHoldsItAtCenter()
    {
        var (cursor, window) = Setup();
        cursor.IsRelativeMode = true;

        Step(cursor, 100, 100);

        cursor.IsRelativeModeActive.ShouldBeTrue();
        window.IsMouseVisible.ShouldBeFalse();
        window.LastWarp.ShouldBe((400, 300));
        // The engaging frame has no baseline, so no delta.
        cursor.ScreenPositionDelta.ShouldBe(Vector2.Zero);
    }

    [Fact]
    public void ScreenPositionDelta_RelativeMode_ReportsMovementFromCenter()
    {
        var (cursor, _) = Setup();
        cursor.IsRelativeMode = true;
        Step(cursor, 100, 100);

        Step(cursor, 430, 290);

        cursor.ScreenPositionDelta.ShouldBe(new Vector2(30, -10));
    }

    [Fact]
    public void IsRelativeMode_FocusLost_ReleasesMouseUntilRefocused()
    {
        var (cursor, window) = Setup();
        cursor.IsRelativeMode = true;
        Step(cursor, 400, 300);

        cursor.IsWindowFocused = false;
        window.LastWarp = null;
        Step(cursor, 900, 300);

        cursor.IsRelativeModeActive.ShouldBeFalse();
        window.IsMouseVisible.ShouldBeTrue();
        window.LastWarp.ShouldBeNull();

        // Coming back must not report the jump from wherever the mouse was as movement.
        cursor.IsWindowFocused = true;
        Step(cursor, 50, 50);
        cursor.IsRelativeModeActive.ShouldBeTrue();
        cursor.ScreenPositionDelta.ShouldBe(Vector2.Zero);
    }

    [Fact]
    public void IsRelativeMode_Disabled_RestoresVisibilityAndReportsAbsoluteDelta()
    {
        var (cursor, window) = Setup();
        cursor.IsRelativeMode = true;
        Step(cursor, 400, 300);

        cursor.IsRelativeMode = false;
        Step(cursor, 410, 300);
        Step(cursor, 415, 302);

        window.IsMouseVisible.ShouldBeTrue();
        cursor.ScreenPositionDelta.ShouldBe(new Vector2(5, 2));
    }

    [Fact]
    public void IsRelativeModeActive_NoWindow_StaysFalse()
    {
        // Headless or a platform that can't warp the mouse (web): the request is held but not engaged.
        var cursor = new Cursor { WindowClientSize = (800, 600), IsRelativeMode = true };

        Step(cursor, 100, 100);

        cursor.IsRelativeModeActive.ShouldBeFalse();
    }
}
