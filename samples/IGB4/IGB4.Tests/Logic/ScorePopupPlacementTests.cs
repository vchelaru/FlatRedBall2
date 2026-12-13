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
    public void OverlayFont_FullSize_RastersAtExactDrawnSize()
    {
        // 30 design units at 0.8 px per unit (a 450x800 window) is 24 px, drawn 1:1 so the "+" keeps its stroke.
        var font = ScorePopupPlacement.OverlayFont(popScale: 1f, endFontSize: 30f, outline: 2f, pixelsPerUnit: 0.8f);

        font.ShouldBe(new PopupFont(FontSize: 24, FontScale: 1f, Outline: 2));
    }

    [Fact]
    public void OverlayFont_Overshoot_KeepsFullSizeRasterAndScalesIt()
    {
        // Gum's oversampling ignores FontScale, so the animated scale draws the one full-size raster
        // instead of building a font per scale. 30 units at 2 px per unit is 60 px.
        var font = ScorePopupPlacement.OverlayFont(popScale: 1.3f, endFontSize: 30f, outline: 2f, pixelsPerUnit: 2f);

        font.ShouldBe(new PopupFont(FontSize: 60, FontScale: 1.3f, Outline: 4));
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
