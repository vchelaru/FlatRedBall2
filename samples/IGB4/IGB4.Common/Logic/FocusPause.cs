namespace IGB4.Logic;

/// <summary>Auto-pause when the game window loses focus.</summary>
public static class FocusPause
{
    /// <param name="canPause">False while already paused or after game over.</param>
    public static bool ShouldPause(bool wasActive, bool isActive, bool canPause) =>
        wasActive && !isActive && canPause;
}
