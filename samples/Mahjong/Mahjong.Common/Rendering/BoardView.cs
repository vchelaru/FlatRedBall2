using System.Numerics;

namespace Mahjong.Rendering;

/// <summary>An axis-aligned world rect, Y up.</summary>
public readonly record struct BoardRect(float Left, float Bottom, float Right, float Top)
{
    public float Width => Right - Left;
    public float Height => Top - Bottom;
}

/// <summary>
/// The board camera: zoom between fitting the whole board and <c>maxZoom</c>, and pan that keeps the board
/// covering the play area (the view minus the fixed HUD bands at the top and bottom). When the board is smaller
/// than the play area on an axis it is centered on that axis instead. All sizes are world units at zoom 1.
/// </summary>
public sealed class BoardView
{
    private readonly BoardRect _board;
    private readonly float _viewWidth, _viewHeight, _topBand, _bottomBand;

    public BoardView(BoardRect board, float viewWidth, float viewHeight, float topBand, float bottomBand, float maxZoom)
    {
        _board = board;
        (_viewWidth, _viewHeight, _topBand, _bottomBand) = (viewWidth, viewHeight, topBand, bottomBand);
        FitZoom = MathF.Min(viewWidth / board.Width, (viewHeight - topBand - bottomBand) / board.Height);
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
        X = focus.X;
        Y = focus.Y - (_bottomBand - _topBand) / 2 / Zoom;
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
        float halfWidth = _viewWidth / 2 / Zoom;
        X = _board.Width <= halfWidth * 2
            ? (_board.Left + _board.Right) / 2
            : Math.Clamp(X, _board.Left + halfWidth, _board.Right - halfWidth);

        // The play area's center sits this far above the camera center; its height is what the HUD leaves.
        float playOffset = (_bottomBand - _topBand) / 2 / Zoom;
        float playHalfHeight = (_viewHeight - _topBand - _bottomBand) / 2 / Zoom;
        float playCenter = _board.Height <= playHalfHeight * 2
            ? (_board.Bottom + _board.Top) / 2
            : Math.Clamp(Y + playOffset, _board.Bottom + playHalfHeight, _board.Top - playHalfHeight);
        Y = playCenter - playOffset;
    }
}
