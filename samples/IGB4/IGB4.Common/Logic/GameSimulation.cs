using System.Numerics;
using FlatRedBall2.Math;
using FlatRedBall2.Utilities;

namespace IGB4.Logic;

/// <summary>One shooter's input for one simulation step. Fire is a press, not a hold.</summary>
public readonly record struct ShooterCommand(float AimAngle, bool Fire, bool SpeedUp);

public sealed class ShooterState
{
    public required int Index { get; init; }
    public required Vector2 Position { get; init; }
    public float AimAngle { get; set; } = MathF.PI / 2f;
    public float Cooldown { get; set; }

    /// <summary>Queue[0] is the loaded ball; the rest wait in line beside the shooter.</summary>
    public List<int> Queue { get; } = new();

    public required ScoreKeeper Score { get; init; }
}

public sealed class ShotState
{
    public required int Id { get; init; }
    public required int ShooterIndex { get; init; }
    public required int Color { get; init; }
    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }

    /// <summary>Times the shot has bounced off a side wall. Any bounce makes it a bank shot.</summary>
    public int WallBounces { get; set; }
}

public abstract record SimEvent;
public sealed record RowAdded(int Row) : SimEvent;
public sealed record ShotFired(ShotState Shot) : SimEvent;
/// <param name="Impact">Where the shot stopped, in world space.</param>
/// <param name="Score">What the shot scored for its shooter; zero points and no tags when it only attached.</param>
public sealed record ShotLanded(ShotState Shot, ShotResolution Resolution, Vector2 Impact, ShotScore Score) : SimEvent;
public sealed record ShotEscaped(ShotState Shot) : SimEvent;
public sealed record GameEnded(int ShooterIndex) : SimEvent;

/// <summary>
/// The whole game state and rules, with no visuals and no device input. Advanced only by
/// <see cref="Step"/> with one <see cref="ShooterCommand"/> per shooter, and seeded, so the same
/// seed and command stream always produce the same game (the base for lockstep netplay).
/// </summary>
public sealed class GameSimulation
{
    private readonly GameTuning _tuning;
    private readonly GameRandom _random;
    private readonly float _viewTop;
    private int _nextShotId;

    /// <param name="shooterPositions">World position of each shooter; one entry per player.</param>
    /// <param name="viewTop">World Y of the top of the visible area. Buffer rows are kept above it.</param>
    public GameSimulation(GameTuning tuning, int seed, IReadOnlyList<Vector2> shooterPositions, float viewTop)
    {
        _tuning = tuning;
        _random = new GameRandom(seed);
        _viewTop = viewTop;

        Grid = new BallGrid(tuning.GridWidth, tuning.BallRadius);
        Speed = new ScrollSpeed(tuning.ScrollStartSpeed, tuning.ScrollRampPerSecond, tuning.ScrollMaxSpeed,
            tuning.ScrollBoostSpeed, tuning.ScrollBoostAcceleration);

        float halfField = tuning.GridWidth * tuning.BallRadius;
        WallMinX = -halfField + tuning.BallRadius;
        WallMaxX = halfField - tuning.BallRadius;
        GridOriginX = WallMinX;
        // Row StartRows - 1 is the top visible row; BufferRows more sit above the view.
        GridOriginY = viewTop - tuning.BallRadius - (tuning.StartRows - 1) * Grid.RowHeight;
        for (int row = 0; row < tuning.StartRows + tuning.BufferRows; row++)
            Grid.AddRow(row, NextColor);

        for (int i = 0; i < shooterPositions.Count; i++)
        {
            var shooter = new ShooterState { Index = i, Position = shooterPositions[i], Score = new ScoreKeeper(tuning.BallBaseValue) };
            for (int q = 0; q <= tuning.NextBallCount; q++)
                shooter.Queue.Add(NextColor());
            Shooters.Add(shooter);
        }
    }

    public BallGrid Grid { get; }
    public ScrollSpeed Speed { get; }
    public List<ShooterState> Shooters { get; } = new();
    public List<ShotState> Shots { get; } = new();
    public float GridOriginX { get; }
    public float GridOriginY { get; private set; }
    public Vector2 GridOrigin => new(GridOriginX, GridOriginY);
    public float WallMinX { get; }
    public float WallMaxX { get; }
    public bool IsGameOver { get; private set; }

