namespace Solitaire.Components.Controls;

partial class HudButton
{
    /// <summary>
    /// Resizes the pill for the current layout: fully rounded ends, and an icon and label scaled to
    /// the height. Colors and hover/pressed looks are Gum states on the component.
    /// </summary>
    public void SetSize(float width, float height, int fontSize)
    {
        Visual.Width = width;
        Visual.Height = height;
        Shadow.CornerRadius = Background.CornerRadius = height / 2f;
        float iconSize = height * 0.42f;
        Icon.Width = Icon.Height = iconSize;
        TextInstance.X = iconSize * 0.4f;
        // FontSize re-resolves the font on every assignment, so only write a change.
        if (TextInstance.FontSize != fontSize) TextInstance.FontSize = fontSize;
    }
}
