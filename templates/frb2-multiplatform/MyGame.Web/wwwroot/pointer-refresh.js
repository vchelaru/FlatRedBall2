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