    /// <summary>What happened during the last <see cref="Step"/>, in order.</summary>
    public List<SimEvent> Events { get; } = new();

    public Vector2 ToWorld(HexCoordinate cell) => GridOrigin + Grid.GetLocalPosition(cell);

    private int NextColor() => _random.Next(_tuning.ColorCount);

    /// <param name="commands">One per shooter, indexed like <see cref="Shooters"/>.</param>
    public void Step(float deltaSeconds, IReadOnlyList<ShooterCommand> commands)
    {
        Events.Clear();
        if (IsGameOver) return;

        bool speedUp = false;
        for (int i = 0; i < Shooters.Count; i++)
        {
            var shooter = Shooters[i];
            var command = commands[i];
            float clamp = _tuning.AimClampDegrees * MathF.PI / 180f;
            shooter.AimAngle = AimMath.ClampAngle(command.AimAngle, clamp);
            shooter.Cooldown = System.Math.Max(0f, shooter.Cooldown - deltaSeconds);
            speedUp |= command.SpeedUp;
            if (command.Fire && shooter.Cooldown <= 0f)
                Fire(shooter);
        }

        ScrollGrid(deltaSeconds, speedUp);
        MoveShots(deltaSeconds);

        foreach (var shooter in Shooters)
        {
            if (Grid.AnyBallWithin(shooter.Position - GridOrigin, _tuning.BallRadius + _tuning.ShooterRadius))
            {
                IsGameOver = true;
                Events.Add(new GameEnded(shooter.Index));
                return;
            }
        }
    }

    private void Fire(ShooterState shooter)
    {
        int color = shooter.Queue[0];
        shooter.Queue.RemoveAt(0);
        shooter.Queue.Add(NextColor());
        var shot = new ShotState
        {
            Id = _nextShotId++,
            ShooterIndex = shooter.Index,
            Color = color,
            Position = shooter.Position,
            Velocity = AimMath.Direction(shooter.AimAngle) * _tuning.ShotSpeed,
        };
        Shots.Add(shot);
        shooter.Cooldown = _tuning.FireCooldownSeconds;
        Events.Add(new ShotFired(shot));
    }

    private void ScrollGrid(float deltaSeconds, bool speedUp)
    {
        GridOriginY -= Speed.Update(deltaSeconds, speedUp) * deltaSeconds;
        while (GridOriginY + Grid.TopRow * Grid.RowHeight < _viewTop + _tuning.BufferRows * Grid.RowHeight)
        {
            int row = Grid.TopRow + 1;
            Grid.AddRow(row, NextColor);
            Events.Add(new RowAdded(row));
        }
    }

    private void MoveShots(float deltaSeconds)
    {
        float stickDistance = _tuning.BallRadius * 2f * 0.85f;
        float escapeY = _viewTop + (_tuning.BufferRows + 2) * Grid.RowHeight;

        // In fire order, so shots landing in the same step are judged in landing order.
        for (int i = 0; i < Shots.Count; i++)
        {
            var shot = Shots[i];
            var position = shot.Position + shot.Velocity * deltaSeconds;
            var velocity = shot.Velocity;
            AimMath.ReflectOffWalls(ref position, ref velocity, WallMinX, WallMaxX);
            if (MathF.Sign(velocity.X) != MathF.Sign(shot.Velocity.X)) shot.WallBounces++;
            shot.Position = position;
            shot.Velocity = velocity;

            var local = position - GridOrigin;
            if (Grid.AnyBallWithin(local, stickDistance))
            {
                Shots.RemoveAt(i--);
                Land(shot, local);
            }
            else if (position.Y > escapeY)
            {
                Shots.RemoveAt(i--);
                Events.Add(new ShotEscaped(shot));
            }
        }
    }

    private void Land(ShotState shot, Vector2 local)
    {
        var cell = Grid.FindAttachCell(local);
        if (cell == null)
        {
            Events.Add(new ShotEscaped(shot));
            return;
        }

        var resolution = Grid.Attach(cell.Value, shot.Color);
        bool split = resolution.IsMatch && ShotBonus.IsSplit(cell.Value, resolution.Matched.Select(m => m.Cell).ToList());
        var score = Shooters[shot.ShooterIndex].Score.ApplyShot(resolution.Matched.Count, resolution.Unconnected.Count,
            bank: shot.WallBounces > 0, split);
        Events.Add(new ShotLanded(shot, resolution, shot.Position, score));
    }
}
