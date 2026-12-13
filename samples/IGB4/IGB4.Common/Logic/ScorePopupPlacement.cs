using System.Numerics;

namespace IGB4.Logic;

/// <summary>Where a "+N" score popup sits: over the balls that earned it, rising as it ages.</summary>
/// <remarks>
/// The popup is drawn on the screen overlay, where Gum's zoom is 1, so its font is sized in screen
/// pixels. Gum's oversampling rasterizes at <c>FontSize</c> times zoom and ignores <c>FontScale</c>, so the
/// elastic pop-in animates <c>FontScale</c> over one raster without rebuilding fonts.
/// </remarks>
public static class ScorePopupPlacement
{
    /// <summary>The centroid of the popped balls' world positions.</summary>
    public static Vector2 Anchor(IReadOnlyList<Vector2> popped)
    {
        var sum = Vector2.Zero;
        foreach (var position in popped) sum += position;
        return sum / popped.Count;
    }

    /// <summary>World position at <paramref name="age"/>: the anchor plus a linear rise over the lifetime.</summary>
    public static Vector2 WorldPositionAt(Vector2 anchor, float age, float lifetime, float rise) =>
        anchor + new Vector2(0f, rise * age / lifetime);

    /// <summary>
    /// Font for a popup drawn at <paramref name="popScale"/> of a full size of <paramref name="endFontSize"/> design
    /// units with a <paramref name="outline"/> design-unit outline. The raster is the full size in whole pixels, so at
    /// rest the glyphs land 1:1 (a raster drawn scaled down blurs thin strokes, and at phone sizes the "+" lost its
    /// vertical bar and read as "-"); the pop-in only changes <c>FontScale</c>.
    /// </summary>
    public static PopupFont OverlayFont(float popScale, float endFontSize, float outline, float pixelsPerUnit) =>
        new(FontSize: (int)MathF.Round(endFontSize * pixelsPerUnit),
            FontScale: popScale,
            Outline: (int)MathF.Round(outline * pixelsPerUnit));

    /// <summary>
    /// Moves a point from camera-viewport pixels (<c>Camera.WorldToScreen</c>) to back-buffer pixels,
    /// the overlay's space. The viewport is centered in the back buffer when its aspect is locked.
    /// </summary>
    public static Vector2 ViewportToBackBuffer(Vector2 viewportPoint, int backBufferWidth, int backBufferHeight,
        float viewportWidth, float viewportHeight) =>
        viewportPoint + new Vector2((backBufferWidth - viewportWidth) / 2f, (backBufferHeight - viewportHeight) / 2f);
}

/// <summary>Text settings for a score popup: pixel <c>FontSize</c>, <c>FontScale</c>, and pixel <c>OutlineThickness</c>.</summary>
public readonly record struct PopupFont(int FontSize, float FontScale, int Outline);
