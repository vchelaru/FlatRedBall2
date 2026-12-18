using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class ZoomSettleTests
{
    [Fact]
    public void Update_ScaleNeverChanged_IsSettled()
    {
        var settle = new ZoomSettle();

        settle.Update(2f, 0.016f).ShouldBeTrue();
        settle.Update(2f, 0.016f).ShouldBeTrue();
    }

    [Fact]
    public void Update_ScaleStopsChanging_SettlesAfterThreeFramesAndSettleTime()
    {
        var settle = new ZoomSettle();
        settle.Update(2f, 0.016f);

        settle.Update(2.2f, 0.016f).ShouldBeFalse();
        // Frames 1-2 after the change, and frame 3 before 0.15 s have passed, are not settled.
        settle.Update(2.2f, 0.05f).ShouldBeFalse();
        settle.Update(2.2f, 0.05f).ShouldBeFalse();
        settle.Update(2.2f, 0.04f).ShouldBeFalse();
        settle.Update(2.2f, 0.02f).ShouldBeTrue();
    }

    [Fact]
    public void Update_OneSlowFrameAfterAChange_IsNotSettled()
    {
        // A pinch's events don't arrive every frame, and a slow frame's input is read the frame after
        // it, so one long quiet frame (such as the atlas bake itself) must not count as settled.
        var settle = new ZoomSettle();
        settle.Update(2f, 0.016f);
        settle.Update(2.2f, 0.016f);

        settle.Update(2.2f, 0.5f).ShouldBeFalse();
    }
}
