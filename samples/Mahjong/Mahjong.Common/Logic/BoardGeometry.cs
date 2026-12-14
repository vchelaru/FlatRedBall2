namespace Mahjong.Logic;

/// <summary>
/// Maps layout cells to world positions. A tile is a face plus a slab of the same size shifted right and down by
/// <see cref="LayerLift"/>. Cells step by the face size, so each tile covers the slab of its left and upper
/// neighbors, and each layer is drawn up and to the left by the same amount, so a tile's slab covers the face below
/// it: one rule for columns, rows and layers. Tiles are sized so the base grid (faces plus one slab) fills
/// <c>boardWidth</c>, shrinking if its rows would exceed <c>boardMaxHeight</c>, and the base grid is centered on
/// x = 0 and <c>centerY</c>.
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
        // Span = cells * face + one slab, with face = tile - lift and lift = ratio * width, in tile widths.
        float spanX = columns * (1 - layerLiftRatio) + layerLiftRatio;
        float spanY = rows * (tileAspect - layerLiftRatio) + layerLiftRatio;
        TileWidth = MathF.Min(boardWidth / spanX, boardMaxHeight / spanY);
        TileHeight = TileWidth * tileAspect;
        LayerLift = layerLiftRatio * TileWidth;
        _left = -spanX * TileWidth / 2;
        _top = centerY + spanY * TileWidth / 2;
    }

    /// <summary>The whole tile's width in world units: the face plus the slab showing on its right.</summary>
    public float TileWidth { get; }

    /// <summary>The whole tile's height: the face plus the slab showing below it.</summary>
    public float TileHeight { get; }

    /// <summary>The column step: the tile minus its slab, so the next tile right covers this one's slab.</summary>
    public float FaceWidth => TileWidth - LayerLift;

    /// <summary>The row step: the tile minus its slab, so the next row down covers this one's slab.</summary>
    public float FaceHeight => TileHeight - LayerLift;

    /// <summary>The slab's offset from the face, and how far each layer is drawn above and to the left of the one below it.</summary>
    public float LayerLift { get; }

    /// <summary>Brightness of a tile on <paramref name="layer"/>: 1 on the top layer, <paramref name="step"/> darker per layer below.</summary>
    public static float LayerShade(int layer, int topLayer, float step) => 1 - (topLayer - layer) * step;

    /// <summary>
    /// Sort key for drawing: layer, then right plus down (in half cells), then column. Every overlapping neighbor
    /// that sits more right plus down draws later, so on one layer faces always cover slabs, even for neighbors
    /// offset half a row or column.
    /// </summary>
    public static int DrawOrder(TilePosition p) => p.Layer * 10000 + (p.X + p.Y) * 100 + p.X;

    /// <summary>Top-left corner of the tile's face, in world units (Y up).</summary>
    public (float Left, float Top) TopLeft(TilePosition p) =>
        (_left + (p.X - _minX) * FaceWidth / 2 - p.Layer * LayerLift, _top - (p.Y - _minY) * FaceHeight / 2 + p.Layer * LayerLift);
}
