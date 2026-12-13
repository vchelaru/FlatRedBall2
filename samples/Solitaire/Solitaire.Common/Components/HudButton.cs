using Gum.Converters;
using Gum.DataTypes;
using Gum.DataTypes.Variables;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;

namespace Solitaire.Components;

/// <summary>
/// The HUD's icon-and-label pill button: translucent dark felt with a cream outline, label and icon,
/// so it reads as part of the table. Size it with <see cref="SetSize"/>.
/// </summary>
public class HudButton : Button
{
    private static readonly Color Cream = new(243, 235, 211);
    private static readonly Color Felt = new(10, 61, 36);
    private static readonly Color FeltHover = new(18, 92, 55);
    private static readonly Color FeltPushed = new(5, 36, 21);

    private readonly Parts _parts;

    /// <param name="iconFile">An SVG under Content, drawn in its own colors (Apos.Shapes can't tint it).</param>
    public HudButton(string iconFile) : this(BuildVisual(iconFile)) { }

    private HudButton((ContainerRuntime Visual, Parts Parts) built) : base(built.Visual)
    {
        _parts = built.Parts;
    }

    /// <summary>The icon's SVG path under Content. Re-parses the file on every assignment.</summary>
    public string IconFile
    {
        get => _parts.Icon.SourceFile;
        set => _parts.Icon.SourceFile = value;
    }

    /// <summary>Sets the pill's size, its fully rounded ends, and the icon and label sizes that go with it.</summary>
    public void SetSize(float width, float height, int fontSize)
    {
        Visual.Width = width;
        Visual.Height = height;
        _parts.Shadow.CornerRadius = _parts.Background.CornerRadius = height / 2f;
        float iconSize = height * 0.42f;
        _parts.Icon.Width = _parts.Icon.Height = iconSize;
        _parts.Label.X = iconSize * 0.4f;
        // FontSize re-resolves the font on every assignment, so only write a change.
        if (_parts.Label.FontSize != fontSize) _parts.Label.FontSize = fontSize;
    }

    private sealed record Parts(RectangleRuntime Shadow, RectangleRuntime Background, SvgRuntime Icon, TextRuntime Label);

    // Built before the Button base constructor runs, which looks up TextInstance and the state category.
    private static (ContainerRuntime, Parts) BuildVisual(string iconFile)
    {
        var visual = new ContainerRuntime
        {
            HasEvents = true,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.Absolute,
        };

        // An offset copy under the pill stands in for a drop shadow.
        var shadow = FilledRect(new Color(0, 0, 0, 70));
        shadow.Y = 3;
        visual.AddChild(shadow);

        var background = FilledRect(Felt);
        background.StrokeWidth = 2;
        visual.AddChild(background);

        var content = new ContainerRuntime
        {
            ChildrenLayout = ChildrenLayout.LeftToRightStack,
            WidthUnits = DimensionUnitType.RelativeToChildren,
            HeightUnits = DimensionUnitType.RelativeToParent,
            Width = 0,
            Height = 0,
            XUnits = GeneralUnitType.PixelsFromMiddle,
            XOrigin = HorizontalAlignment.Center,
        };
        visual.AddChild(content);

        var icon = new SvgRuntime { SourceFile = iconFile };
        icon.WidthUnits = DimensionUnitType.Absolute;
        icon.HeightUnits = DimensionUnitType.Absolute;
        icon.YUnits = GeneralUnitType.PixelsFromMiddle;
        icon.YOrigin = VerticalAlignment.Center;
        content.AddChild(icon);

        var label = new TextRuntime
        {
            Name = "TextInstance",
            Font = "Fonts/LiberationSans-Regular.ttf",
            IsBold = true,
            Color = Cream,
            WidthUnits = DimensionUnitType.RelativeToChildren,
            HeightUnits = DimensionUnitType.RelativeToParent,
            Width = 0,
            Height = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.AddChild(label);

        var category = new StateSaveCategory { Name = ButtonCategoryName };
        visual.AddCategory(category);
        void State(string name, Color fill, int fillAlpha, int outlineAlpha) => category.States.Add(new StateSave
        {
            Name = name,
            Apply = () =>
            {
                background.FillColor = new Color(fill.R, fill.G, fill.B, fillAlpha);
                background.StrokeColor = new Color(Cream.R, Cream.G, Cream.B, outlineAlpha);
            },
        });
        State("Enabled", Felt, 190, 110);
        State("Focused", Felt, 190, 110);
        State("Highlighted", FeltHover, 225, 220);
        State("HighlightedFocused", FeltHover, 225, 220);
        State("Pushed", FeltPushed, 240, 220);
        State("Disabled", Felt, 110, 60);
        State("DisabledFocused", Felt, 110, 60);

        return (visual, new Parts(shadow, background, icon, label));
    }

    private static RectangleRuntime FilledRect(Color fill) => new()
    {
        IsFilled = true,
        FillColor = fill,
        StrokeWidth = 0,
        WidthUnits = DimensionUnitType.RelativeToParent,
        HeightUnits = DimensionUnitType.RelativeToParent,
        Width = 0,
        Height = 0,
    };
}
