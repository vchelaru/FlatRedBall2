using System;
using System.Runtime.InteropServices.JavaScript;
using FlatRedBall2.Rendering;

namespace FlatRedBall2.BlazorGL;

/// <summary>
/// The browser Page Visibility API as an <see cref="IBrowserPageVisibilityApi"/>. Window focus and
/// blur need nothing here: KNI already maps them to <c>Game.Activated</c>/<c>Deactivated</c>.
/// </summary>
public sealed partial class BrowserPageVisibilityApi : IBrowserPageVisibilityApi
{
    private JSObject? _document;
    // Shared proxy (see BrowserCanvasApi): re-fetch if other code disposed its reference to document.
    private JSObject Document => _document is { IsDisposed: false }
        ? _document
        : _document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;

    /// <summary>Adds the <c>visibilitychange</c> listener; one instance per page.</summary>
    public BrowserPageVisibilityApi() => AddEventListener("visibilitychange", () => VisibilityChanged?.Invoke());

    /// <inheritdoc />
    public bool IsVisible => Document.GetPropertyAsString("visibilityState") == "visible";

    /// <inheritdoc />
    public bool HasFocus => HasFocusJs();

    /// <inheritdoc />
    public event Action? VisibilityChanged;

    [JSImport("globalThis.document.addEventListener")]
    private static partial void AddEventListener(string type, [JSMarshalAs<JSType.Function>] Action listener);

    [JSImport("globalThis.document.hasFocus")]
    private static partial bool HasFocusJs();
}
