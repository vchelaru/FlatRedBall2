using System.Numerics;

namespace Mahjong.Rendering;

/// <summary>
/// Tells a tap from a drag: a press becomes a drag once it moves more than the slop from where it started, and
/// stays one. Only a release that never dragged and was not cancelled (a second finger) counts as a tap.
/// </summary>
public sealed class TapGesture
{
    private readonly float _slop;
    private Vector2 _start;
    private bool _pressed, _cancelled;

    public TapGesture(float slopPixels) => _slop = slopPixels;

    public bool IsDragging { get; private set; }

    public void Press(Vector2 screen)
    {
        (_start, _pressed, _cancelled, IsDragging) = (screen, true, false, false);
    }

    public void Move(Vector2 screen)
    {
        if (_pressed && Vector2.Distance(screen, _start) > _slop) IsDragging = true;
    }

    public void Cancel() => _cancelled = true;

    /// <summary>Ends the press; true when it was a tap.</summary>
    public bool Release()
    {
        bool tap = _pressed && !_cancelled && !IsDragging;
        _pressed = false;
        return tap;
    }
}
