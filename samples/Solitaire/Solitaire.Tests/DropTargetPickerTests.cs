using Shouldly;
using Solitaire.Board;
using Xunit;

namespace Solitaire.Tests;

public class DropTargetPickerTests
{
    [Fact]
    public void Pick_OverlapsTwoZones_ReturnsLargestOverlap()
    {
        var dragged = new WorldRect(Left: 70, Bottom: 0, Right: 150, Top: 112);
        var left = new WorldRect(0, -500, 100, 120);    // 30 units of overlap
        var right = new WorldRect(100, -500, 200, 120); // 50 units of overlap

        var picked = DropTargetPicker.Pick(dragged, new[] { ("left", left), ("right", right) });

        picked.ShouldBe("right");
    }

    [Fact]
    public void Pick_EqualOverlap_ReturnsNearestCenter()
    {
        // Both zones fully contain the dragged card's width; the one whose center is closer wins.
        var dragged = new WorldRect(Left: 40, Bottom: 0, Right: 60, Top: 20);
        var near = new WorldRect(0, -10, 100, 30);
        var far = new WorldRect(0, -10, 200, 30);

        var picked = DropTargetPicker.Pick(dragged, new[] { ("far", far), ("near", near) });

        picked.ShouldBe("near");
    }

    [Fact]
    public void Pick_NoOverlap_ReturnsNull()
    {
        var dragged = new WorldRect(Left: 300, Bottom: 0, Right: 380, Top: 112);
        var zone = new WorldRect(0, 0, 100, 112);

        DropTargetPicker.Pick(dragged, new[] { ("only", zone) }).ShouldBeNull();
    }
}
