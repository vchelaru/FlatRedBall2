using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using FlatRedBall2.Automation;
using FlatRedBall2.Input;
using FlatRedBall2.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shouldly;
using Xunit;

using FrbKeyboard = FlatRedBall2.Input.Keyboard;

namespace FlatRedBall2.Tests.Automation;

// --- Keyboard injection ---

public class KeyboardInjectionTests
{
    [Fact]
    public void InjectKey_SpaceDown_IsKeyDownReturnsTrue()
    {
        var keyboard = new FrbKeyboard();

        keyboard.InjectKey(Keys.Space, down: true);
        keyboard.Update();

        keyboard.IsKeyDown(Keys.Space).ShouldBeTrue();
    }

    [Fact]
    public void InjectKey_SpaceUpAfterDown_IsKeyDownReturnsFalse()
    {
        var keyboard = new FrbKeyboard();

        keyboard.InjectKey(Keys.Space, down: true);
        keyboard.Update();
        keyboard.InjectKey(Keys.Space, down: false);
        keyboard.Update();

        keyboard.IsKeyDown(Keys.Space).ShouldBeFalse();
    }

    [Fact]
    public void InjectKey_SpaceDown_WasKeyPressedTrueFirstFrameOnly()
    {
        var keyboard = new FrbKeyboard();

        keyboard.InjectKey(Keys.Space, down: true);
        keyboard.Update();
        bool firstFrame = keyboard.WasKeyPressed(Keys.Space);

        keyboard.Update();
        bool secondFrame = keyboard.WasKeyPressed(Keys.Space);

        firstFrame.ShouldBeTrue();
        secondFrame.ShouldBeFalse();
    }
}

// --- Gamepad injection ---

public class GamepadInjectionTests
{
    [Fact]
    public void InjectAxis_LeftStickX_GetAxisReturnsValue()
    {
        var gamepad = new Gamepad(0);

        gamepad.InjectAxis(GamepadAxis.LeftStickX, 0.75f);
        gamepad.Update();

        gamepad.GetAxis(GamepadAxis.LeftStickX).ShouldBe(0.75f, tolerance: 0.001f);
    }

    [Fact]
    public void InjectButton_ADown_IsButtonDownReturnsTrue()
    {
        var gamepad = new Gamepad(0);

        gamepad.InjectButton(Buttons.A, down: true);
        gamepad.Update();

        gamepad.IsButtonDown(Buttons.A).ShouldBeTrue();
    }
}

// --- Cursor injection ---

public class CursorInjectionTests
{
    private static TimeSpan Sec(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Inject_ScreenPosition_AppearsAfterUpdate()
    {
        var cursor = new Cursor();

        cursor.Inject(120, 80, primary: false, secondary: false);
        cursor.Update(Sec(0));

        cursor.ScreenPosition.X.ShouldBe(120f);
        cursor.ScreenPosition.Y.ShouldBe(80f);
    }

    [Fact]
    public void Inject_PrimaryDown_PrimaryDownReturnsTrue()
    {
        var cursor = new Cursor();

        cursor.Inject(0, 0, primary: true, secondary: false);
        cursor.Update(Sec(0));

        cursor.PrimaryDown.ShouldBeTrue();
        cursor.PrimaryPressed.ShouldBeTrue();
    }

    [Fact]
    public void Inject_PressThenRelease_PrimaryClickFiresOnReleaseFrame()
    {
        var cursor = new Cursor();

        cursor.Inject(0, 0, primary: true, secondary: false);
        cursor.Update(Sec(0));
        cursor.Inject(0, 0, primary: false, secondary: false);
        cursor.Update(Sec(0.01));

        cursor.PrimaryClick.ShouldBeTrue();
        cursor.PrimaryDown.ShouldBeFalse();
    }

    [Fact]
    public void Inject_TwoPressesWithinThreshold_PrimaryDoublePressedFires()
    {
        var cursor = new Cursor();

        cursor.Inject(0, 0, primary: true, secondary: false);  cursor.Update(Sec(0.00));
        cursor.Inject(0, 0, primary: false, secondary: false); cursor.Update(Sec(0.05));
        cursor.Inject(0, 0, primary: true, secondary: false);  cursor.Update(Sec(0.10));

        cursor.PrimaryDoublePressed.ShouldBeTrue();
    }

    [Fact]
    public void Inject_Secondary_SecondaryDownReturnsTrue()
    {
        var cursor = new Cursor();

        cursor.Inject(0, 0, primary: false, secondary: true);
        cursor.Update(Sec(0));

        cursor.SecondaryDown.ShouldBeTrue();
    }
}

// --- AutomationMode cursor command (NDJSON) ---

public class AutomationModeCursorCommandTests
{
    private const int HostWidth = 1280;
    private const int HostHeight = 720;
    private const int OrthoHeight = 720;
    private static readonly Viewport Host = new Viewport(0, 0, HostWidth, HostHeight);

