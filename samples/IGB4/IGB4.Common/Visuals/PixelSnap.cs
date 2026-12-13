namespace IGB4.Visuals;

/// <summary>
/// One-axis pixel snapping, for sprites that should be crisp horizontally but move smoothly
/// vertically. The engine's <c>Camera.SnappedSprites</c> snaps both axes.
/// </summary>
public static class PixelSnap
{
    /// <summary>
    /// Screen-pixel offset to add to a sprite centered at <paramref name="centerPixels"/> so its left
    /// edge lands on a whole pixel. Ties round up, as the engine's snapping does.
    /// </summary>
    public static float LeftEdgeOffset(float centerPixels, float halfWidthPixels) =>
        MathF.Floor(centerPixels - halfWidthPixels + 0.5f) - (centerPixels - halfWidthPixels);
}
