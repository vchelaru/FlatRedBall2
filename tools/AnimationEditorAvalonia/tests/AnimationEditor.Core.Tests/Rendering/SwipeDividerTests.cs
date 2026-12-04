using AnimationEditor.Core.Rendering;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Rendering;

public class SwipeDividerTests
{
    [Fact]
    public void Clips_HalfWay_BeforeOnLeftAfterOnRight()
    {
        float fraction = 0.5f;
        float width = 400f, height = 300f;

        var (before, after) = SwipeDivider.Clips(fraction, width, height);

        before.ShouldBe(new SwipeClip(0f, 0f, 200f, 300f));
        after.ShouldBe(new SwipeClip(200f, 0f, 400f, 300f));
    }

    [Fact]
    public void FractionAt_PointerOutsideViewport_ClampsToEdges()
    {
        float width = 400f;

        SwipeDivider.FractionAt(-50f, width).ShouldBe(0f);
        SwipeDivider.FractionAt(500f, width).ShouldBe(1f);
        SwipeDivider.FractionAt(100f, width).ShouldBe(0.25f);
    }

    [Fact]
    public void IsOnDivider_WithinGrabTolerance_True_FartherAway_False()
    {
        float fraction = 0.5f, width = 400f;   // divider at x = 200

        SwipeDivider.IsOnDivider(200f + SwipeDivider.GrabTolerance, fraction, width).ShouldBeTrue();
        SwipeDivider.IsOnDivider(200f + SwipeDivider.GrabTolerance + 1f, fraction, width).ShouldBeFalse();
    }
}
