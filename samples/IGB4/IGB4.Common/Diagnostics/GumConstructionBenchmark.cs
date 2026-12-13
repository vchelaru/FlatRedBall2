using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Gum.Wireframe;
using IGB4.Components;

namespace IGB4.Diagnostics;

/// <summary>
/// Times Gum construction for a fixed workload: the Gum objects a ball pop built back when balls were
/// Gum components, one <see cref="BallGum"/> per popped ball, <see cref="ParticlesPerBall"/> more per
/// ball, and one <see cref="ScorePopupGum"/>. Balls are atlas sprites now (<c>BallAtlas</c>), so only
/// the popup is still built per pop; the workload stays fixed as a Gum construction baseline. Opt in with <c>--diag=gumctor</c> (desktop) or
/// <c>?diag=gumctor</c> (web); see <c>samples/IGB4/README.md</c>.
/// </summary>
/// <remarks>
/// The pop composition is fixed here rather than read from <c>igb4.tuning.json</c>, so a tuning change
/// never moves the baseline. Objects are constructed only, never added to managers, so this measures
/// what Gum's constructors and the generated code cost and nothing else. Timings are taken over
/// batches of <see cref="BatchSize"/> because the browser's clock is coarse (about 0.1 ms).
/// </remarks>
public static class GumConstructionBenchmark
{
    public const string LinePrefix = "[igb4-gumctor] ";
    private const string QueryToken = "diag=gumctor";

    internal const int BallsPerPop = 10;
    internal const int ParticlesPerBall = 7;
    private const int BatchSize = 10;
    private const int BallGumBatches = 40;
    private const int PopupBatches = 20;
    private const int PopEvents = 24;
    private const int ColorCount = 5;

    /// <summary>True when a desktop arg (<c>--diag=gumctor</c>) or a URL query contains the opt-in.</summary>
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

    /// <summary>Runs every phase and returns one JSON object. Needs the Gum project already loaded.</summary>
    public static string Run()
    {
        int colorIndex = 0;
        BallGum NewBall() => new BallGum { BallColorCategoryState = (BallGum.BallColorCategory)(colorIndex++ % ColorCount) };

        // The first of each type pays one-time costs (JIT/interpreter warmup, element lookups). In the
        // game BallGum is always warm by the first pop, but the first ScorePopupGum is built mid-play.
        double coldBallMs = Time(() => NewBall());
        double coldPopupMs = Time(() => new ScorePopupGum());

        for (int i = 0; i < BatchSize; i++) { NewBall(); new ScorePopupGum(); }

        GC.Collect();
        var ballSamples = new double[BallGumBatches];
        for (int b = 0; b < BallGumBatches; b++)
            ballSamples[b] = Time(() => { for (int i = 0; i < BatchSize; i++) NewBall(); }) / BatchSize;

        GC.Collect();
        var popupSamples = new double[PopupBatches];
        for (int b = 0; b < PopupBatches; b++)
            popupSamples[b] = Time(() => { for (int i = 0; i < BatchSize; i++) new ScorePopupGum(); }) / BatchSize;

        GC.Collect();
        var popSamples = new double[PopEvents];
        for (int e = 0; e < PopEvents; e++)
        {
            popSamples[e] = Time(() =>
            {
                for (int i = 0; i < BallsPerPop * (1 + ParticlesPerBall); i++) NewBall();
                new ScorePopupGum();
            });
        }

        return FormatJson(coldBallMs, coldPopupMs, Summarize(ballSamples), Summarize(popupSamples), Summarize(popSamples));
    }

    internal readonly record struct Stats(double Median, double Mean, double Min, double Max);

    internal static Stats Summarize(double[] samples)
    {
        var sorted = (double[])samples.Clone();
        Array.Sort(sorted);
        int mid = sorted.Length / 2;
        double median = sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
        return new Stats(median, sorted.Average(), sorted[0], sorted[^1]);
    }

    private static double Time(Action action)
    {
        long start = Stopwatch.GetTimestamp();
        action();
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static string FormatJson(double coldBallMs, double coldPopupMs, Stats ball, Stats popup, Stats pop)
    {
        var gumVersion = typeof(GraphicalUiElement).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        // Strip the "+<commit hash>" build metadata.
        int plus = gumVersion.IndexOf('+');
        if (plus >= 0) gumVersion = gumVersion[..plus];
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var sb = new StringBuilder(512);
        sb.Append("{\"gum\":\"").Append(gumVersion).Append('"');
        sb.Append(",\"configuration\":\"").Append(configuration).Append('"');
        sb.Append(",\"runtime\":\"").Append(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription).Append('"');
        sb.Append(",\"pop\":{\"balls\":").Append(BallsPerPop).Append(",\"particlesPerBall\":").Append(ParticlesPerBall)
            .Append(",\"ballGums\":").Append(BallsPerPop * (1 + ParticlesPerBall)).Append(",\"scorePopups\":1}");
        sb.Append(",\"coldMs\":{\"BallGum\":").Append(Num(coldBallMs)).Append(",\"ScorePopupGum\":").Append(Num(coldPopupMs)).Append('}');
        AppendStats(sb, "BallGumMs", ball, BallGumBatches * BatchSize);
        AppendStats(sb, "ScorePopupGumMs", popup, PopupBatches * BatchSize);
        AppendStats(sb, "popEventMs", pop, PopEvents);
        sb.Append('}');
        return sb.ToString();
    }

    private static void AppendStats(StringBuilder sb, string name, Stats stats, int count)
    {
        sb.Append(",\"").Append(name).Append("\":{\"median\":").Append(Num(stats.Median))
            .Append(",\"mean\":").Append(Num(stats.Mean))
            .Append(",\"min\":").Append(Num(stats.Min))
            .Append(",\"max\":").Append(Num(stats.Max))
            .Append(",\"n\":").Append(count).Append('}');
    }

    private static string Num(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
