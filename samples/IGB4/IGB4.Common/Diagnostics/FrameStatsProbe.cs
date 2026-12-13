using System.Diagnostics;
using System.Globalization;
using System.Text;
using FlatRedBall2;
using IGB4.Logic;

namespace IGB4.Diagnostics;

/// <summary>
/// Tracks how frame cost changes as a game goes on. Opt in with <c>--diag=framestats</c> (desktop) or
/// <c>?diag=framestats</c> (web): the game fires by itself, restarts when lost, and every
/// <see cref="IntervalFrames"/> frames writes one JSON line with frame time, draw calls, textures,
/// batch breaks, allocation, GC counts, and the screen's object counts. See <c>samples/IGB4/README.md</c>.
/// </summary>
public sealed class FrameStatsProbe
{
    public const string LinePrefix = "[igb4-framestats] ";
    private const string QueryToken = "diag=framestats";

    internal const int IntervalFrames = 300;

    /// <summary>The running probe, or null when not requested. Set once by <c>Game1</c>.</summary>
    public static FrameStatsProbe? Active { get; internal set; }

    /// <summary>Screen object counts as a JSON fragment (no braces); set by the screen, read once per interval.</summary>
    public Func<string>? Counts { get; set; }

    /// <summary>Times the screen restarted after a lost game.</summary>
    public int Restarts { get; set; }

    private readonly Action<string> _writeLine;
    private readonly Random _aimRandom = new(1);
    private readonly double[] _frameMs = new double[IntervalFrames];
    private readonly double[] _updateMs = new double[IntervalFrames];
    private readonly double[] _drawMs = new double[IntervalFrames];
    private readonly double[] _drawCalls = new double[IntervalFrames];
    private readonly double[] _sprites = new double[IntervalFrames];
    private readonly double[] _textures = new double[IntervalFrames];
    private readonly double[] _breaks = new double[IntervalFrames];
    private readonly double[] _hostMs = new double[IntervalFrames];
    private FlatRedBallService? _engine;
    private int _count;
    private int _interval;
    private long _frameStart;
    private long _intervalStart;
    private long _allocAtStart;
    private int _gen0, _gen1, _gen2;
    private string _breakPairs = "";

    public FrameStatsProbe(Action<string> writeLine) => _writeLine = writeLine;