    private static Camera MakeCamera(float worldX, float worldY)
    {
        var cam = new Camera { X = worldX, Y = worldY, NormalizedViewport = new NormalizedRectangle(0f, 0f, 1f, 1f) };
        cam.ApplyToHostRect(Host, OrthoHeight);
        return cam;
    }

    [Fact]
    public void CursorCommand_ScreenSpace_UpdatesScreenPositionAndPrimary()
    {
        var engine = new FlatRedBallService();
        var mode = new AutomationMode(engine, new StringWriter());

        mode.ProcessLine("{\"cmd\":\"input\",\"type\":\"cursor\",\"x\":120,\"y\":80,\"primary\":true}");
        mode.TryAdvanceFrame(0);
        engine.Input.Update(TimeSpan.Zero);

        engine.Input.Cursor.ScreenPosition.X.ShouldBe(120f);
        engine.Input.Cursor.ScreenPosition.Y.ShouldBe(80f);
        engine.Input.Cursor.PrimaryDown.ShouldBeTrue();
    }

    [Fact]
    public void CursorCommand_WorldSpace_BackProjectsThroughActiveCamera()
    {
        var engine = new FlatRedBallService();
        var camera = MakeCamera(worldX: 0f, worldY: 0f);
        engine.Input.SetCameras(new List<Camera> { camera });
        var mode = new AutomationMode(engine, new StringWriter());

        // World (0,0) sits at viewport center → screen (640, 360).
        mode.ProcessLine("{\"cmd\":\"input\",\"type\":\"cursor\",\"x\":0,\"y\":0,\"space\":\"world\"}");
        mode.TryAdvanceFrame(0);
        engine.Input.Update(TimeSpan.Zero);

        engine.Input.Cursor.WorldPosition.X.ShouldBe(0f, tolerance: 1f);
        engine.Input.Cursor.WorldPosition.Y.ShouldBe(0f, tolerance: 1f);
        engine.Input.Cursor.ScreenPosition.X.ShouldBe(HostWidth / 2f, tolerance: 1f);
        engine.Input.Cursor.ScreenPosition.Y.ShouldBe(HostHeight / 2f, tolerance: 1f);
    }

    [Fact]
    public void CursorCommand_WorldSpace_OffCenter_RoundtripsThroughCameraTransform()
    {
        var engine = new FlatRedBallService();
        var camera = MakeCamera(worldX: 100f, worldY: 50f);
        engine.Input.SetCameras(new List<Camera> { camera });
        var mode = new AutomationMode(engine, new StringWriter());

        mode.ProcessLine("{\"cmd\":\"input\",\"type\":\"cursor\",\"x\":250,\"y\":-30,\"space\":\"world\"}");
        mode.TryAdvanceFrame(0);
        engine.Input.Update(TimeSpan.Zero);

        engine.Input.Cursor.WorldPosition.X.ShouldBe(250f, tolerance: 1f);
        engine.Input.Cursor.WorldPosition.Y.ShouldBe(-30f, tolerance: 1f);
    }

