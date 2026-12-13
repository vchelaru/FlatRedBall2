namespace FlatRedBall2.Rendering;

/// <summary>
/// The canvas measurements the engine needs on the web to keep the back buffer at the screen's
/// real pixel density. A seam so the engine logic runs under plain .NET in tests; the real
/// implementation lives in <c>FlatRedBall2.BlazorGL</c>, which assigns it to
/// <see cref="FlatRedBallService.BrowserCanvas"/> automatically.
/// </summary>
public interface IBrowserCanvasApi
{
    /// <summary>The canvas's displayed width in CSS pixels (<c>clientWidth</c>).</summary>
    int CssWidth { get; }

    /// <summary>The canvas's displayed height in CSS pixels (<c>clientHeight</c>).</summary>
    int CssHeight { get; }

    /// <summary><c>window.devicePixelRatio</c>: device pixels per CSS pixel. Changes with browser zoom and between monitors.</summary>
    double DevicePixelRatio { get; }

    /// <summary>The canvas's back-buffer width (<c>canvas.width</c>).</summary>
    int BufferWidth { get; }

    /// <summary>The canvas's back-buffer height (<c>canvas.height</c>).</summary>
    int BufferHeight { get; }

    /// <summary>Sets <c>canvas.width</c>/<c>canvas.height</c>. Doing so clears the drawing buffer.</summary>
    void SetBufferSize(int width, int height);
}
