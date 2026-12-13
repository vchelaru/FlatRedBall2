using System.Numerics;
using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TapGestureTests
{
    [Fact]
    public void Release_MovedLessThanSlop_IsATap()
    {
        var gesture = new TapGesture(slopPixels: 10);
        gesture.Press(new Vector2(100, 100));

        gesture.Move(new Vector2(106, 104));

        gesture.IsDragging.ShouldBeFalse();
        gesture.Release().ShouldBeTrue();
    }

    [Fact]
    public void Release_MovedPastSlop_IsADragNotATap()
    {
        var gesture = new TapGesture(slopPixels: 10);
        gesture.Press(new Vector2(100, 100));

        gesture.Move(new Vector2(112, 100));
        // Coming back near the start does not turn a drag back into a tap.
        gesture.Move(new Vector2(101, 100));

        gesture.IsDragging.ShouldBeTrue();
        gesture.Release().ShouldBeFalse();
    }

    [Fact]
    public void Release_AfterCancel_IsNotATap()
    {
        // A second finger (pinch) cancels the tap.
        var gesture = new TapGesture(slopPixels: 10);
        gesture.Press(new Vector2(100, 100));

        gesture.Cancel();

        gesture.Release().ShouldBeFalse();
    }

    [Fact]
    public void Release_WithoutPress_IsNotATap() => new TapGesture(slopPixels: 10).Release().ShouldBeFalse();
}
