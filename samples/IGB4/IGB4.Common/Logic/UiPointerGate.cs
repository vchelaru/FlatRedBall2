namespace IGB4.Logic;

/// <summary>
/// Keeps a press meant for an on-screen button (the HUD pause button) from also aiming or firing:
/// a gesture that starts on the button is blocked until it is released, and so is any frame with the
/// pointer over the button.
/// </summary>
public sealed class UiPointerGate
{
    private bool _gestureOnUi;

    /// <summary>Call once per frame with this frame's pointer state. True means ignore the pointer.</summary>
    public bool IsBlocked(bool pressed, bool released, bool overUi)
    {
        // A release can go unseen (the shooter does not run while paused), so each press starts over.
        if (pressed) _gestureOnUi = overUi;
        bool blocked = _gestureOnUi || overUi;
        if (released) _gestureOnUi = false;
        return blocked;
    }
}
