using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class NextBallLineTests
{
    [Fact]
    public void ScaleAt_FrontBallSlidingIntoShooter_GrowsToFullSize()
    {
        float waitingScale = 0.75f;

        NextBallLine.ScaleAt(0, slide: 0f, waitingScale).ShouldBe(0.75f);
        NextBallLine.ScaleAt(0, slide: 0.5f, waitingScale).ShouldBe(0.875f);
        NextBallLine.ScaleAt(0, slide: 1f, waitingScale).ShouldBe(1f);
        // Balls further back stay small the whole slide.
        NextBallLine.ScaleAt(1, slide: 0.5f, waitingScale).ShouldBe(0.75f);
    }

    [Fact]
    public void GrowIn_NewBall_StartsAtZeroAndEasesOutToFull()
    {
        float growSeconds = 0.2f;

        // Age 0 is the frame the ball is created, so its first drawn frame is never full size.
        NextBallLine.GrowIn(0f, growSeconds).ShouldBe(0f);
        // Ease-out: past the halfway size at half time.
        NextBallLine.GrowIn(0.1f, growSeconds).ShouldBeGreaterThan(0.5f);
        NextBallLine.GrowIn(0.2f, growSeconds).ShouldBe(1f);
        NextBallLine.GrowIn(5f, growSeconds).ShouldBe(1f);
    }
}

public class PopupFadeTests
{
    [Fact]
    public void Alpha_BeforeFadeWindow_IsOpaqueThenFallsToZero()
    {
        float lifetime = 1.2f;
        float fadeSeconds = 0.4f;

        PopupFade.Alpha(0.7f, lifetime, fadeSeconds).ShouldBe(1f);
        PopupFade.Alpha(1.0f, lifetime, fadeSeconds).ShouldBe(0.75f, tolerance: 0.0001f);
        PopupFade.Alpha(1.2f, lifetime, fadeSeconds).ShouldBe(0f, tolerance: 0.0001f);
    }
}
