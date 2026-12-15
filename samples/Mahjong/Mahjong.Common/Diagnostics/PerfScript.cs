using System.Diagnostics;
using System.Globalization;
using System.Text;
using FlatRedBall2;
using Mahjong.Screens;

namespace Mahjong.Diagnostics;

/// <summary>
/// Opt-in timing run (<c>?mjdiag</c> on web, <c>--mjdiag</c> on desktop). The game boots straight into a
/// fixed deal, then measures steady frames, one match, one Restart and the atlas rebuild at max zoom, and writes ONE
/// <c>[mahjong-diag] {json}</c> line. Times are CPU time inside Update + Draw, in milliseconds.
/// <c>mjdiag=&lt;group&gt;</c> hides one group of visuals for the whole run (see <see cref="GameScreen.DiagnosticHideGroup"/>),
/// to attribute frame time to it.
/// </summary>
public sealed class PerfScript
{
    public const string LinePrefix = "[mahjong-diag] ";
    public const int Seed = 12345;
    private const string Token = "mjdiag";
    private const int WarmupFrames = 90;
    private const int SteadyFrames = 120;
    private const int AfterFrames = 30;

    private readonly Action<string> _writeLine;
    private readonly List<double> _steady = new();
    private readonly List<double> _afterMatch = new();
    private readonly List<double> _afterRestart = new();
    private readonly Stopwatch _frameWatch = new();
    private int _phase;
    private int _frame;
    private double _matchTapMs;
    private int _bakesBeforeZoom;
    private double _bakeMsBeforeZoom;
    private readonly string? _hideGroup;

    public PerfScript(Action<string> writeLine, string? argOrQuery = null)
    {
        _writeLine = writeLine;
        _hideGroup = GetHideGroup(argOrQuery);
    }

    /// <summary>The value of <c>mjdiag=value</c>, or null when the token has none.</summary>
    public static string? GetHideGroup(string? argOrQuery)
    {
        if (string.IsNullOrEmpty(argOrQuery)) return null;
        foreach (var token in argOrQuery.Split('?', '&'))
        {
            var parts = token.TrimStart('-').Split('=', 2);
            if (parts[0].Equals(Token, StringComparison.OrdinalIgnoreCase) && parts.Length == 2 && parts[1].Length > 0)
                return parts[1];
        }
        return null;
    }

    /// <summary>True when a desktop arg (<c>--mjdiag</c>) or a URL query contains the opt-in.</summary>
    public static bool IsRequested(string? argOrQuery)
    {
        if (string.IsNullOrEmpty(argOrQuery)) return false;
        foreach (var token in argOrQuery.Split('?', '&'))
        {
            var name = token.TrimStart('-').Split('=')[0];
            if (name.Equals(Token, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public bool IsDone => _phase > 4;

    /// <summary>Sets up a <see cref="GameScreen"/> for the run: the fixed deal and any hidden group.</summary>
    public void Configure(GameScreen screen)
    {
        screen.Seed = Seed;
        screen.DiagnosticHideGroup = _hideGroup;
    }

    /// <summary>Call before Update. A tick that runs several Updates before one Draw counts them all.</summary>
    public void BeginFrame()
    {
        if (_frameWatch.IsRunning) _frameWatch.Start();
        else _frameWatch.Restart();
    }

    /// <summary>Call after Draw. Advances the script one frame.</summary>
    public void EndFrame()
    {
        double ms = _frameWatch.Elapsed.TotalMilliseconds;
        _frameWatch.Reset();
        if (FlatRedBallService.Default.CurrentScreen is not GameScreen screen) return;
        _frame++;
        switch (_phase)
        {
            case 0:
                if (_frame >= WarmupFrames) Next();
                break;
            case 1:
                _steady.Add(ms);
                if (_frame >= SteadyFrames)
                {
                    var (a, b) = screen.Deal.Solution[0];
                    var tap = Stopwatch.StartNew();
                    screen.TapTile(a);
                    screen.TapTile(b);
                    _matchTapMs = tap.Elapsed.TotalMilliseconds;
                    Next();
                }
                break;
            case 2:
                _afterMatch.Add(ms);
                if (_frame >= AfterFrames)
                {
                    screen.RestartScreen(Configure);
                    Next();
                }
                break;
            case 3:
                // Frame 1 is the one whose Update tore the old screen down and built the new one.
                _afterRestart.Add(ms);
                if (_frame >= AfterFrames)
                {
                    (_bakesBeforeZoom, _bakeMsBeforeZoom) = (Rendering.TileAtlas.BakeCount, Rendering.TileAtlas.BakeMilliseconds);
                    screen.ZoomBy(1000, screen.TileCenter(0));
                    Next();
                }
                break;
            case 4:
                // The atlas rebuilds once the zoom settles.
                if (Rendering.TileAtlas.BakeCount > _bakesBeforeZoom || _frame >= AfterFrames)
                {
                    Report(screen);
                    Next();
                }
                break;
        }
    }

    private void Next()
    {
        _phase++;
        _frame = 0;
    }

    private void Report(GameScreen screen)
    {
        var sorted = _steady.OrderBy(v => v).ToList();
        var sb = new StringBuilder("{");
        if (_hideGroup != null) sb.Append("\"hidden\":\"").Append(_hideGroup).Append("\",");
        Append(sb, "steadyMeanMs", _steady.Average());
        Append(sb, "steadyP50Ms", sorted[sorted.Count / 2]);
        Append(sb, "steadyP95Ms", sorted[(int)(sorted.Count * 0.95)]);
        Append(sb, "steadyMaxMs", sorted[^1]);
        Append(sb, "matchTapMs", _matchTapMs);
        Append(sb, "matchFrameMaxMs", _afterMatch.Max());
        Append(sb, "matchFramesMeanMs", _afterMatch.Average());
        Append(sb, "restartFirstFrameMs", _afterRestart[0]);
        Append(sb, "restartNextMaxMs", _afterRestart.Skip(1).Max());
        Append(sb, "atlasBakes", Rendering.TileAtlas.BakeCount);
        Append(sb, "atlasBakeMs", _bakeMsBeforeZoom);
        Append(sb, "maxZoomBakeMs", Rendering.TileAtlas.BakeMilliseconds - _bakeMsBeforeZoom);
        Append(sb, "maxZoomAtlasWidth", screen.Atlas.Texture.Width);
        Append(sb, "maxZoomAtlasHeight", screen.Atlas.Texture.Height);
        sb.Length--;
        sb.Append('}');
        _writeLine(LinePrefix + sb);
    }

    private static void Append(StringBuilder sb, string name, double value) =>
        sb.Append('"').Append(name).Append("\":").Append(value.ToString("0.00", CultureInfo.InvariantCulture)).Append(',');
}
