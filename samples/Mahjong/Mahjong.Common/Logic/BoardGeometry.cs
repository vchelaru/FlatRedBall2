namespace Mahjong.Logic;

/// <summary>
/// Maps layout cells to world positions. Tiles are sized so the base grid fills <c>boardWidth</c>
/// (shrinking if its rows would exceed <c>boardMaxHeight</c>), and the base grid is centered on
/// <c>centerY</c>. Each layer is drawn up and to the left by <c>layerLiftRatio * TileWidth</c>, the classic
/// stacked look: the tile edges on the right and bottom show below it.
/// </summary>
public sealed class BoardGeometry
{
    private readonly int _minX, _minY;
    private readonly float _left, _top;

    public BoardGeometry(IReadOnlyList<TilePosition> positions, float boardWidth, float boardMaxHeight,
        float tileAspect, float layerLiftRatio, float centerY)
    {
        _minX = positions.Min(p => p.X);
        _minY = positions.Min(p => p.Y);
        float columns = (positions.Max(p => p.X) - _minX + 2) / 2f;
        float rows = (positions.Max(p => p.Y) - _minY + 2) / 2f;
        TileWidth = MathF.Min(boardWidth / columns, boardMaxHeight / (rows * tileAspect));
        TileHeight = TileWidth * tileAspect;
        LayerLift = layerLiftRatio * TileWidth;
        _left = -columns * TileWidth / 2;
        _top = centerY + rows * TileHeight / 2;
    }

    /// <summary>One cell's width in world units.</summary>
    public float TileWidth { get; }

    /// <summary>The face height: the row step. The tile's thickness band hangs below it.</summary>
    public float TileHeight { get; }

    /// <summary>How far each layer is drawn above and to the left of the one below it.</summary>
    public float LayerLift { get; }

    /// <summary>Brightness of a tile on <paramref name="layer"/>: 1 on the top layer, <paramref name="step"/> darker per layer below.</summary>
    public static float LayerShade(int layer, int topLayer, float step) => 1 - (topLayer - layer) * step;

    /// <summary>Top-left corner of the tile's face, in world units (Y up).</summary>
    public (float Left, float Top) TopLeft(TilePosition p) =>
        (_left + (p.X - _minX) * TileWidth / 2 - p.Layer * LayerLift, _top - (p.Y - _minY) * TileHeight / 2 + p.Layer * LayerLift);
}
