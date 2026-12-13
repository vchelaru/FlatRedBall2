namespace Mahjong.Rendering;

/// <summary>
/// Orientation-dependent layout. The window's short side is always 720 world units (see <c>Game1</c>), so the
/// HUD keeps its size; portrait puts the buttons in a bottom band, landscape in a column on the right.
/// </summary>
public static class ScreenLayout
{
    public static bool IsLandscape(int width, int height) => width > height;

    public static HudInsets Insets(bool landscape, HudInsets portrait, HudInsets landscapeInsets) =>
        landscape ? landscapeInsets : portrait;

    /// <summary>
    /// The zoom a level opens at: fitted when fitted tiles are already <paramref name="readableTilePoints"/> wide,
    /// otherwise zoomed in until tiles are <paramref name="startTilePoints"/> wide.
    /// </summary>
    public static float StartZoom(float fitZoom, float fitTilePoints, float readableTilePoints, float startTilePoints) =>
        fitTilePoints >= readableTilePoints ? fitZoom : fitZoom * startTilePoints / fitTilePoints;
}
