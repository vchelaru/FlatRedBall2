using System.Numerics;
using IGB4.Diagnostics;
using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Diagnostics;

public class FrameStatsProbeTests
{
    [Fact]
    public void IsRequested_DesktopArgOrWebQuery_True()
    {
        FrameStatsProbe.IsRequested("--diag=framestats").ShouldBeTrue();
        FrameStatsProbe.IsRequested("?frames=10&diag=framestats").ShouldBeTrue();
        FrameStatsProbe.IsRequested("?diag=popframe").ShouldBeFalse();
        FrameStatsProbe.IsRequested(null).ShouldBeFalse();
    }

    [Fact]
    public void NextCommand_ReadyToFire_FiresInsideClamp()
    {
        var tuning = new GameTuning();
        var probe = new FrameStatsProbe(_ => { });
        float clamp = tuning.AimClampDegrees * MathF.PI / 180f;

        for (int seed = 0; seed < 20; seed++)
        {
            var sim = new GameSimulation(tuning, seed, new[] { new Vector2(0f, -330f) }, viewTop: 450f);
            var command = probe.NextCommand(sim, clamp, tuning.BallRadius);
            command.Fire.ShouldBeTrue();
            command.AimAngle.ShouldBeInRange(MathF.PI / 2f - clamp, MathF.PI / 2f + clamp);
        }
    }

    [Fact]
    public void NextCommand_DuringCooldown_HoldsFire()
    {
        var tuning = new GameTuning();
        var sim = new GameSimulation(tuning, 1, new[] { new Vector2(0f, -330f) }, viewTop: 450f);
        sim.Shooters[0].Cooldown = tuning.FireCooldownSeconds;

        new FrameStatsProbe(_ => { }).NextCommand(sim, 0.2f, tuning.BallRadius).Fire.ShouldBeFalse();
    }
}
