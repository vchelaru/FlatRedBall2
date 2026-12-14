using System;
using System.Runtime.InteropServices.JavaScript;
using FlatRedBall2.Input;

namespace FlatRedBall2.BlazorGL;

/// <summary>
/// Feeds the browser's mouse button events to the engine cursor. KNI's browser mouse keeps only the
/// latest state, so a press and release that land between two frames (a trackpad tap, a scripted
/// click) never show up in <c>Mouse.GetState</c>; recorded, each plays on its own frame.
/// </summary>
internal static partial class BrowserMouseButtonEvents
{
    private const string CanvasId = "theCanvas";

    /// <summary>Adds the window listeners; call once per page.</summary>
    public static void Attach(Cursor cursor)
    {
        AddEventListener("pointerdown", e => OnPointerEvent(e, cursor, isDown: true));
        AddEventListener("pointerup", e => OnPointerEvent(e, cursor, isDown: false));
    }

    private static void OnPointerEvent(JSObject pointerEvent, Cursor cursor, bool isDown)
    {
        using (pointerEvent)
        {
            // Touch and pen reach the cursor through TouchPanel already.
            if (pointerEvent.GetPropertyAsString("pointerType") != "mouse") return;
            // Not disposed: the canvas proxy is shared with every other holder of the canvas element.
            bool onCanvas = pointerEvent.GetPropertyAsJSObject("target")?.GetPropertyAsString("id") == CanvasId;
            // A press belongs to the game only on its canvas; a release counts anywhere.
            if (isDown && !onCanvas) return;
            MouseButton? button = pointerEvent.GetPropertyAsInt32("button") switch
            {
                0 => MouseButton.Left,
                2 => MouseButton.Right,
                _ => null,
            };
            if (button is not { } b) return;
            // Where it happened, in the canvas CSS pixels KNI's polled mouse uses: the next action
            // may move the pointer before the frame that plays this change.
            if (onCanvas)
                cursor.RecordButtonEvent(b, isDown,
                    (int)pointerEvent.GetPropertyAsDouble("offsetX"), (int)pointerEvent.GetPropertyAsDouble("offsetY"));
            else
                cursor.RecordButtonEvent(b, isDown);
        }
    }

    [JSImport("globalThis.window.addEventListener")]
    private static partial void AddEventListener(string type, [JSMarshalAs<JSType.Function<JSType.Object>>] Action<JSObject> listener);
}
