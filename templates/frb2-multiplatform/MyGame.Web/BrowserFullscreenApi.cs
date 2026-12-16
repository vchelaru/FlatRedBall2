using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;
using FlatRedBall2.Rendering;

namespace GameNamespace.Web;

/// <summary>
/// The browser Fullscreen API as an <see cref="IBrowserFullscreenApi"/>. Fullscreen is requested on
/// <c>document.documentElement</c>, so the whole page (and the canvas holder that fills it) goes
/// fullscreen and the canvas resizes the normal way.
/// </summary>
/// <remarks>
/// The game asks for fullscreen from a Gum click, which runs in the frame after the DOM event. Chrome
/// and Safari keep the tap's user activation alive for a short window, which covers that frame; a
/// refused request is logged to the browser console instead of throwing.
/// </remarks>
public sealed partial class BrowserFullscreenApi : IBrowserFullscreenApi
{
    private JSObject? _document;
    // A JS object has one JSObject proxy shared by every holder, so other code (Gum's input, a
    // game's own interop) disposing its reference to document disposes this one. Re-fetch then.
    private JSObject Document => _document is { IsDisposed: false }
        ? _document
        : _document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;

    /// <inheritdoc />
    public bool IsEnabled => Document.GetPropertyAsBoolean("fullscreenEnabled");

    /// <inheritdoc />
    // Never disposed: the element's proxy is shared with every other reference to it.
    public bool IsActive => Document.GetPropertyAsJSObject("fullscreenElement") != null;

    /// <inheritdoc />
    public void Request() => Observe(RequestJs(), "requestFullscreen");

    /// <inheritdoc />
    public void Exit() => Observe(ExitJs(), "exitFullscreen");

    [JSImport("globalThis.document.documentElement.requestFullscreen")]
    [return: JSMarshalAs<JSType.Promise<JSType.Void>>]
    private static partial Task RequestJs();

    [JSImport("globalThis.document.exitFullscreen")]
    [return: JSMarshalAs<JSType.Promise<JSType.Void>>]
    private static partial Task ExitJs();

    private static void Observe(Task task, string name) =>
        task.ContinueWith(t => System.Diagnostics.Debug.WriteLine($"{name} refused: {t.Exception?.GetBaseException().Message}"),
            TaskContinuationOptions.OnlyOnFaulted);
}
