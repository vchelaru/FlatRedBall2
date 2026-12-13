using System.Runtime.InteropServices.JavaScript;
using FlatRedBall2.Rendering;

namespace FlatRedBall2.BlazorGL;

/// <summary>
/// The page's <c>theCanvas</c> element and <c>window.devicePixelRatio</c> as an
/// <see cref="IBrowserCanvasApi"/>. The canvas's displayed size comes from its CSS (it fills
/// <c>canvasHolder</c>), so writing its back-buffer size never changes its layout.
/// </summary>
public sealed partial class BrowserCanvasApi : IBrowserCanvasApi
{
    private JSObject? _canvas;
    private JSObject Canvas => _canvas ??= GetElementById("theCanvas");

    [JSImport("globalThis.document.getElementById")]
    private static partial JSObject GetElementById(string id);

    /// <inheritdoc />
    public int CssWidth => Canvas.GetPropertyAsInt32("clientWidth");

    /// <inheritdoc />
    public int CssHeight => Canvas.GetPropertyAsInt32("clientHeight");

    /// <inheritdoc />
    public double DevicePixelRatio => JSHost.GlobalThis.GetPropertyAsDouble("devicePixelRatio");

    /// <inheritdoc />
    public int BufferWidth => Canvas.GetPropertyAsInt32("width");

    /// <inheritdoc />
    public int BufferHeight => Canvas.GetPropertyAsInt32("height");

    /// <inheritdoc />
    public void SetBufferSize(int width, int height)
    {
        Canvas.SetProperty("width", width);
        Canvas.SetProperty("height", height);
    }
}