    [Fact]
    public void CursorCommand_UnknownSpace_WritesError()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"input\",\"type\":\"cursor\",\"x\":0,\"y\":0,\"space\":\"zoid\"}");
        mode.TryAdvanceFrame(0);

        output.ToString().ShouldContain("\"ok\":false");
    }
}

// --- AutomationMode step gating ---

public class AutomationModeStepTests
{
    private static AutomationMode MakeMode() => new AutomationMode(new FlatRedBallService(), new StringWriter());

    [Fact]
    public void TryAdvanceFrame_BeforeAnyStep_ReturnsFalse()
    {
        var mode = MakeMode();

        mode.TryAdvanceFrame(0).ShouldBeFalse();
    }

    [Fact]
    public void ProcessLine_StepCommand_TryAdvanceFrameReturnsTrue()
    {
        var mode = MakeMode();

        mode.ProcessLine("{\"cmd\":\"step\"}");

        mode.TryAdvanceFrame(0).ShouldBeTrue();
    }

    [Fact]
    public void ProcessLine_StepCommandCount3_TryAdvanceFrameReturnsTrueThenFalse()
    {
        var mode = MakeMode();

        mode.ProcessLine("{\"cmd\":\"step\",\"count\":3}");

        mode.TryAdvanceFrame(0).ShouldBeTrue();
        mode.TryAdvanceFrame(1).ShouldBeTrue();
        mode.TryAdvanceFrame(2).ShouldBeTrue();
        mode.TryAdvanceFrame(3).ShouldBeFalse();
    }
}

// --- AutomationMode query ---

public class AutomationModeQueryTests
{
    [Fact]
    public void ProcessQueuedCommands_QueryScreen_WritesJsonResponse()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"screen\"}");
        mode.TryAdvanceFrame(1);

        var json = output.ToString().Trim();
        json.ShouldContain("\"ok\":true");
        json.ShouldContain("\"screen\"");
    }

    [Fact]
    public void RegisterStateProvider_ThenQueryByName_ReturnsProviderData()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.RegisterStateProvider("score", () => new { value = 42 });
        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"score\"}");
        mode.TryAdvanceFrame(1);

        var json = output.ToString().Trim();
        json.ShouldContain("\"ok\":true");
        json.ShouldContain("42");
    }
}

// --- AutomationMode command ordering ---

public class AutomationModeOrderingTests
{
    [Fact]
    public void QueryStepQuery_QueriesProcessInOrderAcrossFrame()
    {
        // A recorded NDJSON file should be reproducible: commands must be processed in the
        // order they were sent. A query that follows a step must observe the post-step frame.
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"screen\"}");
        mode.ProcessLine("{\"cmd\":\"step\"}");
        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"screen\"}");

        long frame = 0;
        // Drive frames until no step is pending.
        while (mode.TryAdvanceFrame(frame)) frame++;

        var lines = output.ToString().Trim().Split('\n');
        lines.Length.ShouldBe(2);
        lines[0].ShouldContain("\"frame\":0");
        lines[1].ShouldContain("\"frame\":1");
    }

    [Fact]
    public void StepCount_QueryAfterAllFramesObservesFinalFrame()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"step\",\"count\":5}");
        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"screen\"}");

        long frame = 0;
        while (mode.TryAdvanceFrame(frame)) frame++;

        var lines = output.ToString().Trim().Split('\n');
        lines.Length.ShouldBe(1);
        lines[0].ShouldContain("\"frame\":5");
    }
}

// --- AutomationMode set ---

public class AutomationModeSetTests
{
    [Fact]
    public void RegisterValueSetter_ThenSetCommand_CallsSetterWithValue()
    {
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter());
        double captured = 0;
        mode.RegisterValueSetter("Player", "X", v => captured = v);

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"Player\",\"prop\":\"X\",\"value\":100.5}");
        mode.TryAdvanceFrame(1);

        captured.ShouldBe(100.5, tolerance: 0.001);
    }
}

