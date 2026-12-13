using IGB4.Diagnostics;
using Shouldly;

namespace IGB4.Tests.Diagnostics;

public class PopFrameProbeTests
{
    [Fact]
    public void IsRequested_DesktopArgOrWebQuery_True()
    {
        PopFrameProbe.IsRequested("--diag=popframe").ShouldBeTrue();
        PopFrameProbe.IsRequested("?frames=10&diag=popframe").ShouldBeTrue();
        PopFrameProbe.IsRequested("?diag=gumctor").ShouldBeFalse();
        PopFrameProbe.IsRequested(null).ShouldBeFalse();
    }

    [Fact]
    public void NextCommand_AnyCall_FiresInsideClamp()
    {
        var probe = new PopFrameProbe(_ => { });
        float clamp = 0.2f;

        for (int i = 0; i < 50; i++)
        {
            var command = probe.NextCommand(clamp);
            command.Fire.ShouldBeTrue();
            command.AimAngle.ShouldBeInRange(MathF.PI / 2f - clamp, MathF.PI / 2f + clamp);
        }
    }
}