    /// <summary>True when a desktop arg (<c>--diag=framestats</c>) or a URL query contains the opt-in.</summary>
    public static bool IsRequested(string? argOrQuery)
    {
        if (string.IsNullOrEmpty(argOrQuery)) return false;
        foreach (var token in argOrQuery.Split('?', '&'))
        {
            if (token.TrimStart('-').Equals(QueryToken, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>Turns on the engine counters this probe reads. Call after the engine is initialized.</summary>
    public void Attach(FlatRedBallService engine)
    {
        _engine = engine;
        engine.Performance.IsEnabled = true;
        engine.RenderDiagnostics.IsEnabled = true;
        ResetInterval();
    }

    private const int AimCandidates = 41;
    private readonly List<float> _matchingAims = new();

    /// <summary>
    /// Fires every step the cooldown allows. Aims straight (no wall bounce) at a ball the loaded color
    /// would land on, when one is in reach, so games last long enough to reach the late game; otherwise
    /// a random angle inside the clamp.
    /// </summary>
    public ShooterCommand NextCommand(GameSimulation sim, float clampRadians, float ballRadius)
    {
        var shooter = sim.Shooters[0];
        // Only aim when about to fire: the search runs per simulation step otherwise and inflates updateMs.
        if (shooter.Cooldown > 0.02f) return new ShooterCommand(shooter.AimAngle, Fire: false, SpeedUp: false);
        int color = shooter.Queue[0];
        _matchingAims.Clear();
        for (int i = 0; i < AimCandidates; i++)
        {
            float aim = MathF.PI / 2f + (2f * i / (AimCandidates - 1) - 1f) * clampRadians;
            if (FirstHitColor(sim, shooter.Position, aim, ballRadius) == color) _matchingAims.Add(aim);
        }
        float chosen = _matchingAims.Count > 0
            ? _matchingAims[_aimRandom.Next(_matchingAims.Count)]
            : MathF.PI / 2f + ((float)_aimRandom.NextDouble() * 2f - 1f) * clampRadians;
        return new ShooterCommand(chosen, Fire: true, SpeedUp: false);
    }

    // Color of the first grid ball a straight shot at this angle touches, or -1.
    private static int FirstHitColor(GameSimulation sim, System.Numerics.Vector2 origin, float angle, float ballRadius)
    {
        var dir = new System.Numerics.Vector2(MathF.Cos(angle), MathF.Sin(angle));
        float hitDistance = ballRadius * 2f;
        float bestT = float.MaxValue;
        int bestColor = -1;
        foreach (var (cell, cellColor) in sim.Grid.Cells)
        {
            var toBall = sim.ToWorld(cell) - origin;
            float t = System.Numerics.Vector2.Dot(toBall, dir);
            if (t <= 0f || t >= bestT) continue;
            float perpSquared = toBall.LengthSquared() - t * t;
            if (perpSquared > hitDistance * hitDistance) continue;
            bestT = t;
            bestColor = cellColor;
        }
        return bestColor;
    }

    public void BeginFrame() => _frameStart = Stopwatch.GetTimestamp();

    /// <summary>Call after Draw.</summary>
    public void EndFrame()
    {
        if (_engine == null) return;
        // PerformanceMonitor.LastProfile is internal; each stat's Current is the same last-frame value.
        var perf = _engine.Performance;
        _hostMs[_count] = Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;
        _frameMs[_count] = perf.FrameTotalMs.Current;
        _updateMs[_count] = perf.UpdateTotalMs.Current;
        _drawMs[_count] = perf.DrawTotalMs.Current;
        _drawCalls[_count] = perf.DrawCallCount.Current;
        _sprites[_count] = perf.SpriteCount.Current;
        _textures[_count] = perf.TextureCount.Current;
        _breaks[_count] = _engine.RenderDiagnostics.BatchBreakCount;
        _count++;
        if (_count < IntervalFrames) return;

        // Batch-type transitions of the interval's last frame, e.g. "SpriteBatch>GumRenderBatch".
        var sb = new StringBuilder();
        foreach (var b in _engine.RenderDiagnostics.BatchBreaks)
        {
            if (sb.Length > 0) sb.Append(',');
            sb.Append(b.PreviousBatch.GetType().Name).Append('>').Append(b.NextBatch.GetType().Name);
        }
        _breakPairs = sb.ToString();
        _writeLine(LinePrefix + FormatJson());
        _interval++;
        ResetInterval();
    }

    private void ResetInterval()
    {
        _count = 0;
        _intervalStart = Stopwatch.GetTimestamp();
        _allocAtStart = GC.GetTotalAllocatedBytes(precise: true);
        _gen0 = GC.CollectionCount(0);
        _gen1 = GC.CollectionCount(1);
        _gen2 = GC.CollectionCount(2);
    }

    private string FormatJson()
    {
        var gd = _engine!.GraphicsDevice.PresentationParameters;
        double wallSeconds = Stopwatch.GetElapsedTime(_intervalStart).TotalSeconds;
        var sb = new StringBuilder(1024);
        sb.Append("{\"interval\":").Append(_interval);
        sb.Append(",\"restarts\":").Append(Restarts);
        sb.Append(",\"backBuffer\":\"").Append(gd.BackBufferWidth).Append('x').Append(gd.BackBufferHeight).Append('"');
        sb.Append(",\"fps\":").Append(Num(IntervalFrames / wallSeconds));
        AppendStat(sb, "hostMs", _hostMs);
        AppendStat(sb, "frameMs", _frameMs);
        AppendStat(sb, "updateMs", _updateMs);
        AppendStat(sb, "drawMs", _drawMs);
        AppendStat(sb, "drawCalls", _drawCalls);
        AppendStat(sb, "sprites", _sprites);
        AppendStat(sb, "textures", _textures);
        AppendStat(sb, "batchBreaks", _breaks);
        sb.Append(",\"allocKBPerFrame\":").Append(Num((GC.GetTotalAllocatedBytes(precise: true) - _allocAtStart) / 1024.0 / IntervalFrames));
        sb.Append(",\"gc\":[").Append(GC.CollectionCount(0) - _gen0).Append(',')
            .Append(GC.CollectionCount(1) - _gen1).Append(',').Append(GC.CollectionCount(2) - _gen2).Append(']');
        var counts = Counts?.Invoke();
        if (!string.IsNullOrEmpty(counts)) sb.Append(',').Append(counts);
        sb.Append(",\"breakPairs\":\"").Append(_breakPairs).Append('"');
        sb.Append('}');
        return sb.ToString();
    }

    private static void AppendStat(StringBuilder sb, string name, double[] values)
    {
        var sorted = (double[])values.Clone();
        Array.Sort(sorted);
        sb.Append(",\"").Append(name).Append("\":[").Append(Num(sorted[sorted.Length / 2]))
            .Append(',').Append(Num(sorted[(int)(sorted.Length * 0.95)]))
            .Append(',').Append(Num(sorted[^1])).Append(']');
    }

    private static string Num(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