// --- Reflection-based entity query/set (no per-property registration required) ---

public class AutomationModeReflectionTests
{
    private class AutoTestEntity : Entity
    {
        public int Health { get; set; } = 5;
        public bool IsActive { get; set; } = false;
        public string Label { get; set; } = "";
    }
    private class AutoTestScreen : Screen { }

    private static (FlatRedBallService engine, AutomationMode mode, StringWriter output) MakeWithFactory(out Factory<AutoTestEntity> factory)
    {
        var engine = new FlatRedBallService();
        var screen = new AutoTestScreen { Engine = engine };
        factory = new Factory<AutoTestEntity>(screen);
        var output = new StringWriter();
        var mode = new AutomationMode(engine, output);
        return (engine, mode, output);
    }

    [Fact]
    public void QueryByEntityTypeName_NoProviderRegistered_ReturnsInstanceSnapshots()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();
        e.X = 10f; e.Y = 20f; e.Health = 7;

        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"AutoTestEntity\"}");
        mode.TryAdvanceFrame(1);

        var json = output.ToString().Trim();
        json.ShouldContain("\"ok\":true");
        json.ShouldContain("\"X\":10");
        json.ShouldContain("\"Y\":20");
        json.ShouldContain("\"Health\":7");
    }

    [Fact]
    public void SetByEntityTypeName_NoSetterRegistered_AssignsViaReflection()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"X\",\"value\":42.5}");
        mode.TryAdvanceFrame(1);

        e.X.ShouldBe(42.5f, tolerance: 0.001f);
        output.ToString().Trim().ShouldContain("\"ok\":true");
    }

    [Fact]
    public void SetByEntityTypeName_IntProperty_ConvertsFromDouble()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"Health\",\"value\":3}");
        mode.TryAdvanceFrame(1);

        e.Health.ShouldBe(3);
    }

    [Fact]
    public void SetByEntityTypeName_BoolProperty_NonzeroValueConvertsToTrue()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"IsActive\",\"value\":1.0}");
        mode.TryAdvanceFrame(1);

        e.IsActive.ShouldBeTrue();
        output.ToString().Trim().ShouldContain("\"ok\":true");
    }

    [Fact]
    public void SetByEntityTypeName_BoolProperty_ZeroValueConvertsToFalse()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();
        e.IsActive = true;

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"IsActive\",\"value\":0.0}");
        mode.TryAdvanceFrame(1);

        e.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void SetByEntityTypeName_StringProperty_JsonStringAssignsDirectly()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"Label\",\"value\":\"boss\"}");
        mode.TryAdvanceFrame(1);

        e.Label.ShouldBe("boss");
        output.ToString().Trim().ShouldContain("\"ok\":true");
    }

    [Fact]
    public void SetByEntityTypeName_IntProperty_JsonStringValueConvertsNumerically()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"Health\",\"value\":\"7\"}");
        mode.TryAdvanceFrame(1);

        e.Health.ShouldBe(7);
    }

    [Fact]
    public void SetByEntityTypeName_BoolProperty_JsonStringTrueConvertsToTrue()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        var e = factory.Create();

        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"AutoTestEntity\",\"prop\":\"IsActive\",\"value\":\"true\"}");
        mode.TryAdvanceFrame(1);

        e.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void QueryEntities_ListsAllFactoriesAndInstances()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        factory.Create();
        factory.Create();

        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"entities\"}");
        mode.TryAdvanceFrame(1);

        var json = output.ToString().Trim();
        json.ShouldContain("\"AutoTestEntity\"");
        // Two instances should appear in the array
        json.ShouldContain("\"Health\":5");
    }

    [Fact]
    public void RegisteredProvider_OverridesReflection_WhenNameCollides()
    {
        var (_, mode, output) = MakeWithFactory(out var factory);
        factory.Create();
        mode.RegisterStateProvider("AutoTestEntity", () => new { custom = "view" });

        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"AutoTestEntity\"}");
        mode.TryAdvanceFrame(1);

        output.ToString().Trim().ShouldContain("\"custom\":\"view\"");
    }
}

