using System.Numerics;
using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class ScorePopupPlacementTests
{
    [Fact]
    public void Anchor_PoppedGroup_ReturnsCentroid()
    {
        var popped = new[] { new Vector2(0f, 100f), new Vector2(40f, 100f), new Vector2(20f, 130f) };

        var anchor = ScorePopupPlacement.Anchor(popped);

        anchor.X.ShouldBe(20f, tolerance: 0.001f);
        anchor.Y.ShouldBe(110f, tolerance: 0.001f);
    }

    [Fact]
    public void WorldPositionAt_HalfLife_RisesHalfOfRise()
    {
        var anchor = new Vector2(20f, 110f);
        float rise = 40f;

        var position = ScorePopupPlacement.WorldPositionAt(anchor, age: 0.9f, lifetime: 1.8f, rise);

        // World Y is up, so rising adds to Y.
        position.ShouldBe(new Vector2(20f, 130f));
    }

    [Fact]
    public void OverlayFontSize_DoubleScaleWindow_RastersAtLargestDrawnSize()
    {
        // 24 design units at 2 px per unit, times the largest scale the pop-in reaches (1.3).
        ScorePopupPlacement.OverlayFontSize(endFontSize: 24f, pixelsPerUnit: 2f).ShouldBe(62);
    }

    [Fact]
    public void OverlayFontScale_FullSizeAndOvershoot_NeverExceedsOne()
    {
        // Above 1, Gum would rebuild the oversampled font on every frame of the animation.
        ScorePopupPlacement.OverlayFontScale(1.3f).ShouldBe(1f, tolerance: 0.0001f);
        ScorePopupPlacement.OverlayFontScale(0.65f).ShouldBe(0.5f, tolerance: 0.0001f);
        ScorePopupPlacement.OverlayFontScale(2f).ShouldBe(1f);
    }

    [Fact]
    public void ViewportToBackBuffer_Pillarboxed_AddsSideBar()
    {
        // A 1000 px wide window showing a 540x900 design at 1 px per unit has 230 px bars each side.
        var point = ScorePopupPlacement.ViewportToBackBuffer(new Vector2(10f, 20f),
            backBufferWidth: 1000, backBufferHeight: 900, viewportWidth: 540f, viewportHeight: 900f);

        point.ShouldBe(new Vector2(240f, 20f));
    }
}
