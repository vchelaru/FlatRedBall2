namespace Mahjong.Rendering;

/// <summary>
/// Font settings that rasterize text at the exact pixel size it is drawn at, for text baked into a render target
/// (the tile atlas). Gum's font oversampling does not run there, so the raster is <c>FontSize</c> and the bake scale
/// would resample it. Live text needs none of this: oversampling rasterizes at <c>FontSize</c> times the zoom, and
/// pre-scaling <c>FontSize</c> by the zoom there applies the zoom twice.
/// </summary>
public static class PixelFont
{
    /// <param name="size">Font size in world (Gum) units.</param>
    /// <param name="pixelScale">Pixels per world unit the text is drawn at (the camera zoom).</param>
    /// <returns>
    /// A whole-pixel <c>FontSize</c>, and the <c>FontScale</c> that brings it back to about <paramref name="size"/>
    /// world units, so <c>FontSize * FontScale * pixelScale == FontSize</c> and the glyphs land 1:1.
    /// </returns>
    public static (int FontSize, float FontScale) Exact(float size, float pixelScale)
    {
        int fontSize = Math.Max(1, (int)MathF.Round(size * pixelScale));
        return (fontSize, 1 / pixelScale);
    }
}
