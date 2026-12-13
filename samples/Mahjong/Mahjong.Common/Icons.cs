using Gum.Wireframe;
using static Mahjong.ShapeArt;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

public enum HudIcon { Back, Settings, Hint, Undo, Shuffle }

/// <summary>Thin rounded line icons (Lucide style, see <see cref="IconPaths"/>) drawn into a HUD button's <c>IconArt</c> container.</summary>
internal static class Icons
{
    // Share of the IconArt width that Lucide's 24-unit box covers, and its stroke width in those units.
    private const float BoxShare = 0.56f;
    private const float Stroke = 2f;

    public static void Draw(GraphicalUiElement art, HudIcon icon, Color color)
    {
        Clear(art);
        float scale = art.Width * BoxShare / 24;
        float offset = (art.Width - 24 * scale) / 2;
        foreach (var line in IconPaths.Get(icon))
            for (int i = 1; i < line.Count; i++)
                Bar(art, offset + line[i - 1].X * scale, offset + line[i - 1].Y * scale,
                    offset + line[i].X * scale, offset + line[i].Y * scale, Stroke * scale, color);
    }
}
