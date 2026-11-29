using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using FlatRedBall2.Input;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FlatRedBall2.Automation;

internal class AutomationMode
{
    // Delay before retrying ReadLine() after a null (EOF) result, so a FIFO with no writer
    // currently connected doesn't spin the reader thread in a tight loop.
    private const int EofRetryDelayMs = 25;

    // Signalled by Stop(). Doubles as the EOF wait handle so a stop is observed immediately
    // instead of after the remainder of a Sleep.
    private readonly ManualResetEventSlim _stopSignal = new(false);

    private readonly FlatRedBallService _engine;
    private readonly System.IO.TextWriter _output;
    private readonly Action<string> _log;
    // Single FIFO of every parsed command — including step. The reader thread enqueues; the
    // game thread drains. Keeping all command kinds in one queue is what makes a recorded
    // NDJSON file reproducible: a query sent after a step is guaranteed to observe the
    // post-step frame, regardless of how fast the reader pumps lines from the source.
    private readonly ConcurrentQueue<QueuedCommand> _commandQueue = new();
    private readonly Dictionary<string, Func<object>> _stateProviders = new();
    private readonly Dictionary<string, Action<double>> _valueSetters = new();
    // 1-based count of lines read, assigned on the reader thread. Gives a request without an "id"
    // a tag a client can still match: the command name plus this number.
    private long _lineSequence;
    // Frames remaining for an in-progress step command (count > 1 spreads across frames).
    // Game-thread only — no synchronization needed.
    private int _pendingStepCount;
    private string _pendingStepTag = "";
    private bool _stepConsumedThisFrame;
    private string _stepTagThisFrame = "";

    private readonly record struct QueuedCommand(JsonElement Command, string Tag);
    private readonly record struct PendingScreenshot(string Path, string Tag);
    // The keyboard and cursor handed to Gum Forms so injected keys/text reach the focused control
    // and injected cursor state can hover, push, click and focus controls. Created eagerly with
    // the session (not on first use) so ordering never matters: the install into Gum is
    // re-asserted every frame by EnsureGumInputInstalled.
    private readonly AutomationGumKeyboard _gumKeyboard;
    private readonly AutomationGumCursor _gumCursor;
    // Whatever each install displaced, handed back to Gum by Stop so it never keeps reading a
    // dead session's input. Updated on every re-install, so it tracks the latest Gum-owned pair.
    private Gum.Wireframe.IInputReceiverKeyboard? _displacedGumKeyboard;
    private Gum.Wireframe.ICursor? _displacedGumCursor;

    // Armed by "record_next_screenshot", consumed by the first Draw() that follows. Screenshots
    // can't be captured inline like query/set — the back buffer for the frame the caller cares
    // about isn't rendered until Draw() runs, which happens after ProcessCommand returns. A queue,
    // not a single slot: a second arm before the draw must not replace the first.
    private readonly Queue<PendingScreenshot> _pendingScreenshots = new();

    /// <summary>Set when the game was launched with <c>--frb-auto-hide</c>; ticked every frame by the engine.</summary>
    internal AutomationWindowParker? WindowParker { get; init; }

    internal AutomationMode(FlatRedBallService engine, System.IO.TextWriter? output = null, Action<string>? log = null)
    {
        _engine = engine;
        _gumKeyboard = new AutomationGumKeyboard(engine.Input.Keyboard);
        _gumCursor = new AutomationGumCursor(engine.Input.Cursor);
        _output = output ?? Console.Out;
        // stderr, not Debug.WriteLine: this log exists to explain a session that is producing no
        // responses, and a debugger listener is invisible to whoever is driving the pipe. stdout is
        // the protocol channel and must stay pure NDJSON.
        _log = log ?? (static message => Console.Error.WriteLine(message));
    }

    /// <summary>Set when this instance opened <c>_output</c> itself (the <c>--frb-auto-out</c> file) and so closes it on <see cref="Stop"/>.</summary>
    internal bool OwnsOutput { get; init; }

    internal const string ReplyFileFlag = "--frb-auto-out";

    /// <summary>
    /// Opens the reply file named after <c>--frb-auto-out</c>, or returns null when the flag is absent
    /// (replies then go to stdout). Other readers may open the file while the game writes it.
    /// </summary>
    internal static System.IO.TextWriter? OpenReplyFile(IReadOnlyList<string> args)
    {
        int index = -1;
        for (int i = 0; i < args.Count; i++)
            if (args[i] == ReplyFileFlag) { index = i; break; }
        if (index < 0)
            return null;
        if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"{ReplyFileFlag} needs a file path: {ReplyFileFlag} replies.jsonl");

