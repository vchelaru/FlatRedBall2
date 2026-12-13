namespace Mahjong.Rendering;

/// <summary>
/// A tile drawn as one solid block: the face at the tile's position, and a slab of the same size behind it,
/// shifted right and down by the tile's depth, which shows as the right and bottom sides.
/// </summary>
public static class TileSilhouette
{
    /// <summary>The face and the slab, (Left, Bottom, Right, Top) with Y up; (x, y) is the face's top-left.</summary>
    public static OutlineRect[] Rects(float x, float y, float faceWidth, float faceHeight, float depth) =>
    [
        new(x, y - faceHeight, x + faceWidth, y),
        new(x + depth, y - depth - faceHeight, x + depth + faceWidth, y - depth),
    ];
}
