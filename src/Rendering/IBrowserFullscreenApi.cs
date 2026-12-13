namespace FlatRedBall2.Rendering;

/// <summary>
/// The slice of the browser Fullscreen API that <see cref="FlatRedBallService.ApplyWindowSettings"/>
/// needs on the web. A seam so the engine logic runs under plain .NET in tests; the real
/// implementation lives in <c>FlatRedBall2.BlazorGL</c>, which assigns it to
/// <see cref="FlatRedBallService.BrowserFullscreen"/> automatically.
/// </summary>
public interface IBrowserFullscreenApi
{
    /// <summary>
    /// <c>document.fullscreenEnabled</c>. False where the page cannot go fullscreen at all, notably
    /// iPhone Safari (fullscreen there is video-only; "Add to Home Screen" is the alternative).
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>Whether the page is fullscreen right now (<c>document.fullscreenElement</c> is set).</summary>
    bool IsActive { get; }

    /// <summary>
    /// Asks the browser to make the page fullscreen. The browser refuses unless a user gesture
    /// (tap, click, key press) happened within its activation window, so call it from input handling.
    /// The result is asynchronous; <see cref="IsActive"/> turns true once the browser grants it.
    /// </summary>
    void Request();

    /// <summary>Leaves fullscreen.</summary>
    void Exit();
}
