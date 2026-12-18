// Canvas setup that keeps pointer input in the right place.
//
// MonoGame's web host converts a mouse position to back-buffer pixels when the mousemove arrives,
// and a button press reuses the last converted position. A move that arrives before the back buffer
// follows the canvas (the first frames, or a page that had no focus yet) leaves that position wrong
// until the mouse moves again, so a click without a move lands somewhere else.
//
// installPointerRefresh re-sends the pointer position as a mousemove right before each button press
// and release reaches the canvas, so the press uses a position converted with the current size.

/**
 * @param {EventTarget} win window; its capture-phase listeners run before the canvas's own.
 * @param {EventTarget} canvas the game canvas.
 * @param {function(new:MouseEvent, string, MouseEventInit)} MouseEventType the MouseEvent constructor.
 */
export function installPointerRefresh(win, canvas, MouseEventType) {
    const refresh = (e) => {
        if (e.target !== canvas) return;
        canvas.dispatchEvent(new MouseEventType("mousemove", {
            clientX: e.clientX,
            clientY: e.clientY,
            screenX: e.screenX,
            screenY: e.screenY,
            buttons: e.buttons,
            bubbles: true
        }));
    };
    win.addEventListener("mousedown", refresh, true);
    win.addEventListener("mouseup", refresh, true);
}

/**
 * Sizes the canvas drawing buffer to its displayed size in device pixels, which is what MonoGame's
 * host does on its first resize. Done before the game starts, BrowserHost.CreateGame can start the
 * back buffer at that size instead of 800x480: input handled in the frames before the first resize
 * (the engine's first frames can block the page for seconds) would otherwise be converted with the
 * default size.
 * @param {HTMLCanvasElement} canvas the game canvas.
 * @param {number} devicePixelRatio window.devicePixelRatio.
 */
export function sizeCanvasBuffer(canvas, devicePixelRatio) {
    const dpr = devicePixelRatio || 1;
    canvas.width = Math.max(1, Math.round(canvas.clientWidth * dpr));
    canvas.height = Math.max(1, Math.round(canvas.clientHeight * dpr));
}

/**
 * Routes a trackpad pinch to the game as a smooth scale. Chrome, Edge and Firefox report a pinch as
 * a wheel event with ctrlKey set; MonoGame's host rounds wheel input to one notch per 100 pixels,
 * so a whole pinch would reach the game as one or two coarse zoom steps. Those events are stopped
 * here, before the canvas sees them. Safari reports a pinch as gesture events and zooms the page
 * unless they are cancelled.
 * @param {EventTarget} win window; its capture-phase listeners run before the canvas's own.
 * @returns {function(): number} the scale pinched since the last call (1 for none); resets it.
 */
export function installTrackpadPinch(win) {
    let logScale = 0;
    // Safari's scale since gesturestart, or null outside a gesture.
    let gestureScale = null;
    win.addEventListener("wheel", (e) => {
        if (!e.ctrlKey || e.deltaMode !== 0) return;
        e.preventDefault();
        e.stopPropagation();
        // Chromium sends deltaY = -100 * ln(scale), so the deltas of a pinch add up in log space.
        if (gestureScale === null) logScale -= e.deltaY / 100;
    }, { capture: true, passive: false });
    win.addEventListener("gesturestart", (e) => {
        e.preventDefault();
        gestureScale = 1;
    }, { capture: true, passive: false });
    win.addEventListener("gesturechange", (e) => {
        e.preventDefault();
        if (gestureScale !== null && e.scale > 0) logScale += Math.log(e.scale / gestureScale);
        gestureScale = e.scale;
    }, { capture: true, passive: false });
    win.addEventListener("gestureend", (e) => {
        e.preventDefault();
        gestureScale = null;
    }, { capture: true, passive: false });
    return () => {
        const scale = Math.exp(logScale);
        logScale = 0;
        return scale;
    };
}
