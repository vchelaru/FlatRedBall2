using System;
using FlatRedBall2.Input;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Shouldly;
using Xunit;
using GumButtons = Gum.Input.Cursor.MouseButtonFlags;
using InputDevice = Gum.Wireframe.InputDevice;

namespace FlatRedBall2.Tests.Input;

// Browser input keeps only the latest mouse state, so a press and release that both land between
// two frames (a trackpad tap, a scripted click) never show up in Mouse.GetState. The web host
// records the browser's button events so each change still plays on its own frame.
public class CursorButtonEventTests
{
    private static MouseState Mouse(bool left = false, bool right = false) =>
        new MouseState(100, 100, 0,
            left ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
            right ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released);

    private static void Step(Cursor cursor, MouseState mouse, double seconds) =>
        cursor.Update(mouse, default(TouchCollection), TimeSpan.FromSeconds(seconds));

    [Fact]
    public void PressAndReleaseBetweenFrames_PlaysPressThenClickOnSeparateFrames()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);

        cursor.RecordButtonEvent(MouseButton.Left, isDown: true);
        cursor.RecordButtonEvent(MouseButton.Left, isDown: false);

        Step(cursor, Mouse(), 0.016);
        cursor.PrimaryPressed.ShouldBeTrue();
        cursor.PrimaryDown.ShouldBeTrue();
        cursor.PrimaryClick.ShouldBeFalse();

        Step(cursor, Mouse(), 0.033);
        cursor.PrimaryDown.ShouldBeFalse();
        cursor.PrimaryClick.ShouldBeTrue();

        Step(cursor, Mouse(), 0.05);
        cursor.PrimaryPressed.ShouldBeFalse();
        cursor.PrimaryClick.ShouldBeFalse();
    }

    [Fact]
    public void RightPressAndReleaseBetweenFrames_PlaysSecondaryPressThenClick()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);

        cursor.RecordButtonEvent(MouseButton.Right, isDown: true);
        cursor.RecordButtonEvent(MouseButton.Right, isDown: false);

        Step(cursor, Mouse(), 0.016);
        cursor.SecondaryPressed.ShouldBeTrue();
        Step(cursor, Mouse(), 0.033);
        cursor.SecondaryClick.ShouldBeTrue();
    }

    [Fact]
    public void EventsMatchingPolledState_PressAndClickFireOnce()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);

        cursor.RecordButtonEvent(MouseButton.Left, isDown: true);
        Step(cursor, Mouse(left: true), 0.016);
        cursor.PrimaryPressed.ShouldBeTrue();

        Step(cursor, Mouse(left: true), 0.033);
        cursor.PrimaryPressed.ShouldBeFalse();
        cursor.PrimaryDown.ShouldBeTrue();

        cursor.RecordButtonEvent(MouseButton.Left, isDown: false);
        Step(cursor, Mouse(), 0.05);
        cursor.PrimaryClick.ShouldBeTrue();

        Step(cursor, Mouse(), 0.066);
        cursor.PrimaryClick.ShouldBeFalse();
        cursor.PrimaryPressed.ShouldBeFalse();
    }

    [Fact]
    public void PointerMovedBeforeFramePlays_PressAndReleaseReportWhereTheyHappened()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);

        cursor.RecordButtonEvent(MouseButton.Left, isDown: true, x: 300, y: 200);
        cursor.RecordButtonEvent(MouseButton.Left, isDown: false, x: 300, y: 200);

        // The polled mouse has already moved on (100,100) by the time the frame runs.
        Step(cursor, Mouse(), 0.016);
        cursor.PrimaryPressed.ShouldBeTrue();
        cursor.ScreenPosition.ShouldBe(new System.Numerics.Vector2(300, 200));

        Step(cursor, Mouse(), 0.033);
        cursor.PrimaryClick.ShouldBeTrue();
        cursor.ScreenPosition.ShouldBe(new System.Numerics.Vector2(300, 200));

        Step(cursor, Mouse(), 0.05);
        cursor.ScreenPosition.ShouldBe(new System.Numerics.Vector2(100, 100));
    }

    [Fact]
    public void RepeatedDownWhileHeld_IsIgnored()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);
        cursor.RecordButtonEvent(MouseButton.Left, isDown: true);
        cursor.RecordButtonEvent(MouseButton.Left, isDown: true);

        Step(cursor, Mouse(left: true), 0.016);
        cursor.PrimaryPressed.ShouldBeTrue();
        Step(cursor, Mouse(left: true), 0.033);
        cursor.PrimaryPressed.ShouldBeFalse();
        cursor.PrimaryDown.ShouldBeTrue();
    }

    // Gum's BrowserInputEvents reports the buttons held after a press, or up after a release, not
    // the one that changed.
    [Fact]
    public void BrowserChange_ReleaseListsButtonsNeverHeld_OnlyTheHeldOneClicks()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);

        cursor.RecordBrowserButtonChange(GumButtons.Left, isDown: true, 300, 200, InputDevice.Mouse);
        cursor.RecordBrowserButtonChange(GumButtons.Left | GumButtons.Right | GumButtons.Middle,
            isDown: false, 300, 200, InputDevice.Mouse);

        Step(cursor, Mouse(), 0.016);
        cursor.PrimaryPressed.ShouldBeTrue();
        cursor.ScreenPosition.ShouldBe(new System.Numerics.Vector2(300, 200));
        Step(cursor, Mouse(), 0.033);
        cursor.PrimaryClick.ShouldBeTrue();
        cursor.SecondaryClick.ShouldBeFalse();
        Step(cursor, Mouse(), 0.05);
        cursor.PrimaryPressed.ShouldBeFalse();
        cursor.SecondaryPressed.ShouldBeFalse();
    }

    // Touches reach the cursor through TouchPanel; the mouse events a browser fires after a tap
    // would press it a second time.
    [Fact]
    public void BrowserChange_FromTouch_IsIgnored()
    {
        var cursor = new Cursor();
        Step(cursor, Mouse(), 0);

        cursor.RecordBrowserButtonChange(GumButtons.Left, isDown: true, 300, 200, InputDevice.TouchScreen);
        cursor.RecordBrowserButtonChange(GumButtons.None, isDown: false, 300, 200, InputDevice.TouchScreen);

        Step(cursor, Mouse(), 0.016);
        cursor.PrimaryPressed.ShouldBeFalse();
        Step(cursor, Mouse(), 0.033);
        cursor.PrimaryClick.ShouldBeFalse();
    }
}