        var stream = new System.IO.FileStream(args[index + 1], System.IO.FileMode.Create, System.IO.FileAccess.Write,
            System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
        return new System.IO.StreamWriter(stream);
    }

    internal void Start(System.IO.TextReader? input = null)
    {
        var reader = input ?? CreateStandardInputReader();
        ReaderThread = new Thread(() => ReaderLoop(reader)) { IsBackground = true, Name = "AutomationMode.Reader" };
        ReaderThread.Start();
    }

    /// <summary>
    /// The thread running <see cref="ReaderLoop"/>, or null before <see cref="Start"/>.
    /// </summary>
    /// <remarks>
    /// Background by design: <see cref="ReaderLoop"/> has no natural end (see its remarks), so the
    /// only thing keeping it from holding the process open at exit is the CLR tearing background
    /// threads down rather than joining them.
    /// </remarks>
    internal Thread? ReaderThread { get; private set; }

    /// <summary>
    /// Ends <see cref="ReaderLoop"/> and blocks until the reader thread has actually exited (bounded
    /// — see remarks). Idempotent; safe from any thread.
    /// </summary>
    /// <remarks>
    /// Setting the signal alone leaves a window, up to one <see cref="EofRetryDelayMs"/> retry
    /// cycle wide, where the reader thread is still alive after <see cref="Stop"/> returns. That is
    /// fine for the one reader thread a real running game has, torn down with the whole process at
    /// exit — but a test host runs hundreds of these across a single process, each leaving its own
    /// transient window; if the process's own exit teardown lands inside one, it can corrupt the
    /// native heap (issue #1054, seen as an intermittent <c>malloc_consolidate</c> crash in CI,
    /// always after every test had already reported passing). Joining here closes that window for
    /// every caller at once instead of relying on each one to wait it out separately.
    ///
    /// The bounded timeout preserves the one case where the loop legitimately can't respond
    /// promptly: a loop blocked inside <c>ReadLine()</c> on a real stdin handle stays blocked until
    /// that read returns, however long that takes. <see cref="Stop"/> gives up waiting after that
    /// timeout rather than hanging the caller — the thread is still background, so the CLR tears it
    /// down at process exit exactly as before.
    /// </remarks>
    internal void Stop()
    {
        _stopSignal.Set();
        ReaderThread?.Join(TimeSpan.FromMilliseconds(EofRetryDelayMs * 8));
        RestoreDisplacedGumInput();
        if (OwnsOutput)
            lock (_output)
                _output.Dispose();
    }

    /// <summary>
    /// Reads stdin as a raw stream rather than through <see cref="Console.In"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="Console.In"/> wraps the handle in a console reader that reports EOF immediately
    /// on a redirected pipe on Windows, even with a writer attached and data pending. The reader
    /// loop then treats every subsequent read as another EOF and retries forever, so the game gates
    /// on a step that never arrives: no frames, no Draw, no responses, and nothing on stderr to say
    /// why. Opening the standard input stream directly bypasses that layer.
    /// </remarks>
    internal static System.IO.TextReader CreateStandardInputReader() =>
        new System.IO.StreamReader(Console.OpenStandardInput());

    internal void ProcessLine(string line)
    {
        var sequence = ++_lineSequence;
        try
        {
            var doc = JsonDocument.Parse(line);
            var root = doc.RootElement.Clone();
            _commandQueue.Enqueue(new QueuedCommand(root, TagFor(root, sequence)));
        }
        catch (JsonException ex)
        {
            WriteResponse($"#{sequence}", new { ok = false, error = $"JSON parse error: {ex.Message}" });
        }
    }

