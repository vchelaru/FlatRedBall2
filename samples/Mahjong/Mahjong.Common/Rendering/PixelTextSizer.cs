using System.Runtime.CompilerServices;
using Gum.GueDeriving;
using Gum.Wireframe;

namespace Mahjong.Rendering;

/// <summary>
/// Keeps every text under a Gum root rasterized at the exact pixel size it is drawn at (<see cref="PixelFont"/>),
/// re-sizing the fonts whenever the camera zoom changes. Gum's own font oversampling only rasterizes larger than
/// <c>FontSize</c>, never smaller, so below the 720x1280 design size text is drawn from a too-big raster scaled
/// down, which leaves ragged, broken strokes.
/// </summary>
public sealed class PixelTextSizer
{
    private readonly GraphicalUiElement[] _roots;
    // Each text's designed size in Gum units (FontSize * FontScale when first seen).
    private readonly ConditionalWeakTable<TextRuntime, StrongBox<float>> _designSize = new();
    private float _zoom;

    public PixelTextSizer(params GraphicalUiElement[] roots) => _roots = roots;

    /// <summary>Call every frame; only walks the tree when <paramref name="zoom"/> changed.</summary>
    public void Update(float zoom)
    {
        if (zoom == _zoom || zoom <= 0) return;
        _zoom = zoom;
        foreach (var root in _roots) Apply(root);
    }

    private void Apply(GraphicalUiElement element)
    {
        if (element is TextRuntime text)
        {
            float size = _designSize.GetValue(text, t => new StrongBox<float>(t.FontSize * t.FontScale)).Value;
            (text.FontSize, text.FontScale) = PixelFont.Exact(size, _zoom);
        }
        foreach (var child in element.Children.OfType<GraphicalUiElement>()) Apply(child);
    }
}
