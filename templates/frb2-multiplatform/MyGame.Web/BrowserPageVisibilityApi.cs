using System;
using System.Runtime.InteropServices.JavaScript;
using FlatRedBall2.Rendering;

namespace GameNamespace.Web;

/// <summary>
/// The browser Page Visibility API as an <see cref="IBrowserPageVisibilityApi"/>. Window focus and
/// blur need nothing here: MonoGame already maps them to <c>Game.Activated</c>/<c>Deactivated</c>.
/// </summary>
public sealed partial class BrowserPageVisibilityApi : IBrowserPageVisibilityApi
{
    private JSObject? _document;
    // A JS object has one JSObject proxy shared by every holder, so other code (Gum's input, a
    // game's own interop) disposing its reference to document disposes this one. Re-fetch then.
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
