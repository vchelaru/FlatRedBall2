using Gum.GueDeriving;
using Gum.Wireframe;
using RenderingLibrary.Graphics;
using static Mahjong.ShapeArt;

namespace Mahjong;

public enum HudIcon { Back, Settings, Hint, Undo, Shuffle }

/// <summary>
/// Lucide icons (ISC, <c>Content/GumProject/Icons/LICENSE</c>) shown inside a HUD button's <c>IconArt</c> container.
/// The SVGs are the source; <see cref="Rendering.IconAtlas"/> renders them once and the buttons show sprites.
/// SvgRuntime has no tint on KNI, so the color is the SVG's own <c>stroke</c>.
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

    /// <summary>The icon's drawn width and height inside an <c>IconArt</c> container of width <paramref name="artWidth"/>.</summary>
    public static float DrawnSize(float artWidth) => artWidth * BoxShare;

    /// <summary>
    /// Shows <paramref name="icon"/> in <paramref name="art"/> as a sprite cut from <paramref name="atlas"/>, the
    /// SVG pre-rendered at screen size. Call again with a rebuilt atlas after a resize.
    /// </summary>
    internal static void Draw(GraphicalUiElement art, HudIcon icon, Rendering.IconAtlas atlas)
    {
        var sprite = art.Children.Count == 1 && art.Children[0] is SpriteRuntime existing ? existing : null;
        if (sprite == null)
        {
            Clear(art);
            sprite = new SpriteRuntime
            {
                TextureAddress = Gum.Managers.TextureAddress.Custom,
                WidthUnits = Gum.DataTypes.DimensionUnitType.Absolute,
                HeightUnits = Gum.DataTypes.DimensionUnitType.Absolute,
            };
            sprite.Parent = art;
        }
        sprite.Texture = atlas.Texture;
        var cell = atlas.GetCell(icon);
        sprite.SourceRectangle = cell;
        sprite.Width = cell.Width / atlas.Scale;
        sprite.Height = cell.Height / atlas.Scale;
        SnapToPixels(art, atlas.Scale);
    }

    /// <summary>
    /// Centers the icon sprite in <paramref name="art"/> with its top-left corner on a whole screen pixel, so the
    /// pre-rendered icon is sampled 1:1. Call every frame: button states move <c>IconArt</c> by fractional pixels.
    /// </summary>
    internal static void SnapToPixels(GraphicalUiElement art, float pixelsPerUnit)
    {
        if (art.Children.Count != 1 || art.Children[0] is not SpriteRuntime sprite) return;
        float left = art.AbsoluteLeft + (art.Width - sprite.Width) / 2;
        float top = art.AbsoluteTop + (art.Height - sprite.Height) / 2;
        sprite.X = MathF.Round(left * pixelsPerUnit) / pixelsPerUnit - art.AbsoluteLeft;
        sprite.Y = MathF.Round(top * pixelsPerUnit) / pixelsPerUnit - art.AbsoluteTop;
    }
}
