using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class OutlineBoxTests
{
    private static readonly OutlineRect Face = new(0, -44, 38, 0);

    [Fact]
    public void Fit_NoCovers_IsTheFaceWithEveryCornerRounded()
    {
        var box = OutlineBox.Fit(Face, [])!.Value;

        box.Rect.ShouldBe(Face);
        box.ShouldBe(new OutlineBox(Face, true, true, true, true));
    }

    [Fact]
    public void Fit_CoverOverTheBottom_ShrinksThatSideAndSquaresItsCorners()
    {
        var box = OutlineBox.Fit(Face, [new OutlineRect(-10, -60, 50, -30)])!.Value;

        box.ShouldBe(new OutlineBox(new OutlineRect(0, -30, 38, 0), TopLeft: true, TopRight: true, BottomRight: false, BottomLeft: false));
    }

    [Fact]
    public void Fit_CornerNotch_TakesTheLargerClearRectangle()
    {
        // A 6 wide, 14 tall notch out of the bottom-right corner: 32x44 beats 38x30.
        var box = OutlineBox.Fit(Face, [new OutlineRect(32, -50, 50, -30)])!.Value;

        box.ShouldBe(new OutlineBox(new OutlineRect(0, -44, 32, 0), TopLeft: true, TopRight: false, BottomRight: false, BottomLeft: true));
    }

    [Fact]
    public void Fit_CoverOverlapsTheResult_Never()
    {
        // Staircase: two covers stepping into the bottom-left.
        OutlineRect[] covers = [new(-10, -50, 20, -36), new(-10, -50, 26, -40)];

        var box = OutlineBox.Fit(Face, covers)!.Value;

        foreach (var c in covers)
            (c.Left < box.Rect.Right && c.Right > box.Rect.Left && c.Bottom < box.Rect.Top && c.Top > box.Rect.Bottom).ShouldBeFalse();
    }

    [Fact]
    public void Fit_CoverMissesByFloatNoise_IgnoresIt()
    {
        var box = OutlineBox.Fit(Face, [new OutlineRect(37.99999f, -44, 80, 0)])!.Value;

        box.Rect.ShouldBe(Face);
    }

    [Fact]
    public void Fit_FaceFullyCovered_IsNull()
    {
        OutlineBox.Fit(Face, [new OutlineRect(-1, -45, 39, 1)]).ShouldBeNull();
    }
}
