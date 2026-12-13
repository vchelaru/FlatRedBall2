using Gum.GueDeriving;
using Gum.Wireframe;
using RenderingLibrary.Graphics;
using static Mahjong.ShapeArt;

namespace Mahjong;

public enum HudIcon { Back, Settings, Hint, Undo, Shuffle }

/// <summary>
/// Lucide icons (ISC, <c>Content/GumProject/Icons/LICENSE</c>) shown by an <see cref="SvgRuntime"/> inside a HUD
/// button's <c>IconArt</c> container. SvgRuntime has no tint on KNI, so the color is the SVG's own <c>stroke</c>.
/// </summary>
public static class Icons
{
    /// <summary>The stroke color written into every icon SVG.</summary>
    public const string Green = "#3D6B4F";

    // Share of the IconArt width the icon's 24-unit box covers.
    private const float BoxShare = 0.56f;

    /// <summary>The icon's SVG, relative to the Gum project folder.</summary>
    public static string SourceFile(HudIcon icon) => icon switch
    {
        HudIcon.Back => "Icons/arrow-left.svg",
        HudIcon.Settings => "Icons/settings.svg",
        HudIcon.Hint => "Icons/lightbulb.svg",
        HudIcon.Undo => "Icons/undo-2.svg",
        HudIcon.Shuffle => "Icons/shuffle.svg",
        _ => throw new ArgumentOutOfRangeException(nameof(icon)),
    };

    public static void Draw(GraphicalUiElement art, HudIcon icon)
    {
        Clear(art);
        float size = art.Width * BoxShare;
        var svg = new SvgRuntime
        {
            SourceFile = SourceFile(icon),
            Width = size,
            // SvgRuntime defaults HeightUnits to MaintainFileAspectRatio, where Height is a percentage.
            HeightUnits = Gum.DataTypes.DimensionUnitType.Absolute,
            Height = size,
            X = art.Width / 2,
            Y = art.Height / 2,
            XOrigin = HorizontalAlignment.Center,
            YOrigin = VerticalAlignment.Center,
        };
        svg.Parent = art;
    }
}
