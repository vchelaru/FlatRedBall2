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
}
