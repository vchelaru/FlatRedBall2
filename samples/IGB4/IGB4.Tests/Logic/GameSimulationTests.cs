using System.Numerics;
using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class GameSimulationTests
{
    private const float Step = 1f / 60f;

    private static GameSimulation Create(int seed, int shooters = 1)
    {
        var positions = Enumerable.Range(0, shooters).Select(i => new Vector2(i * 100f, -330f)).ToList();
        return new GameSimulation(new GameTuning(), seed, positions, viewTop: 450f);
    }

    private static ShooterCommand[] Commands(int count, bool fire, float aim = MathF.PI / 2f) =>
        Enumerable.Repeat(new ShooterCommand(aim, fire, SpeedUp: false), count).ToArray();

    [Fact]
    public void Step_SameSeedAndCommands_ProducesSameGame()
    {
        var a = Create(seed: 7);
        var b = Create(seed: 7);

        for (int frame = 0; frame < 240; frame++)
        {
            var commands = Commands(1, fire: frame % 40 == 0, aim: 1.2f + frame * 0.002f);
            a.Step(Step, commands);
            b.Step(Step, commands);
        }

        a.Grid.Cells.ShouldBe(b.Grid.Cells, ignoreOrder: true);
        a.Shooters[0].Score.Score.ShouldBe(b.Shooters[0].Score.Score);
    }

    [Fact]
    public void Step_FireDuringCooldown_IsIgnored()
    {
        var sim = Create(seed: 1);

        sim.Step(Step, Commands(1, fire: true));
        sim.Step(Step, Commands(1, fire: true));

        sim.Shots.Count.ShouldBe(1);
        sim.Shooters[0].Queue.Count.ShouldBe(new GameTuning().NextBallCount + 1);
    }

    [Fact]
    public void Step_ShotFiredUp_LandsInGrid()
    {
        var sim = Create(seed: 3);
        var landed = new List<ShotLanded>();

        sim.Step(Step, Commands(1, fire: true));
        for (int frame = 0; frame < 120 && landed.Count == 0; frame++)
        {
            sim.Step(Step, Commands(1, fire: false));
            landed.AddRange(sim.Events.OfType<ShotLanded>());
        }

        landed.Count.ShouldBe(1);
        sim.Shots.ShouldBeEmpty();
        // The event carries what the score popup shows: exactly what the shot added.
        landed[0].Score.Points.ShouldBe(sim.Shooters[0].Score.Score);
        // Either the shot's ball sits in its cell, or it matched and was removed with its group.
        var resolution = landed[0].Resolution;
        if (sim.Grid.TryGetColor(resolution.AttachedCell, out int color))
            color.ShouldBe(landed[0].Shot.Color);
        else
            resolution.IsMatch.ShouldBeTrue();
    }

    [Fact]
    public void Step_TwoShooters_EachFiresFromOwnQueue()
    {
        var sim = Create(seed: 5, shooters: 2);

        sim.Step(Step, new[] { new ShooterCommand(MathF.PI / 2f, true, false), new ShooterCommand(MathF.PI / 2f, true, false) });

        sim.Shots.Select(s => s.ShooterIndex).ShouldBe(new[] { 0, 1 });
    }

    [Fact]
    public void Step_ShotOffSideWall_LandsTaggedBank()
    {
        var sim = Create(seed: 3);
        var landed = new List<ShotLanded>();

        // Aimed hard right (clamped short of horizontal), it hits the right wall before the grid.
        sim.Step(Step, Commands(1, fire: true, aim: 0f));
        for (int frame = 0; frame < 240 && landed.Count == 0; frame++)
        {
            sim.Step(Step, Commands(1, fire: false, aim: 0f));
            landed.AddRange(sim.Events.OfType<ShotLanded>());
        }

        landed.Count.ShouldBe(1);
        landed[0].Shot.WallBounces.ShouldBeGreaterThan(0);
    }
}
