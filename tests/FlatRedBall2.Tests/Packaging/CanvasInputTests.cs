using System;
using System.Diagnostics;
using System.IO;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Packaging;

// canvas-input.js is an ES module with no DOM dependency beyond the event targets it is given,
// so these tests import it under node with fake window and canvas objects.
public class CanvasInputTests
{
    private static string ModulePath => Path.Combine(
        TemplatePackageReferenceTests.RepoRootForTests, "src", "FlatRedBall2.Web", "wwwroot", "canvas-input.js");

    // win.fire(type, event) runs the capture listeners the way the browser does before the canvas's
    // own handlers; canvas.sent records what the module dispatched to the canvas.
    private const string Harness = @"
        const listeners = {};
        const win = { addEventListener: (type, fn, capture) => (listeners[type] ??= []).push({ fn, capture }) };
        const sent = [];
        const canvas = { dispatchEvent: (e) => sent.push(e) };
        class FakeMouseEvent { constructor(type, init) { this.type = type; Object.assign(this, init); } }
        const fire = (type, e) => (listeners[type] || []).forEach((l) => l.fn(e));
        const out = (v) => process.stdout.write(JSON.stringify(v));
        const m = await import(process.env.MODULE_URL);
        m.installPointerRefresh(win, canvas, FakeMouseEvent);
    ";

    private static string RunNode(string script)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), $"frb-canvas-input-{Guid.NewGuid():N}.mjs");
        File.WriteAllText(scriptPath, Harness + script);
        try
        {
            var startInfo = new ProcessStartInfo("node", $"\"{scriptPath}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.Environment["MODULE_URL"] = new Uri(ModulePath).AbsoluteUri;
            using var process = Process.Start(startInfo)!;
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();
            process.ExitCode.ShouldBe(0, stderr);
            return stdout;
        }
        finally
        {
            File.Delete(scriptPath);
        }
    }

    [Fact]
    public void ButtonPressAndReleaseOnCanvas_EachSendAMousemoveAtTheirPositionFirst()
    {
        // MonoGame converts a position to back-buffer pixels when the mousemove arrives; a press
        // reuses it. A move from before the back buffer followed the canvas left it wrong, so the
        // first click on an unfocused page landed elsewhere.
        var result = RunNode(@"
            fire('mousedown', { target: canvas, clientX: 640, clientY: 525, screenX: 700, screenY: 600, buttons: 1 });
            fire('mouseup', { target: canvas, clientX: 641, clientY: 526, screenX: 701, screenY: 601, buttons: 0 });
            out({ captured: listeners.mousedown[0].capture && listeners.mouseup[0].capture,
                  sent: sent.map((e) => [e.type, e.clientX, e.clientY, e.buttons, e.bubbles]) });");

        result.ShouldBe("{\"captured\":true,\"sent\":[[\"mousemove\",640,525,1,true],[\"mousemove\",641,526,0,true]]}");
    }

    [Fact]
    public void ButtonPressOutsideTheCanvas_SendsNothing()
    {
        // A click on page UI beside the game (an overlay button) is none of the game's business.
        var result = RunNode(@"
            fire('mousedown', { target: {}, clientX: 5, clientY: 5, buttons: 1 });
            out(sent.length);");

        result.ShouldBe("0");
    }

    // A fake wheel or gesture event that records whether the module cancelled or stopped it.
    private const string PinchHarness = @"
        const take = m.installTrackpadPinch(win);
        const ev = (init) => ({ ...init, prevented: false, stopped: false,
            preventDefault() { this.prevented = true; }, stopPropagation() { this.stopped = true; } });
        const round = (v) => Math.round(v * 1000) / 1000;
    ";

    [Fact]
    public void InstallTrackpadPinch_CtrlWheel_ReportsScaleOnceAndKeepsItFromTheCanvas()
    {
        // Browsers report a trackpad pinch as ctrl+wheel. MonoGame's host rounds wheel input to one
        // notch per 100 pixels, so a whole pinch reached the game as one coarse zoom step.
        var result = RunNode(PinchHarness + @"
            const a = ev({ ctrlKey: true, deltaMode: 0, deltaY: -60 });
            const b = ev({ ctrlKey: true, deltaMode: 0, deltaY: -40 });
            fire('wheel', a); fire('wheel', b);
            out({ capture: listeners.wheel.at(-1).capture.capture, scale: round(take()), next: take(),
                  prevented: a.prevented && b.prevented, stopped: a.stopped && b.stopped });");

        // -100 pixels in total is a scale of e.
        result.ShouldBe("{\"capture\":true,\"scale\":2.718,\"next\":1,\"prevented\":true,\"stopped\":true}");
    }

    [Fact]
    public void InstallTrackpadPinch_PlainWheel_PassesThrough()
    {
        var result = RunNode(PinchHarness + @"
            const e = ev({ ctrlKey: false, deltaMode: 0, deltaY: -60 });
            fire('wheel', e);
            out({ scale: take(), prevented: e.prevented, stopped: e.stopped });");

        result.ShouldBe("{\"scale\":1,\"prevented\":false,\"stopped\":false}");
    }

    [Fact]
    public void InstallTrackpadPinch_SafariGesture_ReportsScaleAndCancelsPageZoom()
    {
        // Safari reports a pinch as gesture events with a scale since the gesture began, and zooms
        // the page unless they are cancelled.
        var result = RunNode(PinchHarness + @"
            const events = [ev({}), ev({ scale: 1.5 }), ev({ scale: 2 }), ev({})];
            fire('gesturestart', events[0]); fire('gesturechange', events[1]);
            const first = round(take());
            fire('gesturechange', events[2]); fire('gestureend', events[3]);
            out({ first, second: round(take()), prevented: events.every((e) => e.prevented) });");

        result.ShouldBe("{\"first\":1.5,\"second\":1.333,\"prevented\":true}");
    }

    [Theory]
    [InlineData(1, "[1280,720]")]
    [InlineData(2, "[2560,1440]")]
    [InlineData(1.5, "[1920,1080]")]
    [InlineData(0, "[1280,720]")]
    public void SizeCanvasBuffer_DisplayedSize_SetsTheBufferToDevicePixels(double dpr, string expected)
    {
        // A 300x150 default buffer is what BrowserHost would otherwise start the back buffer from.
        var result = RunNode($@"
            const c = {{ clientWidth: 1280, clientHeight: 720, width: 300, height: 150 }};
            m.sizeCanvasBuffer(c, {dpr.ToString(System.Globalization.CultureInfo.InvariantCulture)});
            out([c.width, c.height]);");

        result.ShouldBe(expected);
    }

    [Fact]
    public void SizeCanvasBuffer_HiddenCanvas_KeepsAOnePixelBuffer()
    {
        var result = RunNode(@"
            const c = { clientWidth: 0, clientHeight: 0, width: 300, height: 150 };
            m.sizeCanvasBuffer(c, 2);
            out([c.width, c.height]);");

        result.ShouldBe("[1,1]");
    }
}