// --- AutomationMode reader loop ---

public class AutomationModeReaderLoopTests
{
    // Returns null a fixed number of times (simulating a FIFO with no writer currently
    // connected) before returning the given lines, then throws to end the loop.
    private class TransientEofReader : System.IO.TextReader
    {
        private readonly Queue<string?> _results;
        public TransientEofReader(int nullCount, params string[] lines)
        {
            _results = new Queue<string?>();
            for (int i = 0; i < nullCount; i++) _results.Enqueue(null);
            foreach (var line in lines) _results.Enqueue(line);
        }
        public override string? ReadLine()
        {
            if (_results.Count > 0) return _results.Dequeue();
            throw new System.IO.IOException("simulated stream closed for good");
        }
    }

    // Always at EOF, and counts how many times it was asked. Models a FIFO that no writer has
    // attached to yet — the case the retry loop exists for.
    private class AlwaysNullReader : System.IO.TextReader
    {
        private int _readCount;
        public int ReadCount => Volatile.Read(ref _readCount);
        public override string? ReadLine()
        {
            Interlocked.Increment(ref _readCount);
            return null;
        }
    }

    // Pins the reconnectable-FIFO contract from issue #773: a null from ReadLine() means "no writer
    // attached right now," not "closed for good," so the loop must keep polling however many nulls
    // it sees. Issue #985 proposed capping this at 5 consecutive nulls — at the loop's 25ms retry
    // delay that abandons stdin after ~125ms, well inside normal harness startup latency. This test
    // fails if such a cap is ever added.
    [Fact]
    public void ReaderLoop_PersistentNull_KeepsRetryingUntilStopped()
    {
        var reader = new AlwaysNullReader();
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter(), log: _ => { });
        var thread = new Thread(() => mode.ReaderLoop(reader)) { IsBackground = true };

        thread.Start();
        // 10 reads is double any cap the issue proposed, so surviving them rules one out.
        SpinWait.SpinUntil(() => reader.ReadCount >= 10, TimeSpan.FromSeconds(5)).ShouldBeTrue();
        thread.IsAlive.ShouldBeTrue();

        mode.Stop();

        thread.Join(TimeSpan.FromSeconds(5)).ShouldBeTrue();
    }

    [Fact]
    public void ReaderLoop_ReadThrows_LogsAndReturns()
    {
        var reader = new TransientEofReader(nullCount: 0);
        var logs = new List<string>();
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter(), log: logs.Add);

        mode.ReaderLoop(reader);

        logs.ShouldContain(l => l.Contains("ReaderLoop"));
    }

    [Fact]
    public void ReaderLoop_TransientNullThenData_ProcessesLineAfterGap()
    {
        var reader = new TransientEofReader(nullCount: 2, "{\"cmd\":\"step\"}");
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter());

        mode.ReaderLoop(reader);

        mode.TryAdvanceFrame(0).ShouldBeTrue();
    }

    [Fact]
    public void Shutdown_WithAutomationModeActive_StopsReaderThread()
    {
        var reader = new AlwaysNullReader();
        var engine = new FlatRedBallService();
        engine.StartAutomationMode(seed: 0, input: reader, output: new StringWriter());
        SpinWait.SpinUntil(() => reader.ReadCount >= 2, TimeSpan.FromSeconds(5)).ShouldBeTrue();

        engine.Shutdown();

        // 150ms is 6x the loop's 25ms retry delay, so an in-flight retry has drained well before
        // the first sample and a still-running loop would add several reads between the two.
        Thread.Sleep(150);
        var settled = reader.ReadCount;
        Thread.Sleep(150);
        reader.ReadCount.ShouldBe(settled);
    }

    // The reader loop is intentionally endless (see ReaderLoop_PersistentNull_KeepsRetryingUntilStopped),
    // so IsBackground is the only thing keeping it from holding the process open: the CLR tears
    // background threads down at exit instead of waiting on them. Issue #985 assumed the opposite
    // and attributed a nonzero test-host exit code to this thread.
    [Fact]
    public void Start_ReaderThread_IsBackground()
    {
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter(), log: _ => { });

        mode.Start(new StringReader(string.Empty));

        mode.ReaderThread.ShouldNotBeNull();
        mode.ReaderThread!.IsBackground.ShouldBeTrue();
        mode.Stop();
    }

    // Issue #1054: every call site treats Stop() as "the reader thread is gone now" (tests skip
    // straight to asserting side effects, production's Shutdown() does nothing further), but Stop()
    // only sets a signal — the thread can still be alive, mid retry-sleep, for up to one
    // EofRetryDelayMs cycle after Stop() returns. With enough of these transient windows open at
    // once across a full test run, one can coincide with the test host's own process-exit teardown
    // and corrupt the native heap (observed as an intermittent malloc_consolidate crash in CI,
    // always after every test already reported passing). Stop() must not return until the reader
    // thread has actually exited.
    [Fact]
    public void Stop_ReturnsOnlyAfterReaderThreadHasActuallyExited()
    {
        for (int i = 0; i < 50; i++)
        {
            var reader = new AlwaysNullReader();
            var mode = new AutomationMode(new FlatRedBallService(), new StringWriter(), log: _ => { });
            mode.Start(reader);
            SpinWait.SpinUntil(() => reader.ReadCount >= 2, TimeSpan.FromSeconds(5)).ShouldBeTrue();

            mode.Stop();

            mode.ReaderThread!.IsAlive.ShouldBeFalse();
        }
    }
}

