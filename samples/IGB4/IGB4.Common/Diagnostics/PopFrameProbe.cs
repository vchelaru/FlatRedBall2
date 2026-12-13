using System.Diagnostics;
using System.Globalization;
using System.Text;
using IGB4.Logic;

namespace IGB4.Diagnostics;

/// <summary>
/// Measures what a ball pop costs in real frames. Opt in with <c>--diag=popframe</c> (desktop) or
/// <c>?diag=popframe</c> (web): the game fires by itself, and each frame's CPU time (Update start to
/// Draw end) is sorted into the frame a matching shot lands, the worst frame in the
/// <see cref="WindowSeconds"/> after it (particles burst during this window), and frames with no pop
/// nearby. A lost game restarts the screen; after <see cref="TargetPops"/> pops it hands one JSON line to the writer.
/// See <c>samples/IGB4/README.md</c>.
/// </summary>
public sealed class PopFrameProbe
{
    public const string LinePrefix = "[igb4-popframe] ";
    private const string QueryToken = "diag=popframe";

    internal const int TargetPops = 20;
    internal const float WindowSeconds = 0.6f;

    /// <summary>The running probe, or null when not requested. Set once by <c>Game1</c>.</summary>
    public static PopFrameProbe? Active { get; internal set; }

    private readonly Action<string> _writeLine;
    // Fixed seed: which way the auto-fire aims is the same every run.
    private readonly Random _aimRandom = new(1);
    private readonly List<double> _landing = new();
    private readonly List<double> _windowMax = new();
    private readonly List<double> _idle = new();
    private bool _popThisFrame;
    private float _windowLeft;
    private double _currentWindowMax;
    private long _frameStart;
    private bool _done;

    /// <summary>The report has been written.</summary>
    public bool IsDone => _done;

    public PopFrameProbe(Action<string> writeLine) => _writeLine = writeLine;

    /// <summary>True when a desktop arg (<c>--diag=popframe</c>) or a URL query contains the opt-in.</summary>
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

    /// <summary>Fires every step the cooldown allows, at a random angle inside the clamp.</summary>
    public ShooterCommand NextCommand(float clampRadians)
    {
        float aim = MathF.PI / 2f + ((float)_aimRandom.NextDouble() * 2f - 1f) * clampRadians;
        return new ShooterCommand(aim, Fire: true, SpeedUp: false);
    }

    /// <summary>A matching shot landed this frame.</summary>
    public void MarkPop() => _popThisFrame = true;

    public void BeginFrame() => _frameStart = Stopwatch.GetTimestamp();

    /// <summary>Call after Draw. <paramref name="deltaSeconds"/> is this frame's game time.</summary>
    public void EndFrame(float deltaSeconds)
    {
        if (_done) return;
        double ms = Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;

        if (_popThisFrame)
        {
            _popThisFrame = false;
            CloseWindow();
            _landing.Add(ms);
            _windowLeft = WindowSeconds;
            _currentWindowMax = 0;
        }
        else if (_windowLeft > 0f)
        {
            _currentWindowMax = System.Math.Max(_currentWindowMax, ms);
            _windowLeft -= deltaSeconds;
            if (_windowLeft <= 0f) CloseWindow();
        }
        else
        {
            _idle.Add(ms);
        }

        if (_landing.Count >= TargetPops && _windowLeft <= 0f)
        {
            CloseWindow();
            _done = true;
            _writeLine(LinePrefix + FormatJson());
        }
    }

    private void CloseWindow()
    {
        if (_landing.Count > _windowMax.Count) _windowMax.Add(_currentWindowMax);
        _windowLeft = 0f;
    }

    private string FormatJson()
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var sb = new StringBuilder(512);
        sb.Append("{\"configuration\":\"").Append(configuration).Append('"');
        sb.Append(",\"pops\":").Append(_landing.Count);
        if (_landing.Count > 0)
        {
            sb.Append(",\"firstLandingMs\":").Append(Num(_landing[0]));
            sb.Append(",\"firstWindowMaxMs\":").Append(Num(_windowMax[0]));
        }
        AppendStats(sb, "landingMs", _landing);
        AppendStats(sb, "windowMaxMs", _windowMax);
        AppendStats(sb, "idleMs", _idle);
        sb.Append('}');
        return sb.ToString();
    }

    private static void AppendStats(StringBuilder sb, string name, List<double> samples)
    {
        if (samples.Count == 0) return;
        var stats = GumConstructionBenchmark.Summarize(samples.ToArray());
        sb.Append(",\"").Append(name).Append("\":{\"median\":").Append(Num(stats.Median))
            .Append(",\"mean\":").Append(Num(stats.Mean))
            .Append(",\"min\":").Append(Num(stats.Min))
            .Append(",\"max\":").Append(Num(stats.Max))
            .Append(",\"n\":").Append(samples.Count).Append('}');
    }

    private static string Num(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
