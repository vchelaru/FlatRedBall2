using System;
using AnimationEditor.Core.Tokens;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using SvgImage = Avalonia.Svg.Skia.Svg;

namespace AnimationEditor.App.Controls;

/// <summary>
/// The link-icon-plus-chevron button beside an Inspector number field (#2255). It opens the token menu, which the
/// window builds on <see cref="MenuOpening"/>; the icon follows the field's <see cref="TokenFieldStatus"/>: a muted link
/// when unbound, a purple link when bound, an amber warning when the reference is broken.
/// </summary>
public sealed class TokenFieldButton : Button
{
    private const string IconBase = "avares://AnimationEditor.Views/Assets/icons/svg/";
    private readonly SvgImage _icon;
    private readonly SvgImage _chevron;

    /// <summary>The Inspector field this button binds, by its stored property name (<c>RelativeX</c>).</summary>
    public string Property { get; }

    /// <summary>What the icon shows.</summary>
    public TokenFieldStatus Status { get; private set; }

    protected override Type StyleKeyOverride => typeof(Button);

    /// <summary>Raised on a click just before the menu (<see cref="Button.Flyout"/>) opens, so its items can be built first.</summary>
    public event Action? MenuOpening;

    // The flyout's presenter takes its items as it opens; ones added during FlyoutBase.Opening are not shown.
    protected override void OnClick()
    {
        MenuOpening?.Invoke();
        base.OnClick();
    }

    public TokenFieldButton(string name, string property)
    {
        Name = name;
        Property = property;
        _icon = new SvgImage(new Uri(IconBase)) { Width = 12, Height = 12, Path = IconBase + "IconLink.svg" };
        _chevron = new SvgImage(new Uri(IconBase)) { Width = 8, Height = 8, Path = IconBase + "IconChevronDown.svg" };
        Padding = new Thickness(3, 0);
        Margin = new Thickness(2, 0, 0, 0);
        MinHeight = 0;
        VerticalAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 1, VerticalAlignment = VerticalAlignment.Center,
            Children = { _icon, _chevron },
        };
        ToolTip.SetTip(this, "Token");
        ActualThemeVariantChanged += (_, _) => Show(Status, ToolTip.GetTip(this) as string);
        AttachedToVisualTree += (_, _) => Show(Status, ToolTip.GetTip(this) as string);
    }

    /// <summary>Shows <paramref name="status"/>, with <paramref name="tip"/> as the tooltip.</summary>
    public void Show(TokenFieldStatus status, string? tip)
    {
        Status = status;
        _icon.Path = IconBase + (status == TokenFieldStatus.Broken ? "IconWarning.svg" : "IconLink.svg");
        _icon.CurrentColor = ColorOf(status switch
        {
            TokenFieldStatus.Bound => "RefPurple",
            TokenFieldStatus.Broken => "IconWarning",
            _ => "IconInkMuted",
        });
        _chevron.CurrentColor = ColorOf("IconInkMuted");
        ToolTip.SetTip(this, tip ?? "Token");
    }

    private Color ColorOf(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) switch
        {
            true when value is Color color => color,
            true when value is ISolidColorBrush brush => brush.Color,
            _ => Colors.Gray,
        };
}
