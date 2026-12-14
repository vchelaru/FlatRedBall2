// FlatRedBall2 BlazorGL host script. Replaces ~40 lines of inline <script> boilerplate
// (KNI WASM shim tags + tickJS + initRenderJS) with one <script src="frb-host.js"> in
// index.html.
//
// Loaded synchronously after blazor.webassembly.js. Uses document.write to inject the
// nkast.Wasm.* shim tags so the version pin lives in exactly one place. document.write
// during initial parse is the supported mechanism for sync-ordered script insertion;
// browsers warn only when called from cross-origin parser-blocking scripts (not us).
//
// This file is yours — modify it to add diagnostics, change canvas behavior, etc.
// The version pin below must match nkast.Kni.Platform.Blazor.GL in MyGame.BlazorGL.csproj.

// The shim list matches KNI's own BlazorGL template index.html. XHR is required: KNI's TitleContainer
// reads every content file through nkXHR. A console "404" that names XHR.<v>.js is only the script that
// issued the request (usually Gum's optional Content/Shader.xnb probe), not the shim itself failing.
(function () {
    var v = '10.0.3';
    var shims = [
        ['nkast.Wasm.JSInterop', 'JSObject'],
        ['nkast.Wasm.Dom',       'Window'],
        ['nkast.Wasm.Dom',       'Document'],
        ['nkast.Wasm.Dom',       'Navigator'],
        ['nkast.Wasm.Dom',       'Gamepad'],
        ['nkast.Wasm.Dom',       'Media'],
        ['nkast.Wasm.XHR',       'XHR'],
        ['nkast.Wasm.Canvas',    'Canvas'],
        ['nkast.Wasm.Canvas',    'CanvasGLContext'],
        ['nkast.Wasm.Audio',     'Audio'],
        ['nkast.Wasm.XR',        'XR']
    ];
    for (var i = 0; i < shims.length; i++) {
        // Split </script> string so this file itself parses correctly when inlined.
        document.write('<script src="_content/' + shims[i][0] + '/js/' + shims[i][1] + '.' + v + '.js"></scr' + 'ipt>');
    }
})();

// Per-frame loop. window.frbBeforeTick is an optional hook for fixed-canvas pattern users
// who need to re-pin canvas.width/height each frame.
function tickJS() {
    if (typeof window.frbBeforeTick === 'function') window.frbBeforeTick();
    // Optional hook (boot-screen.js): true skips this frame's tick, so the page paints once
    // before the first tick's synchronous engine init blocks the thread.
    var skip = false;
    try { skip = typeof window.frbSkipTick === 'function' && window.frbSkipTick() === true; } catch (e) { }
    if (!skip) {
        try {
            window.theInstance.invokeMethod('TickDotNet');
        } catch (e) {
            console.error('TickDotNet exception:', e);
        }
    }
    window.requestAnimationFrame(tickJS);
}

// Called from Blazor's OnAfterRender via JSInterop. window.frbAfterInit is an optional
// hook for consumers that need to capture canvas/holder dimensions at init time.
// If wwwroot/content-manifest.json exists (written by the GenerateContentManifest
// target in this project's .csproj), initRenderJS fetches it and prefetches every listed content file into the
// browser HTTP cache during title/loading screens.
window.initRenderJS = function (instance) {
    window.theInstance = instance;
    var canvas = document.getElementById('theCanvas');
    var holder = document.getElementById('canvasHolder');
    canvas.width = holder.clientWidth;
    canvas.height = holder.clientHeight;
    canvas.addEventListener("contextmenu", function (e) { e.preventDefault(); });
    canvas.tabIndex = 0;
    canvas.focus();
    canvas.addEventListener("click", function () { canvas.focus(); });
    window.frbInstallFocusOnPress(canvas);

    fetch('content-manifest.json')
        .then(function (r) { return r.ok ? r.json() : []; })
        .then(function (files) {
            for (var i = 0; i < files.length; i++) {
                fetch(files[i]).catch(function () {});
            }
        })
        .catch(function () {});

    if (typeof window.frbAfterInit === 'function') window.frbAfterInit(canvas, holder);
    window.requestAnimationFrame(tickJS);
};

// KNI's Game.IsActive changes only on window focus/blur events, and while it is false the engine
// cursor and Gum both ignore presses (movement still registers). A page that is already focused
// when it loads gets no focus event, so every click was dropped. A press on the canvas means the
// page has focus: send KNI the focus event it missed before the press is read.
window.frbInstallFocusOnPress = function (canvas) {
    var focusSeen = false;
    window.addEventListener("focus", function () { focusSeen = true; });
    window.addEventListener("blur", function () { focusSeen = false; });
    canvas.addEventListener("pointerdown", function () {
        if (!focusSeen) window.dispatchEvent(new FocusEvent("focus"));
    }, true);
};

// Perf diagnostics opt-in: opening the page with ?diag=perf (optionally &frames=N, default 300)
// makes the engine print one "[frb-diag] {json}" console line after N frames and set
// window.__frbDiag to the parsed object. Called from the host page's C# when it is enabled.
window.frbDiagPlatform = function () {
    var ua = navigator.userAgent, m;
    if ((m = /Firefox\/([\d.]+)/.exec(ua))) return 'Firefox ' + m[1];
    if ((m = /Edg\/([\d.]+)/.exec(ua))) return 'Edge ' + m[1];
    if ((m = /Chrome\/([\d.]+)/.exec(ua))) return 'Chrome ' + m[1];
    if ((m = /Version\/([\d.]+).*Safari/.exec(ua))) return 'Safari ' + m[1];
    return ua;
};
window.frbDiagPublish = function (json) {
    window.__frbDiag = JSON.parse(json);
};

// Prevent arrow keys, space, and mouse wheel from scrolling the page (e.g. inside an
// itch.io iframe). Games that need these events can override by removing these listeners.
window.addEventListener("keydown", function (e) {
    if ([32, 37, 38, 39, 40].indexOf(e.keyCode) > -1)
        e.preventDefault();
}, { passive: false });
window.addEventListener("wheel", function (e) {
    e.preventDefault();
}, { passive: false });

// Blazor's loader sets maxParallelDownloads to 1,000,000 (no throttle) and disables download
// retry, so it requests every _framework/ file at once. A server that advertises 100 HTTP/2
// streams (Kestrel's default) queues the overflow, and if the browser rebuilds its certificate
// verifier meanwhile (common in a freshly launched browser), Chromium fails every queued request
// with ERR_CERT_VERIFIER_CHANGED and the game never boots (#1467). Keep this below 100 so nothing
// queues. Blazor.start({configureRuntime}) is the only place this can be set.
var FRB_MAX_PARALLEL_DOWNLOADS = 50;

// The page must load blazor.webassembly.js with autostart="false"; this then starts Blazor with
// the cap. A page that still autostarts is left alone (Blazor.start would throw "already started").
(function () {
    var tag = document.querySelector('script[src$="blazor.webassembly.js"]');
    if (!tag || tag.getAttribute('autostart') !== 'false') return;
    // debugLevel -1 (the dev-server default) turns on debugger support in the .NET runtime, which makes
    // interpreted code roughly twice as slow to start. Default it off; add ?debug to the page URL to
    // get breakpoints back.
    var debugging = /[?&]debug(=|&|$)/.test(window.location.search);
    window.Blazor.start({
        configureRuntime: function (dotnet) {
            dotnet.withConfig({
                maxParallelDownloads: FRB_MAX_PARALLEL_DOWNLOADS,
                debugLevel: debugging ? -1 : 0
            });
        }
    }).catch(function (e) { console.error(e); });
})();
