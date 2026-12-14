using System.Diagnostics;
using System.Globalization;
using System.Text;
using FlatRedBall2;
using Mahjong.Screens;

namespace Mahjong.Diagnostics;

/// <summary>
/// Opt-in load timing (<c>--mjstartup=&lt;file&gt;</c>, desktop only). Times process start to the title's first
/// frame, then presses Play and times the game screen's load and first frames, and writes the engine's startup
/// phase tree plus those marks to the file. The game exits when done.
/// </summary>
public sealed class StartupProbe
{
    private const string Token = "--mjstartup=";
    private const int FramesPerScreen = 10;

    private readonly string _path;
    private readonly StringBuilder _marks = new();
    private readonly Stopwatch _frame = new();
    private readonly DateTime _processStart = Process.GetCurrentProcess().StartTime;
    private Screen? _screen;
    private int _framesOnScreen;
    private int _screensDone;

    private StartupProbe(string path) => _path = path;

    public static StartupProbe? FromArgs(string[] args) =>
        args.FirstOrDefault(a => a.StartsWith(Token, StringComparison.OrdinalIgnoreCase)) is { } arg
            ? new StartupProbe(arg[Token.Length..])
            : null;

    public bool IsDone { get; private set; }

    /// <summary>Records <paramref name="label"/> at the time since the process started.</summary>
    public void Mark(string label) =>
        _marks.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{(DateTime.Now - _processStart).TotalMilliseconds,9:F1} ms  {label}"));

    public void BeginFrame() => _frame.Restart();

    public void EndFrame()
    {
        double ms = _frame.Elapsed.TotalMilliseconds;
        var engine = FlatRedBallService.Default;
        var screen = engine.CurrentScreen;
        if (screen == null) return;
        if (screen != _screen)
        {
            _screen = screen;
            _framesOnScreen = 0;
        }
        _framesOnScreen++;
        Mark(string.Create(CultureInfo.InvariantCulture, $"{screen.GetType().Name} frame {_framesOnScreen} done ({ms:F1} ms update+draw)"));
        if (_framesOnScreen < FramesPerScreen) return;
        if (_screensDone++ == 0 && screen is TitleScreen title)
        {
            Mark("Play pressed");
            title.MoveToScreen<GameScreen>();
            return;
        }
        Mark(string.Create(CultureInfo.InvariantCulture,
            $"atlas bakes {Rendering.TileAtlas.BakeCount}, {Rendering.TileAtlas.BakeMilliseconds:F1} ms total"));
        File.WriteAllText(_path, _marks + Environment.NewLine + engine.StartupTiming.GenerateReport());
        IsDone = true;
    }
}