// --- AutomationMode screenshot ---

public class AutomationModeScreenshotTests
{
    [Fact]
    public void ProcessLine_RecordNextScreenshotCommand_ArmsPendingRequestWithoutImmediateResponse()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"record_next_screenshot\",\"path\":\"out.png\"}");
        mode.TryAdvanceFrame(0);

        output.ToString().ShouldBeEmpty();
        mode.TryConsumePendingScreenshot(out var path).ShouldBeTrue();
        path.ShouldBe("out.png");
    }

    [Fact]
    public void ProcessLine_RecordNextScreenshotCommand_MissingPath_WritesErrorAndDoesNotArm()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"record_next_screenshot\"}");
        mode.TryAdvanceFrame(0);

        output.ToString().ShouldContain("\"ok\":false");
        mode.TryConsumePendingScreenshot(out _).ShouldBeFalse();
    }

    [Fact]
    public void TryConsumePendingScreenshot_CalledTwice_OnlyFiresOnce()
    {
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter());
        mode.ProcessLine("{\"cmd\":\"record_next_screenshot\",\"path\":\"out.png\"}");
        mode.TryAdvanceFrame(0);

        mode.TryConsumePendingScreenshot(out _);
        var second = mode.TryConsumePendingScreenshot(out _);

        second.ShouldBeFalse();
    }

    // MonoGame coalesces draws under a fixed timestep, so several stepped Updates can run before one
    // Draw. Each capture must still be written, from the frame it was armed after.
    [Fact]
    public void TryConsumePendingScreenshot_TenCapturesOnConsecutiveFrames_ThreeUpdatesPerDraw_CapturesEachFrameInOrder()
    {
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter());
        for (var i = 0; i < 10; i++)
        {
            mode.ProcessLine($"{{\"cmd\":\"record_next_screenshot\",\"path\":\"shot{i}.png\"}}");
            mode.ProcessLine("{\"cmd\":\"step\"}");
        }

        var captured = new List<string>();
        var capturedFrames = new List<long>();
        long frame = 0;
        for (var draw = 0; draw < 100 && captured.Count < 10; draw++)
        {
            for (var update = 0; update < 3; update++)
            {
                if (mode.TryAdvanceFrame(frame))
                    frame++;
            }
            while (mode.TryConsumePendingScreenshot(out var path))
            {
                captured.Add(path!);
                capturedFrames.Add(frame);
            }
        }

        captured.ShouldBe(new[] { "shot0.png", "shot1.png", "shot2.png", "shot3.png", "shot4.png",
                                  "shot5.png", "shot6.png", "shot7.png", "shot8.png", "shot9.png" });
        capturedFrames.ShouldBe(new long[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });
    }

    // A stepped frame answers even when no draw follows it. MonoGame coalesces draws under a fixed
    // timestep, so three stepped Updates can share one Draw — a caller that counts one response per
    // step then waits forever for the other two.
    [Fact]
    public void FlushStepResponse_ThreeStepsAcrossOneDraw_AnswersThreeTimes()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);
        mode.ProcessLine("{\"cmd\":\"step\",\"count\":3}");

        for (long frame = 1; frame <= 3; frame++)
        {
            mode.TryAdvanceFrame(frame);
            mode.FlushStepResponse(frame);
        }

        output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.ShouldBe(3);
    }

    // The engine reads this to decide whether it may suppress the draw, and quit reads it to decide
    // whether it may exit yet — an armed capture needs a draw that neither would otherwise allow.
    [Fact]
    public void HasPendingScreenshot_ArmedThenConsumed_TracksTheCapture()
    {
        var mode = new AutomationMode(new FlatRedBallService(), new StringWriter());
        mode.HasPendingScreenshot.ShouldBeFalse();

        mode.ProcessLine("{\"cmd\":\"record_next_screenshot\",\"path\":\"out.png\"}");
        mode.TryAdvanceFrame(0);
        mode.HasPendingScreenshot.ShouldBeTrue();

        mode.TryConsumePendingScreenshot(out _);
        mode.HasPendingScreenshot.ShouldBeFalse();
    }

    // Console.In wraps stdin in a console reader that reports EOF immediately on a redirected pipe
    // on Windows, with a writer attached and data pending. The reader loop then retries that same
    // EOF forever: no command is ever queued, no frame is granted, no Draw runs, and nothing is
    // written back — a session that looks hung for no visible reason. Every test here injects its
    // own reader, so this is the one line of the input path tests would otherwise never touch.
    [Fact]
    public void CreateStandardInputReader_DoesNotReadThroughTheConsoleReader()
    {
        var reader = AutomationMode.CreateStandardInputReader();

        reader.ShouldBeOfType<StreamReader>();
        reader.ShouldNotBeSameAs(Console.In);
    }
}

