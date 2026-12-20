using System;
using System.Diagnostics;
using System.IO;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Packaging;

// boot-screen.js is plain browser JS with its decision logic (first-frame hiding, the failsafe
// timer, _framework byte counting) separated from the DOM, and it exports that
// logic as a node module when loaded outside a page. These tests run it under node, which the CI
// runner has; a machine without node fails here rather than silently skipping the coverage.
public class BootScreenBehaviorTests
{
    private static string BootScreenPath => Path.Combine(
        TemplatePackageReferenceTests.RepoRootForTests, "src", "FlatRedBall2.Web", "wwwroot", "boot-screen.js");

    private static string RunNode(string script)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), $"frb-boot-screen-{Guid.NewGuid():N}.js");
        File.WriteAllText(scriptPath,
            "const b = require(process.env.BOOT_SCREEN_PATH);\n" +
            "const out = (v) => process.stdout.write(JSON.stringify(v));\n" + script);
        try
        {
            var startInfo = new ProcessStartInfo("node", $"\"{scriptPath}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.Environment["BOOT_SCREEN_PATH"] = BootScreenPath;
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
    public void Controller_FirstFrame_HidesTheScreenOnce()
    {
        // frb-web.js forwards MonoGame's onFirstFrame here: the game is on screen.
        var result = RunNode(@"
            let hidden = 0;
            const c = b.createController({ now: () => 0, onHide: () => hidden++ });
            const before = c.hidden;
            c.firstFrame(); c.firstFrame();
            out({ before, after: c.hidden, hidden });");

        result.ShouldBe("{\"before\":false,\"after\":true,\"hidden\":1}");
    }

    [Fact]
    public void Controller_PollBeforeTheCap_StaysVisible()
    {
        // Engine init can take seconds after the download; only the first frame or the cap hides it.
        var result = RunNode(@"
            let now = 0;
            const c = b.createController({ now: () => now, onHide: () => {} });
            now = b.constants.MAX_VISIBLE_MS - 1;
            c.poll();
            out(c.hidden);");

        result.ShouldBe("false");
    }

    [Fact]
    public void Controller_FailedThenFirstFrameAndTimeout_StaysVisible()
    {
        var result = RunNode(@"
            let now = 0;
            const c = b.createController({ now: () => now, onHide: () => {} });
            c.fail();
            c.firstFrame();
            now = b.constants.MAX_VISIBLE_MS * 2;
            c.poll();
            out({ hidden: c.hidden, failed: c.failed });");

        result.ShouldBe("{\"hidden\":false,\"failed\":true}");
    }

    [Fact]
    public void Controller_NoFirstFrame_HidesAtAbsoluteCap()
    {
        var result = RunNode(@"
            let now = 0;
            const c = b.createController({ now: () => now, onHide: () => {} });
            now = b.constants.MAX_VISIBLE_MS + 1;
            c.poll();
            out(c.hidden);");

        result.ShouldBe("true");
    }

    [Fact]
    public void InstallFetchCounter_FrameworkAndContentResponses_CountsOnlyFramework()
    {
        // MonoGame's web host fetches every Content/ file before Main; counting that would
        // overstate the runtime download the screen reports.
        var result = RunNode(@"
            const make = (n) => new Response(new Uint8Array(n));
            const win = {
                location: { href: 'https://game.test/play/index.html' },
                fetch: (url) => Promise.resolve(make(url.includes('_framework') ? 1000 : 5000)),
            };
            let bytes = 0;
            b.installFetchCounter(win, { onBytes: (n) => bytes += n, onFail: () => {} }, () => true);
            (async () => {
                await win.fetch('_framework/dotnet.native.wasm');
                await win.fetch('Content/music.ogg');
                await new Promise((r) => setTimeout(r, 50));
                out(bytes);
            })();");

        result.ShouldBe("1000");
    }

    [Fact]
    public void InstallFetchCounter_FrameworkRequestFails_ReportsFailureAndLeavesRejectionToCaller()
    {
        var result = RunNode(@"
            let failures = 0, callerSawRejection = false;
            const win = {
                location: { href: 'https://game.test/index.html' },
                fetch: () => Promise.reject(new Error('net')),
            };
            b.installFetchCounter(win, { onBytes: () => {}, onFail: () => failures++ }, () => true);
            win.fetch('_framework/dotnet.native.wasm').catch(() => callerSawRejection = true)
                .then(() => out({ failures, callerSawRejection }));");

        result.ShouldBe("{\"failures\":1,\"callerSawRejection\":true}");
    }

    // Chromium reports ERR_FAILED for a request bound to an HTTP/2 session that goes away at a
    // certificate-verifier rebuild and never retries it (#1467). The wrapper retries once, so the
    // caller (the .NET runtime loader) gets the retried result and the screen never sees the first failure.
    private const string RetryHarness = @"
        const run = async (fetchImpl, call) => {
            let calls = 0, failures = 0, bytes = 0;
            const win = { location: { href: 'https://game.test/index.html' },
                fetch: (...a) => { calls++; return fetchImpl(calls, ...a); } };
            b.installFetchCounter(win, { onBytes: (n) => bytes += n, onFail: () => failures++ }, () => true);
            let outcome;
            try { const r = await call(win); outcome = 'status ' + r.status; } catch (e) { outcome = 'rejected ' + e.message; }
            await new Promise((r) => setTimeout(r, 30));
            return { outcome, calls, failures, bytes };
        };";

    [Fact]
    public void InstallFetchCounter_FrameworkGetRejectsOnce_RetriesAndReturnsSecondResultWithoutFailing()
    {
        var result = RunNode(RetryHarness + @"
            run((n) => n === 1 ? Promise.reject(new TypeError('Failed to fetch')) : Promise.resolve(new Response(new Uint8Array(1000))),
                (win) => win.fetch('https://game.test/_framework/System.Xml.wasm')).then(out);");

        result.ShouldBe("{\"outcome\":\"status 200\",\"calls\":2,\"failures\":0,\"bytes\":1000}");
    }

    [Fact]
    public void InstallFetchCounter_FrameworkGetRejectsTwice_RetriesOnlyOnceAndFailsTheBoot()
    {
        var result = RunNode(RetryHarness + @"
            run(() => Promise.reject(new TypeError('Failed to fetch')),
                (win) => win.fetch('https://game.test/_framework/System.Xml.wasm')).then(out);");

        result.ShouldBe("{\"outcome\":\"rejected Failed to fetch\",\"calls\":2,\"failures\":1,\"bytes\":0}");
    }

    // A body that fails its integrity check is still stored in the HTTP cache. The .NET loader asks
    // with cache: 'no-cache', so a plain retry revalidates, gets a 304 and fails on the same bytes.
    [Fact]
    public void InstallFetchCounter_Retry_BypassesTheHttpCacheAndKeepsTheOtherOptions()
    {
        var result = RunNode(RetryHarness + @"
            let retryInit;
            run((n, url, init) => { if (n === 1) return Promise.reject(new TypeError('Failed to fetch')); retryInit = init; return Promise.resolve(new Response(new Uint8Array(10))); },
                (win) => win.fetch('https://game.test/_framework/System.Xml.wasm', { cache: 'no-cache', integrity: 'sha256-abc' }))
                .then(() => out(retryInit));");

        result.ShouldBe("{\"cache\":\"reload\",\"integrity\":\"sha256-abc\"}");
    }

    [Fact]
    public void InstallFetchCounter_RequestsThatMustNotBeRetried_AreSentOnce()
    {
        var result = RunNode(RetryHarness + @"
            (async () => {
                const reject = () => Promise.reject(new TypeError('Failed to fetch'));
                out({
                    outsideFramework: await run(reject, (win) => win.fetch('https://game.test/Content/level.tmx')),
                    post: await run(reject, (win) => win.fetch('https://game.test/_framework/x.wasm', { method: 'POST' })),
                    postRequestObject: await run(reject, (win) => win.fetch({ url: 'https://game.test/_framework/x.wasm', method: 'POST' })),
                    httpError: await run(() => Promise.resolve(new Response('', { status: 500 })), (win) => win.fetch('https://game.test/_framework/x.wasm')),
                });
            })();");

        result.ShouldBe("{\"outsideFramework\":{\"outcome\":\"rejected Failed to fetch\",\"calls\":1,\"failures\":0,\"bytes\":0}," +
            "\"post\":{\"outcome\":\"rejected Failed to fetch\",\"calls\":1,\"failures\":1,\"bytes\":0}," +
            "\"postRequestObject\":{\"outcome\":\"rejected Failed to fetch\",\"calls\":1,\"failures\":1,\"bytes\":0}," +
            "\"httpError\":{\"outcome\":\"status 500\",\"calls\":1,\"failures\":1,\"bytes\":0}}");
    }

    [Fact]
    public void Controller_Fail_LogsRuleUrlAndStatusAndKeepsFirstReason()
    {
        // The failed screen only says "check the console"; the console has to say what happened.
        var result = RunNode(@"
            const logs = [];
            const c = b.createController({ now: () => 0, onHide: () => {}, log: (level, msg) => logs.push(level + ' ' + msg) });
            c.fail('fetch-non-ok', { url: 'https://game.test/_framework/dotnet.native.wasm', status: 404 });
            c.fail('script-error', { url: 'https://game.test/_framework/other.js' });
            out({ failed: c.failed, rule: c.failure.rule, status: c.failure.status, logs });");

        result.ShouldBe("{\"failed\":true,\"rule\":\"fetch-non-ok\",\"status\":404,\"logs\":[\"error boot failure: rule=fetch-non-ok url=https://game.test/_framework/dotnet.native.wasm status=404\"]}");
    }

    [Fact]
    public void Controller_FailAfterFirstFrame_IsIgnoredAndLogged()
    {
        // Once the first frame is drawn the game is running; a late 404 or script error must not
        // put a failure message over it.
        var result = RunNode(@"
            const logs = [];
            const c = b.createController({ now: () => 0, onHide: () => {}, log: (level, msg) => logs.push(level + ' ' + msg) });
            c.firstFrame();
            c.fail('onError', { message: 'late' });
            out({ failed: c.failed, hidden: c.hidden, logs });");

        result.ShouldBe("{\"failed\":false,\"hidden\":true,\"logs\":[\"warn boot failure ignored, game already running: rule=onError message=late\"]}");
    }

    [Theory]
    [InlineData("_framework/dotnet.native.abc123.wasm", "essential")]
    [InlineData("_framework/Game.abc123.wasm", "essential")]
    [InlineData("_framework/dotnet.js", "essential")]
    [InlineData("_framework/Game.dll", "essential")]
    [InlineData("_framework/dotnet.native.js", "essential")]
    [InlineData("_framework/Game.pdb", "optional")]
    [InlineData("_framework/dotnet.js.map", "optional")]
    [InlineData("_framework/dotnet.boot.js", "essential")]
    [InlineData("_framework/icudt.dat", "optional")]
    [InlineData("Content/Shader.xnb", "none")]
    public void ClassifyFrameworkUrl_Url_SeparatesBootEssentialFromOptional(string url, string expected)
    {
        // Only a file the runtime cannot start without may latch the failure screen; symbols,
        // source maps and dev-server helpers are optional.
        var result = RunNode($"out(b.classifyFrameworkUrl('{url}', 'https://game.test/index.html'));");

        result.ShouldBe($"\"{expected}\"");
    }

    [Fact]
    public void InstallFetchCounter_OptionalFrameworkFile404_IsReportedAsIgnoredNotFailure()
    {
        var result = RunNode(@"
            let failures = 0; const ignored = [];
            const win = {
                location: { href: 'https://game.test/index.html' },
                fetch: () => Promise.resolve(new Response('', { status: 404 })),
            };
            b.installFetchCounter(win, { onBytes: () => {}, onFail: () => failures++, onIgnored: (rule, info) => ignored.push([rule, info.status]) }, () => true);
            win.fetch('_framework/Game.pdb').then(() => new Promise((r) => setTimeout(r, 20))).then(() => out({ failures, ignored }));");

        result.ShouldBe("{\"failures\":0,\"ignored\":[[\"fetch-non-ok\",404]]}");
    }

    [Fact]
    public void InstallFetchCounter_EssentialFile404_ReportsRuleUrlAndStatus()
    {
        var result = RunNode(@"
            let reported;
            const win = {
                location: { href: 'https://game.test/index.html' },
                fetch: () => Promise.resolve(new Response('', { status: 404 })),
            };
            b.installFetchCounter(win, { onBytes: () => {}, onFail: (rule, info) => reported = [rule, info.status, info.url] }, () => true);
            win.fetch('_framework/dotnet.native.abc.wasm').then(() => new Promise((r) => setTimeout(r, 20))).then(() => out(reported));");

        result.ShouldBe("[\"fetch-non-ok\",404,\"_framework/dotnet.native.abc.wasm\"]");
    }

    [Fact]
    public void Controller_HasNoPhaseState()
    {
        // The engine's init is one synchronous block, so a phase line could never paint while it
        // changes. The screen shows "Loading" and the download size only.
        var result = RunNode(@"
            const c = b.createController({ now: () => 0, onHide: () => {} });
            out({ setPhase: typeof c.setPhase, phase: 'phase' in c });");

        result.ShouldBe("{\"setPhase\":\"undefined\",\"phase\":false}");
    }

    // A fake DOM just big enough for createView: elements record their children, style, attributes
    // and click listeners, so a test can render a state and then "click" the Reload button.
    private const string FakeDom = @"
            const made = [];
            const node = (tag) => { const n = { tag, className: '', style: {}, children: [], attrs: {}, listeners: {}, textContent: '',
                appendChild(c) { this.children.push(c); return c; }, setAttribute(k, v) { this.attrs[k] = v; },
                addEventListener(type, fn) { this.listeners[type] = fn; }, focus() { this.focused = true; }, parentNode: null }; made.push(n); return n; };
            const doc = { createElement: node, body: node('body') };
            const reloadNode = () => made.find((n) => n.className === 'frb-reload');";

    [Fact]
    public void CreateView_Render_NotFailed_ReloadControlIsHidden()
    {
        // Reload exists only for the failure screen. While loading it must not be visible or
        // reachable by Tab (display:none removes it from both).
        var result = RunNode(FakeDom + @"
            const view = b.createView(doc, () => {});
            view.render({ bytes: 2048, failed: false, failure: null });
            out({ tag: reloadNode().tag, display: reloadNode().style.display });");

        result.ShouldBe("{\"tag\":\"button\",\"display\":\"none\"}");
    }

    [Fact]
    public void CreateView_Render_Failed_ShowsReloadButtonLabelledReload()
    {
        var result = RunNode(FakeDom + @"
            const view = b.createView(doc, () => {});
            view.render({ bytes: 0, failed: true, failure: { rule: 'x' } });
            const r = reloadNode();
            out({ display: r.style.display, text: r.textContent, type: r.attrs.type });");

        result.ShouldBe("{\"display\":\"\",\"text\":\"Reload\",\"type\":\"button\"}");
    }

    [Fact]
    public void CreateView_Failed_ActivatingReload_CallsTheReloadCallbackOnce()
    {
        // A real <button> turns Enter and Space into a click, so the click handler is the whole
        // keyboard story.
        var result = RunNode(FakeDom + @"
            let reloads = 0;
            const view = b.createView(doc, () => reloads++);
            view.render({ bytes: 0, failed: true, failure: { rule: 'x' } });
            reloadNode().listeners.click();
            out(reloads);");

        result.ShouldBe("1");
    }

    [Fact]
    public void CreateView_FailedThenLoadingState_NeverShowsReloadWhileLoading()
    {
        var result = RunNode(FakeDom + @"
            const view = b.createView(doc, () => {});
            const seen = [];
            for (const failed of [false, true, false]) { view.render({ bytes: 0, failed, failure: failed ? { rule: 'x' } : null }); seen.push(reloadNode().style.display); }
            out(seen);");

        result.ShouldBe("[\"none\",\"\",\"none\"]");
    }

    [Fact]
    public void CreateView_Render_ShowsLoadingAndSizeWithNoPhaseLine()
    {
        var result = RunNode(FakeDom + @"
            const view = b.createView(doc, () => {});
            view.render({ bytes: 2048, failed: false, failure: null });
            const classes = made.map((n) => n.className).filter(Boolean);
            const texts = made.filter((n) => n.style.display !== 'none').map((n) => n.textContent).filter((t) => t && !t.includes('{'));
            out({ phaseElement: classes.includes('frb-phase'), texts });");

        result.ShouldBe("{\"phaseElement\":false,\"texts\":[\"Loading\",\"2 KB\"]}");
    }

    [Fact]
    public void FormatBytes_Sizes_UsesKbBelowOneMbAndOneDecimalMbAbove()
    {
        var result = RunNode(@"out([b.formatBytes(0), b.formatBytes(2048), b.formatBytes(32715571)]);");

        result.ShouldBe("[\"\",\"2 KB\",\"31.2 MB\"]");
    }
}
