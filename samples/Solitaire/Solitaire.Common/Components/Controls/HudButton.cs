namespace Solitaire.Components.Controls;

partial class HudButton
{
    /// <summary>
    /// Resizes the button for the current layout: fully rounded ends, and an icon and label scaled to
    /// the height. Without a caption it is a round icon button. Colors and hover/pressed looks are
    /// Gum states on the component.
    /// </summary>
    public void SetSize(float width, float height, int fontSize, bool showsCaption)
    {
        Visual.Width = width;
        Visual.Height = height;
        Shadow.CornerRadius = Background.CornerRadius = height / 2f;
        float iconSize = height * (showsCaption ? 0.42f : 0.5f);
        Icon.Width = Icon.Height = iconSize;
        TextInstance.Visible = showsCaption;
        TextInstance.X = iconSize * 0.4f;
        // FontSize re-resolves the font on every assignment, so only write a change.
        if (TextInstance.FontSize != fontSize) TextInstance.FontSize = fontSize;
    }
}