    // The request's own "id" when it sent one, so a client can name its requests; otherwise
    // "<cmd>#<line number>", which a client can still compute by counting the lines it sent.
    private static string TagFor(JsonElement root, long sequence)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return $"#{sequence}";
        if (root.TryGetProperty("id", out var id))
            return id.ValueKind == JsonValueKind.String ? id.GetString()! : id.GetRawText();
        var name = root.TryGetProperty("cmd", out var cmd) && cmd.ValueKind == JsonValueKind.String
            ? cmd.GetString()
            : "";
        return $"{name}#{sequence}";
    }

    /// <summary>
    /// Drains queued commands at the given frame, processing non-step commands inline and
    /// stopping when a step is encountered. Decrements one step from the in-progress count.
    /// Returns true if a frame should run this tick (a step was available); false if the
    /// queue is empty and no step is pending, or a capture is still waiting for its draw.
    /// </summary>
    /// <remarks>
    /// MonoGame coalesces draws under a fixed timestep, so several Updates can run before one
    /// Draw. Granting a frame while a capture is armed would let a later frame overwrite the back
    /// buffer that capture asked for, so the gate holds until the capture's draw has run.
    /// </remarks>
    internal bool TryAdvanceFrame(long frame)
    {
        if (HasPendingScreenshot)
            return false;

        if (_pendingStepCount == 0)
        {
            while (_commandQueue.TryDequeue(out var queued))
            {
                if (TryReadStep(queued.Command, out var count))
                {
                    _pendingStepCount = count;
                    _pendingStepTag = queued.Tag;
                    break;
                }
                ProcessCommand(queued.Command, queued.Tag, frame);
            }
        }

        if (_pendingStepCount > 0)
        {
            _pendingStepCount--;
            _stepConsumedThisFrame = true;
            _stepTagThisFrame = _pendingStepTag;
            return true;
        }
        return false;
    }

    private static bool TryReadStep(JsonElement cmd, out int count)
    {
        count = 0;
        if (!cmd.TryGetProperty("cmd", out var cmdProp) || cmdProp.GetString() != "step")
            return false;
        count = cmd.TryGetProperty("count", out var countProp) ? countProp.GetInt32() : 1;
        if (count < 1) count = 1;
        return true;
    }

    internal void FlushStepResponse(long frame)
    {
        if (_stepConsumedThisFrame)
        {
            _stepConsumedThisFrame = false;
            WriteResponse(_stepTagThisFrame, new { ok = true, frame });
        }
    }

    /// <summary>
    /// The keyboard this session feeds to Gum Forms. Exposed for tests; production code reaches
    /// it through <see cref="EnsureGumInputInstalled"/>.
    /// </summary>
    internal AutomationGumKeyboard GumKeyboard => _gumKeyboard;

    /// <summary>
    /// The cursor this session feeds to Gum Forms. Exposed for tests; production code reaches
    /// it through <see cref="EnsureGumInputInstalled"/>.
    /// </summary>
    internal AutomationGumCursor GumCursor => _gumCursor;

    /// <summary>
    /// Installs this session's keyboard and cursor into Gum Forms if they are not already the
    /// active ones. Called every frame after FRB2 input is polled and before Gum's update.
    /// </summary>
    /// <remarks>
    /// Re-asserted per frame rather than once at startup because Gum owns the fields: both
    /// <c>FormsUtilities.InitializeDefaults</c> and <c>Uninitialize</c> overwrite them, and whether
    /// either runs before or after automation starts depends on the order the game calls
    /// <c>Initialize</c> and <c>EnableAutomationMode</c>. A reference comparison per frame costs
    /// nothing and removes that ordering dependency entirely.
    /// </remarks>
    internal void EnsureGumInputInstalled()
    {
        if (!ReferenceEquals(Gum.Forms.FormsUtilities.Keyboard, _gumKeyboard))
        {
            _displacedGumKeyboard = Gum.Forms.FormsUtilities.Keyboard;
            Gum.Forms.FormsUtilities.SetKeyboard(_gumKeyboard);
        }
        if (!ReferenceEquals(Gum.Forms.FormsUtilities.Cursor, _gumCursor))
        {
            _displacedGumCursor = Gum.Forms.FormsUtilities.Cursor;
            Gum.Forms.FormsUtilities.SetCursor(_gumCursor);
        }
    }

    // Only while still installed: if something replaced ours since, that newer owner stays. Gum
    // has no way back to "no keyboard", so a session that displaced nothing leaves its own.
    private void RestoreDisplacedGumInput()
    {
        if (_displacedGumKeyboard != null && ReferenceEquals(Gum.Forms.FormsUtilities.Keyboard, _gumKeyboard))
            Gum.Forms.FormsUtilities.SetKeyboard(_displacedGumKeyboard);
        if (_displacedGumCursor != null && ReferenceEquals(Gum.Forms.FormsUtilities.Cursor, _gumCursor))
            Gum.Forms.FormsUtilities.SetCursor(_displacedGumCursor);
    }

    internal void RegisterStateProvider(string name, Func<object> provider)
        => _stateProviders[name] = provider;

    internal void RegisterValueSetter(string entityName, string propName, Action<double> setter)
        => _valueSetters[$"{entityName}.{propName}"] = setter;

    // A null from ReadLine() means "no data right now," not "stream closed for good" — a
    // named-pipe stdin reports EOF whenever no writer is currently connected, then resumes
    // delivering data once a new writer reopens it. So nulls are retried without limit; capping
    // them would abandon stdin during any writer gap longer than the cap. Only a read exception
    // or an explicit Stop() is terminal. See issues #773 and #985.
    internal void ReaderLoop(System.IO.TextReader reader)
    {
        bool waitingForData = false;
        while (!_stopSignal.IsSet)
        {
            string? line;
            try
            {
                line = reader.ReadLine();
            }
            catch (Exception ex)
            {
                _log($"[AutomationMode] ReaderLoop exiting after read error: {ex.Message}");
                return;
            }

            if (line == null)
            {
                if (!waitingForData)
                {
                    waitingForData = true;
                    _log("[AutomationMode] ReaderLoop: input stream reported EOF; retrying.");
                }
                _stopSignal.Wait(EofRetryDelayMs);
                continue;
            }

            if (waitingForData)
            {
                waitingForData = false;
                _log("[AutomationMode] ReaderLoop: input resumed after EOF gap.");
            }

            if (!string.IsNullOrWhiteSpace(line))
                ProcessLine(line);
        }
    }

    private void ProcessCommand(JsonElement cmd, string tag, long frame)
    {
        if (!cmd.TryGetProperty("cmd", out var cmdProp))
        {
            WriteResponse(tag, new { ok = false, frame, error = "missing 'cmd' field" });
            return;
        }

        var command = cmdProp.GetString();
        switch (command)
        {
            case "input":                  ProcessInputCommand(cmd, tag, frame);              break;
            case "query":                  ProcessQueryCommand(cmd, tag, frame);               break;
            case "set":                    ProcessSetCommand(cmd, tag, frame);                 break;
            case "record_next_screenshot": ProcessRecordNextScreenshotCommand(cmd, tag, frame); break;
            case "quit":
                // A capture armed but not yet drawn would be lost — the back buffer it wants is
                // only produced by the draw that has not happened. Exit once it has landed.
                if (HasPendingScreenshot)
                    _quitAfterScreenshot = true;
                else
                    Quit();
                break;
            default:
                WriteResponse(tag, new { ok = false, frame, error = $"unknown command: {command}" });
                break;
        }
    }

    private void ProcessInputCommand(JsonElement cmd, string tag, long frame)
    {
        if (!cmd.TryGetProperty("type", out var typeProp))
        {
            WriteResponse(tag, new { ok = false, frame, error = "input command missing 'type'" });
            return;
        }

        var type = typeProp.GetString();
        switch (type)
        {
            case "key":
            {
                var keyStr  = cmd.TryGetProperty("key",  out var k) ? k.GetString() : null;
                var down    = cmd.TryGetProperty("down", out var d) && d.GetBoolean();
                if (keyStr != null && Enum.TryParse<Keys>(keyStr, out var key))
                    _engine.Input.InjectKey(key, down);
                else
                    WriteResponse(tag, new { ok = false, frame, error = $"unknown key: {keyStr}" });
                break;
            }
            case "gamepad":
            {
                var player    = cmd.TryGetProperty("player", out var p) ? p.GetInt32() : 0;
                var buttonStr = cmd.TryGetProperty("button", out var b) ? b.GetString() : null;
                var down      = cmd.TryGetProperty("down",   out var d) && d.GetBoolean();
                if (buttonStr != null && Enum.TryParse<Buttons>(buttonStr, out var button))
                    _engine.Input.InjectGamepadButton(player, button, down);
                else
                    WriteResponse(tag, new { ok = false, frame, error = $"unknown button: {buttonStr}" });
                break;
            }
            case "axis":
            {
                var player  = cmd.TryGetProperty("player", out var p) ? p.GetInt32() : 0;
                var axisStr = cmd.TryGetProperty("axis",   out var a) ? a.GetString() : null;
                var value   = cmd.TryGetProperty("value",  out var v) ? (float)v.GetDouble() : 0f;
                if (axisStr != null && Enum.TryParse<GamepadAxis>(axisStr, out var axis))
                    _engine.Input.InjectGamepadAxis(player, axis, value);
                else
                    WriteResponse(tag, new { ok = false, frame, error = $"unknown axis: {axisStr}" });
                break;
            }
            case "cursor":
            {
                var x         = cmd.TryGetProperty("x", out var xp) ? (float)xp.GetDouble() : 0f;
                var y         = cmd.TryGetProperty("y", out var yp) ? (float)yp.GetDouble() : 0f;
                var primary   = cmd.TryGetProperty("primary",   out var pp) && pp.GetBoolean();
                var secondary = cmd.TryGetProperty("secondary", out var sp) && sp.GetBoolean();
                var space     = cmd.TryGetProperty("space",     out var sps) ? sps.GetString() : "screen";

                int sx, sy;
                if (space == "screen" || space == null)
                {
                    sx = (int)System.MathF.Round(x);
                    sy = (int)System.MathF.Round(y);
                }
                else if (space == "world")
                {
                    var camera = _engine.Input.InternalCursor.PrimaryCamera;
                    if (camera == null)
                    {
                        WriteResponse(tag, new { ok = false, frame, error = "cursor world-space injection requires a registered camera" });
                        break;
                    }
                    var screen = _engine.Input.InternalCursor.WorldToScreen(new System.Numerics.Vector2(x, y), camera);
                    sx = (int)System.MathF.Round(screen.X);
                    sy = (int)System.MathF.Round(screen.Y);
                }
                else
                {
                    WriteResponse(tag, new { ok = false, frame, error = $"unknown cursor space: {space}" });
                    break;
                }
                _engine.Input.InjectCursor(sx, sy, primary, secondary);
                break;
            }
            case "text":
            {
                if (!cmd.TryGetProperty("text", out var textProp) || textProp.ValueKind != JsonValueKind.String)
                {
                    WriteResponse(tag, new { ok = false, frame, error = "text input command requires a string 'text'" });
                    break;
                }

                var text = textProp.GetString()!;
                // Gum's keyboard silently drops control characters from the window buffer. Reject
                // them instead: a client sending "\n" for Enter would otherwise see a text box
                // that simply never changes, with nothing on the wire to explain why. Enter, Tab
                // and Backspace go through input type:key.
                for (var i = 0; i < text.Length; i++)
                {
                    if (!char.IsControl(text[i]))
                        continue;
                    var codePoint = $"U+{(int)text[i]:X4}";
                    WriteResponse(tag, new { ok = false, frame, error = $"text contains control character {codePoint} at index {i}; use input type:key for Enter/Tab/Backspace" });
                    return;
                }

                _gumKeyboard.QueueText(text);
                break;
            }
            default:
                WriteResponse(tag, new { ok = false, frame, error = $"unknown input type: {type}" });
                break;
        }
    }

    private void ProcessQueryCommand(JsonElement cmd, string tag, long frame)
    {
        var target = cmd.TryGetProperty("target", out var t) ? t.GetString() : null;

        switch (target)
        {
            case "screen":
            {
                string screenName;
                try { screenName = _engine.CurrentScreen.GetType().Name; }
                catch { screenName = "unknown"; }
                WriteResponse(tag, new { ok = true, frame, result = new { screen = screenName } });
                break;
            }
            case "entities":
            {
                var allResults = new Dictionary<string, object>();
                // Reflection-based: every factory's instances are enumerated automatically.
                foreach (var f in _engine.EnumerateFactories())
                    allResults[f.EntityType.Name] = SnapshotInstances(f.EntityInstances);
                // Registered providers layered on top — they win on name collisions and add
                // derived state (Score, Lives, etc.) that isn't a plain entity property.
                foreach (var kvp in _stateProviders)
                    allResults[kvp.Key] = kvp.Value();
                WriteResponse(tag, new { ok = true, frame, result = allResults });
                break;
            }
            default:
            {
                if (target != null && _stateProviders.TryGetValue(target, out var provider))
                {
                    WriteResponse(tag, new { ok = true, frame, result = provider() });
                }
                else if (target != null && TryFindFactoryByTypeName(target, out var factory))
                {
                    WriteResponse(tag, new { ok = true, frame, result = SnapshotInstances(factory!.EntityInstances) });
                }
                else
                {
                    WriteResponse(tag, new { ok = false, frame, error = $"unknown query target: {target}" });
                }
                break;
            }
        }
    }

    private bool TryFindFactoryByTypeName(string name, out IFactory? factory)
    {
        foreach (var f in _engine.EnumerateFactories())
        {
            if (f.EntityType.Name == name) { factory = f; return true; }
        }
        factory = null;
        return false;
    }

    private void ProcessSetCommand(JsonElement cmd, string tag, long frame)
    {
        var entity = cmd.TryGetProperty("entity", out var e) ? e.GetString() : null;
        var prop   = cmd.TryGetProperty("prop",   out var p) ? p.GetString() : null;
        cmd.TryGetProperty("value", out var v);

        // "value" is either a JSON number (the common case — also covers bool/enum targets via
        // Convert.ChangeType) or a JSON string (for string-typed properties, or any property
        // whose type has a string-parsing IConvertible path, e.g. "true" -> bool).
        object value = v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "")
                     : v.ValueKind == JsonValueKind.Number ? v.GetDouble()
                     : 0.0;

        var key = $"{entity}.{prop}";
        if (value is double d && _valueSetters.TryGetValue(key, out var setter))
        {
            setter(d);
            WriteResponse(tag, new { ok = true, frame });
            return;
        }

        // Reflection fallback: locate factory by entity type name, set property on first instance.
        string? error = $"no setter registered for {key}";
        if (entity != null && prop != null && TryReflectSet(entity, prop, value, out error))
        {
            WriteResponse(tag, new { ok = true, frame });
        }
        else
        {
            WriteResponse(tag, new { ok = false, frame, error });
        }
    }

    private bool TryReflectSet(string entityName, string propName, object value, out string? error)
    {
        if (!TryFindFactoryByTypeName(entityName, out var factory))
        {
            error = $"no factory or setter for {entityName}";
            return false;
        }
        if (factory!.EntityInstances.Count == 0)
        {
            error = $"no live instances of {entityName}";
            return false;
        }
        var inst = factory.EntityInstances[0];
#pragma warning disable IL2075 // Intentional reflection; only reachable via EnableAutomationMode, which is compiled out of Release consumer builds and never runs in AOT deployments.
        var p = inst.GetType().GetProperty(propName,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
#pragma warning restore IL2075
        if (p == null || !p.CanWrite)
        {
            error = $"{entityName}.{propName} is not a writable public property";
            return false;
        }
        var target = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
        try
        {
            object? converted;
            if (target.IsEnum)
            {
                if (value is double dv)
                    converted = Enum.ToObject(target, (long)dv);
                else
                    throw new InvalidCastException($"enum property requires a numeric ordinal, got string \"{value}\"");
            }
            else
            {
                converted = Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
            }
            p.SetValue(inst, converted);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"failed to set {entityName}.{propName}: {ex.Message}";
            return false;
        }
    }

    // --- Screenshot capture ---

    private void ProcessRecordNextScreenshotCommand(JsonElement cmd, string tag, long frame)
    {
        var path = cmd.TryGetProperty("path", out var p) ? p.GetString() : null;
        if (string.IsNullOrEmpty(path))
        {
            WriteResponse(tag, new { ok = false, frame, error = "record_next_screenshot requires a non-empty 'path'" });
            return;
        }
        _pendingScreenshots.Enqueue(new PendingScreenshot(path, tag));
    }

    /// <summary>
    /// Whether a capture is armed and still waiting for a draw.
    /// </summary>
    /// <remarks>
    /// The engine suppresses drawing on every tick it does not grant a frame for, which would
    /// starve an armed screenshot forever: the back buffer it wants is only produced by a draw.
    /// </remarks>
    internal bool HasPendingScreenshot => _pendingScreenshots.Count > 0;

    private bool _quitAfterScreenshot;

    private void Quit()
    {
        try { _engine.Game.Exit(); }
        catch (InvalidOperationException) { }
    }

    /// <summary>
    /// Pops the oldest armed screenshot request, if any. Pure state-machine logic — no
    /// <see cref="GraphicsDevice"/> dependency — kept separate from <see cref="FulfillPendingScreenshot"/>
    /// so it can be unit tested without a real graphics device.
    /// </summary>
    internal bool TryConsumePendingScreenshot(out string? path)
    {
        var consumed = _pendingScreenshots.TryDequeue(out var capture);
        path = consumed ? capture.Path : null;
        return consumed;
    }

    /// <summary>
    /// Writes the just-rendered back buffer as a PNG for every armed capture, oldest first, and
    /// answers each. Must be called from the end of <see cref="FlatRedBallService.Draw"/> — the
    /// back buffer only reflects the current frame once Draw has finished writing to it.
    /// </summary>
    internal void FulfillPendingScreenshot(GraphicsDevice gd, long frame)
    {
        if (!HasPendingScreenshot) return;

        Texture2D? texture = null;
        try
        {
            while (_pendingScreenshots.TryDequeue(out var capture))
            {
                var tag = capture.Tag;
                var path = capture.Path;
                try
                {
                    var pp = gd.PresentationParameters;
                    int width = pp.BackBufferWidth;
                    int height = pp.BackBufferHeight;
                    if (texture == null)
                    {
                        var backBuffer = new Microsoft.Xna.Framework.Color[width * height];
                        gd.GetBackBufferData(backBuffer);
                        texture = new Texture2D(gd, width, height);
                        texture.SetData(backBuffer);
                    }
                    using var stream = System.IO.File.Create(path);
                    texture.SaveAsPng(stream, width, height);

                    WriteResponse(tag, new { ok = true, frame, result = new { path } });
                }
                catch (Exception ex)
                {
                    WriteResponse(tag, new { ok = false, frame, error = $"screenshot failed: {ex.Message}" });
                }
            }
        }
        finally
        {
            texture?.Dispose();
        }

        if (_quitAfterScreenshot)
            Quit();
    }

    // --- Reflection-based property snapshotting ---

    private static readonly HashSet<Type> AllowedPrimitives = new()
    {
        typeof(bool),
        typeof(byte), typeof(sbyte),
        typeof(short), typeof(ushort),
        typeof(int), typeof(uint),
        typeof(long), typeof(ulong),
        typeof(float), typeof(double), typeof(decimal),
        typeof(string),
        typeof(Microsoft.Xna.Framework.Vector2),
        typeof(Microsoft.Xna.Framework.Vector3),
    };

    private static List<Dictionary<string, object?>> SnapshotInstances(IReadOnlyList<Entity> instances)
    {
        var list = new List<Dictionary<string, object?>>(instances.Count);
        foreach (var e in instances) list.Add(SnapshotEntity(e));
        return list;
    }

    private static Dictionary<string, object?> SnapshotEntity(Entity entity)
    {
        var dict = new Dictionary<string, object?>();
        var t = entity.GetType();
#pragma warning disable IL2075 // Intentional reflection; only reachable via EnableAutomationMode, which is compiled out of Release consumer builds and never runs in AOT deployments.
        foreach (var prop in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
#pragma warning restore IL2075
        {
            if (!prop.CanRead) continue;
            if (prop.GetIndexParameters().Length > 0) continue;
            var pt = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            if (!IsAllowed(pt)) continue;
            try
            {
                var v = prop.GetValue(entity);
                dict[prop.Name] = ConvertForOutput(v);
            }
            catch
            {
                // Ignore properties that throw during read — defensive against accidental
                // null-deref or "accessed before initialized" guards.
            }
        }
        return dict;
    }

    private static bool IsAllowed(Type t)
    {
        if (t.IsEnum) return true;
        if (AllowedPrimitives.Contains(t)) return true;
        if (t == typeof(Microsoft.Xna.Framework.Color)) return true;
        return false;
    }

    private static object? ConvertForOutput(object? v)
    {
        if (v == null) return null;
        var t = v.GetType();
        if (t.IsEnum) return v.ToString();
        if (t == typeof(Microsoft.Xna.Framework.Color))
        {
            var c = (Microsoft.Xna.Framework.Color)v;
            return new { c.R, c.G, c.B, c.A };
        }
        return v;
    }

    // Every reply carries the tag of the request it answers, so a client piping several commands
    // at once can match replies without relying on their order.
    private void WriteResponse(string tag, object response)
    {
#pragma warning disable IL2026, IL3050 // Intentional dynamic JSON; only reachable via EnableAutomationMode, which is compiled out of Release consumer builds and never runs in AOT deployments.
        var node = JsonSerializer.SerializeToNode(response)!.AsObject();
#pragma warning restore IL2026, IL3050
        node["tag"] = tag;
        var json = node.ToJsonString();
        lock (_output)
        {
            _output.WriteLine(json);
            _output.Flush();
        }
    }
}
