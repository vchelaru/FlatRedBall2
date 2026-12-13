namespace IGB4.Logic;

/// <summary>Auto-pause when the game window loses focus.</summary>
public sealed class FocusPause
{
    // Starts unfocused: the web build reports IsActive false until the page first gets focus,
    // so only a focused-to-unfocused change actually seen counts as losing focus.
    private bool _wasActive;

    /// <summary>Call once per frame with the window's current focus.</summary>
    /// <param name="canPause">False while already paused or after game over.</param>
    public bool ShouldPause(bool isActive, bool canPause)
    {
        bool lost = _wasActive && !isActive && canPause;
        _wasActive = isActive;
        return lost;
    }
}
