using System;

namespace FlatRedBall2;

/// <summary>
/// Turns raw platform focus signals (window activation, browser page visibility) into one
/// focused/unfocused state and raises <see cref="Lost"/>/<see cref="Gained"/> on its edges only.
/// </summary>
/// <remarks>
/// Both inputs start assumed true: a web page is unfocused until its first click, and that start
/// must not read as a loss. Events are raised synchronously from the signal rather than at the next
/// frame, because a hidden browser tab stops animation frames: deferring would coalesce a hide and
/// the later show into no change at all.
/// </remarks>
internal sealed class FocusTracker
{
    private bool _windowActive = true;
    private bool _pageVisible = true;

    public bool IsFocused => _windowActive && _pageVisible;

    public event Action? Lost;
    public event Action? Gained;

    public void OnWindowActivationChanged(bool active) => Apply(() => _windowActive = active);

    /// <param name="documentHasFocus">
    /// <c>document.hasFocus()</c> when the event fired. iOS Safari may skip the window focus event
    /// when the page comes back, so a visible page that has focus counts as activated.
    /// </param>
    public void OnPageVisibilityChanged(bool visible, bool documentHasFocus) => Apply(() =>
    {
        _pageVisible = visible;
        if (visible && documentHasFocus) _windowActive = true;
    });

    private void Apply(Action change)
    {
        bool was = IsFocused;
        change();
        if (was == IsFocused) return;
        if (IsFocused) Gained?.Invoke();
        else Lost?.Invoke();
    }
}
