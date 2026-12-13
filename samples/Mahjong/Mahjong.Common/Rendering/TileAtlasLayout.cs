using Mahjong.Logic;
using Microsoft.Xna.Framework;

namespace Mahjong.Rendering;

/// <summary>How a tile is highlighted. Blocked tiles get the dim cell on top instead.</summary>
public enum TileLook { None, Selected, Hinted, Hovered }

/// <summary>
/// Where each pre-rendered tile layer lives in the atlas texture: one face per kind, the tile body per
/// highlight (Hinted reuses the plain body; it changes only the outline), the outlines, and the blocked dim.
/// Every cell has the same size: one tile plus room for its drop shadow, in world units times <see cref="Scale"/>.
/// </summary>
public sealed class TileAtlasLayout
{
    private const int BodyStart = TileKinds.Count;
    private const int HighlightStart = BodyStart + 3;
    public const int DimCell = HighlightStart + 3;
    public const int CellCount = DimCell + 1;

    /// <summary>Texture pixels per world unit.</summary>
    public float Scale { get; }
    public int CellPixelWidth { get; }
    public int CellPixelHeight { get; }
    public int Columns { get; }
    public int TextureWidth { get; }
    public int TextureHeight { get; }

    /// <summary>
    /// Picks the largest scale up to <paramref name="maxScale"/> at which all cells fit in a
    /// <paramref name="maxTextureSize"/> square, so the atlas stays sharp for any tile size the game uses.
    /// </summary>
    public TileAtlasLayout(float cellWidth, float cellHeight, float maxScale, int maxTextureSize)
    {
        for (float scale = maxScale; ; scale *= 0.95f)
        {
            int w = (int)MathF.Ceiling(cellWidth * scale), h = (int)MathF.Ceiling(cellHeight * scale);
            int columns = maxTextureSize / w;
            int rows = columns == 0 ? 0 : (CellCount + columns - 1) / columns;
            if (columns > 0 && rows * h <= maxTextureSize)
            {
                Scale = scale;
                CellPixelWidth = w;
                CellPixelHeight = h;
                Columns = Math.Min(columns, CellCount);
                rows = (CellCount + Columns - 1) / Columns;
                TextureWidth = Columns * w;
                TextureHeight = rows * h;
                return;
            }
        }
    }

    public Rectangle GetCell(int index) =>
        new(index % Columns * CellPixelWidth, index / Columns * CellPixelHeight, CellPixelWidth, CellPixelHeight);

    public static int FaceCell(int kind) => kind;

    public static int BodyCell(TileLook look) => BodyStart + look switch
    {
        TileLook.Selected => 1,
        TileLook.Hovered => 2,
        _ => 0,
    };

    /// <summary>The outline cell, or null for <see cref="TileLook.None"/> (no outline).</summary>
    public static int? HighlightCell(TileLook look) => look switch
    {
        TileLook.Selected => HighlightStart,
        TileLook.Hinted => HighlightStart + 1,
        TileLook.Hovered => HighlightStart + 2,
        _ => null,
    };
}
