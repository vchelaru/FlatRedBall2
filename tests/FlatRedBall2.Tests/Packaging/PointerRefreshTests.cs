using System;
using System.Diagnostics;
using System.IO;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Packaging;

// pointer-refresh.js is an ES module with no DOM dependency beyond the event targets it is given,
// so these tests import it under node with fake window and canvas objects.
public class PointerRefreshTests
{
    private static string ModulePath => Path.Combine(
        TemplatePackageReferenceTests.RepoRootForTests, "src", "FlatRedBall2.Web", "wwwroot", "pointer-refresh.js");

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
        var scriptPath = Path.Combine(Path.GetTempPath(), $"frb-pointer-refresh-{Guid.NewGuid():N}.mjs");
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
}
