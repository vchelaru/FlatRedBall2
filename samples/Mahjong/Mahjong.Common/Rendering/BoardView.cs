using System.Numerics;

namespace Mahjong.Rendering;

/// <summary>An axis-aligned world rect, Y up.</summary>
public readonly record struct BoardRect(float Left, float Bottom, float Right, float Top)
{
    public float Width => Right - Left;
    public float Height => Top - Bottom;
}

/// <summary>How far the fixed HUD reaches in from each edge of the view, in world units at zoom 1.</summary>
public readonly record struct HudInsets(float Left, float Top, float Right, float Bottom);

/// <summary>
/// The board camera: zoom between fitting the whole board and <c>maxZoom</c>, and pan that keeps the board
/// covering the play area (the view minus the HUD insets). When the board is smaller than the play area on an
/// axis it is centered on that axis instead. All sizes are world units at zoom 1.
/// </summary>
public sealed class BoardView
{
    private readonly BoardRect _board;
    private readonly float _viewWidth, _viewHeight;
    private readonly HudInsets _hud;

    public BoardView(BoardRect board, float viewWidth, float viewHeight, HudInsets hud, float maxZoom)
    {
        _board = board;
        (_viewWidth, _viewHeight, _hud) = (viewWidth, viewHeight, hud);
        FitZoom = MathF.Min((viewWidth - hud.Left - hud.Right) / board.Width, (viewHeight - hud.Top - hud.Bottom) / board.Height);
        MaxZoom = maxZoom;
    }

    public float FitZoom { get; }

    /// <summary>Largest zoom; never below <see cref="FitZoom"/>, so a max under it means no zooming in.</summary>
    public float MaxZoom
    {
        get => _maxZoom;
        set
        {
            _maxZoom = MathF.Max(FitZoom, value);
            Zoom = Math.Clamp(Zoom, FitZoom, _maxZoom);
            Clamp();
        }
    }
    private float _maxZoom;

    public float Zoom { get; private set; }
    public float X { get; private set; }
    public float Y { get; private set; }

    // The play area's center is this far from the camera center, in world units at the current zoom.
    private float PlayOffsetX => (_hud.Left - _hud.Right) / 2 / Zoom;
    private float PlayOffsetY => (_hud.Bottom - _hud.Top) / 2 / Zoom;

    /// <summary>Shows the whole board.</summary>
    public void Fit()
    {
        Zoom = FitZoom;
        Clamp();
    }

    /// <summary>Zooms to <paramref name="zoom"/> with the play area centered on <paramref name="focus"/>, within the limits.</summary>
    public void Show(float zoom, Vector2 focus)
    {
        Zoom = Math.Clamp(zoom, FitZoom, MaxZoom);
        X = focus.X - PlayOffsetX;
        Y = focus.Y - PlayOffsetY;
        Clamp();
    }

    /// <summary>Zooms by <paramref name="factor"/>, keeping the world point <paramref name="focus"/> where it is on screen.</summary>
    public void ZoomAt(float factor, Vector2 focus)
    {
        float zoom = Math.Clamp(Zoom * factor, FitZoom, MaxZoom);
        float keep = Zoom / zoom;
        X = focus.X + (X - focus.X) * keep;
        Y = focus.Y + (Y - focus.Y) * keep;
        Zoom = zoom;
        Clamp();
    }

    /// <summary>Moves the camera by (<paramref name="dx"/>, <paramref name="dy"/>) world units.</summary>
    public void Pan(float dx, float dy)
    {
        X += dx;
        Y += dy;
        Clamp();
    }

    private void Clamp()
    {
        if (Zoom <= 0) return;
        X = ClampAxis(X + PlayOffsetX, _board.Left, _board.Right, (_viewWidth - _hud.Left - _hud.Right) / 2 / Zoom) - PlayOffsetX;
        Y = ClampAxis(Y + PlayOffsetY, _board.Bottom, _board.Top, (_viewHeight - _hud.Top - _hud.Bottom) / 2 / Zoom) - PlayOffsetY;
    }

    // Clamps the play area's center so the board covers it, or centers the board when it is the smaller one.
    private static float ClampAxis(float playCenter, float boardMin, float boardMax, float playHalf) =>
        boardMax - boardMin <= playHalf * 2
            ? (boardMin + boardMax) / 2
            : Math.Clamp(playCenter, boardMin + playHalf, boardMax - playHalf);
}
