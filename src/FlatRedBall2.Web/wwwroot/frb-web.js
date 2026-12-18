// FlatRedBall2.Web page script: starts MonoGame's web host with FlatRedBall2's page behavior.
// index.html imports it as a module and calls start():
//
//   <script type="module">
//       import { start } from "./_content/FlatRedBall2.Web/frb-web.js";
//       start();
//   </script>
//
// The page needs <main id="monogame-host"><canvas id="canvas"></canvas></main> (or pass root and
// canvas). Any other option is passed to MonoGame's start() unchanged.

import { start as startMonoGame } from "../../_monogame/monogame-web-host.js";
import { installPointerRefresh, installTrackpadPinch, sizeCanvasBuffer } from "./canvas-input.js";

// Perf diagnostics opt-in: opening the page with ?diag=perf (optionally &frames=N, default 300)
// makes the engine print one "[frb-diag] {json}" console line after N frames and set
// window.__frbDiag to the parsed object. The engine calls these through [JSImport].
globalThis.frbDiagPlatform = function () {
    const ua = navigator.userAgent;
    let m;
    if ((m = /Firefox\/([\d.]+)/.exec(ua))) return "Firefox " + m[1];
    if ((m = /Edg\/([\d.]+)/.exec(ua))) return "Edge " + m[1];
    if ((m = /Chrome\/([\d.]+)/.exec(ua))) return "Chrome " + m[1];
    if ((m = /Version\/([\d.]+).*Safari/.exec(ua))) return "Safari " + m[1];
    return ua;
};
globalThis.frbDiagPublish = function (json) {
    globalThis.__frbDiag = JSON.parse(json);
};

/**
 * Starts the game. Returns MonoGame's host session ({ ready, stop }).
 * @param {object=} options root, canvas, and any MonoGame start() option.
 */
export function start(options = {}) {
    const root = options.root ?? document.getElementById("monogame-host");
    const canvas = options.canvas ?? document.getElementById("canvas");

    // Arrow keys, space and the mouse wheel would scroll the page (e.g. inside an itch.io iframe).
    globalThis.addEventListener("keydown", (e) => {
        if ([32, 37, 38, 39, 40].indexOf(e.keyCode) > -1) e.preventDefault();
    }, { passive: false });
    globalThis.addEventListener("wheel", (e) => e.preventDefault(), { passive: false });
    // Right-click belongs to the game.
    canvas.addEventListener("contextmenu", (e) => e.preventDefault());
    installPointerRefresh(globalThis, canvas, MouseEvent);
    // BrowserHost reads the pinch once per frame for Cursor.TrackpadPinchScale.
    globalThis.frbTakeTrackpadPinchScale = installTrackpadPinch(globalThis);
    sizeCanvasBuffer(canvas, globalThis.devicePixelRatio);
    // BrowserHost.CreateGame reads its size to start the back buffer at the canvas size.
    globalThis.frbCanvas = canvas;

    return startMonoGame({
        ...options,
        root,
        canvas,
        // boot-screen.js defines these when the page loads it; without it they are skipped.
        onFirstFrame: () => {
            globalThis.frbBootFirstFrame?.();
            options.onFirstFrame?.();
        },
        onError: (error) => {
            const text = `${error.stage}: ${error.code} - ${error.message}`;
            console.error("[frb-error] " + text);
            globalThis.frbBootFailed?.(text);
            options.onError?.(error);
        }
    });
}
