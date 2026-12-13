using System;

namespace FlatRedBall2.Rendering;

/// <summary>
/// The browser Page Visibility API (<c>document.visibilityState</c> and the <c>visibilitychange</c>
/// event) that feeds <see cref="FlatRedBallService.FocusLost"/>/<see cref="FlatRedBallService.FocusGained"/>
/// on the web. A seam so the engine logic runs under plain .NET in tests; <c>FlatRedBall2.BlazorGL</c>
/// assigns the real one to <see cref="FlatRedBallService.BrowserPageVisibility"/> automatically.
/// </summary>
public interface IBrowserPageVisibilityApi
{
    /// <summary>Whether <c>document.visibilityState</c> is <c>"visible"</c>.</summary>
    bool IsVisible { get; }

    /// <summary><c>document.hasFocus()</c>.</summary>
    bool HasFocus { get; }

    /// <summary>
    /// Raised on <c>visibilitychange</c>: tab switch, window minimize, phone lock, app switch.
    /// </summary>
    event Action? VisibilityChanged;
}