// --- AutomationMode reply tags ---

public class AutomationModeReplyTagTests
{
    private static List<string?> Tags(StringWriter output)
    {
        var tags = new List<string?>();
        foreach (var line in output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
            tags.Add(JsonDocument.Parse(line).RootElement.GetProperty("tag").GetString());
        return tags;
    }

    [Fact]
    public void ProcessLine_PipedCommands_RepliesCarryRequestIdOrCommandNameAndSequence()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"screen\",\"id\":\"q1\"}");
        mode.ProcessLine("{\"cmd\":\"step\",\"count\":2}");
        mode.ProcessLine("{\"cmd\":\"query\",\"target\":\"nope\"}");
        mode.ProcessLine("{\"cmd\":\"set\",\"entity\":\"Missing\",\"prop\":\"X\",\"value\":1,\"id\":7}");
        for (long frame = 1; frame <= 3; frame++)
        {
            mode.TryAdvanceFrame(frame);
            mode.FlushStepResponse(frame);
        }

        Tags(output).ShouldBe(new[] { "q1", "step#2", "step#2", "query#3", "7" });
    }

    [Fact]
    public void ProcessLine_InvalidJson_ReplyIsTaggedWithItsSequence()
    {
        var output = new StringWriter();
        var mode = new AutomationMode(new FlatRedBallService(), output);

        mode.ProcessLine("{\"cmd\":\"step\"}");
        mode.ProcessLine("not json");

        Tags(output).ShouldBe(new[] { "#2" });
    }
}
