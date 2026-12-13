using Gum.GueDeriving;
using Gum.Wireframe;
using RenderingLibrary.Graphics;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

/// <summary>Small helpers that add Gum shapes to a container, in the container's Y-down units.</summary>
internal static class ShapeArt
{
    public static void Clear(GraphicalUiElement container)
    {
        for (int i = container.Children.Count - 1; i >= 0; i--)
            ((GraphicalUiElement)container.Children[i]).Parent = null;
    }

    public static CircleRuntime Disc(GraphicalUiElement parent, float cx, float cy, float r, Color color)
    {
        var c = new CircleRuntime { Width = r * 2, Height = r * 2, X = cx - r, Y = cy - r, IsFilled = true, FillColor = color, StrokeWidth = 0 };
        c.Parent = parent;
        return c;
    }

    public static CircleRuntime Ring(GraphicalUiElement parent, float cx, float cy, float r, float thickness, Color color)
    {
        var c = new CircleRuntime { Width = r * 2, Height = r * 2, X = cx - r, Y = cy - r, IsFilled = false, StrokeColor = color, StrokeWidth = thickness };
        c.Parent = parent;
        return c;
    }

    public static RectangleRuntime Box(GraphicalUiElement parent, float cx, float cy, float w, float h, Color color, float radius = 0)
    {
        var r = new RectangleRuntime
        {
            Width = w, Height = h, X = cx, Y = cy,
            XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center,
            IsFilled = true, FillColor = color, StrokeWidth = 0, CornerRadius = radius,
        };
        r.Parent = parent;
        return r;
    }

    public static RectangleRuntime Frame(GraphicalUiElement parent, float cx, float cy, float w, float h, float thickness, Color color, float radius = 0)
    {
        var r = Box(parent, cx, cy, w, h, color, radius);
        r.IsFilled = false;
        r.StrokeColor = color;
        r.StrokeWidth = thickness;
        return r;
    }

    /// <summary>Text centered on (cx, cy) in a box of the given size.</summary>
    /// <param name="pixelScale">Pixels per Gum unit the text is drawn at; the font rasterizes at that exact size (<see cref="Rendering.PixelFont"/>).</param>
    public static TextRuntime Glyph(GraphicalUiElement parent, string text, float cx, float cy, float w, float h, string font, int size, Color color, float pixelScale = 1)
    {
        var t = new TextRuntime
        {
            // Gum checks the font against the text on every set: clear the default "Hello World" before the
            // font changes, and set the real text after it.
            Text = "",
            Width = w, Height = h, X = cx, Y = cy,
            XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Font = font, Color = color,
        };
        (t.FontSize, t.FontScale) = Rendering.PixelFont.Exact(size, pixelScale);
        t.Text = text;
        t.Parent = parent;
        return t;
    }

    // The same shapes recorded on a FaceCanvas, so a face's geometry exists without Gum (and can be tested).
    public static FaceShape Disc(FaceCanvas art, float cx, float cy, float r, Color color) =>
        art.Add(FaceShapeKind.Disc, cx, cy, r * 2, r * 2, color);

    public static FaceShape Ring(FaceCanvas art, float cx, float cy, float r, float thickness, Color color) =>
        art.Add(FaceShapeKind.Ring, cx, cy, r * 2, r * 2, color, thickness);

    public static FaceShape Box(FaceCanvas art, float cx, float cy, float w, float h, Color color, float radius = 0) =>
        art.Add(FaceShapeKind.Box, cx, cy, w, h, color, radius: radius);

    public static FaceShape Frame(FaceCanvas art, float cx, float cy, float w, float h, float thickness, Color color, float radius = 0) =>
        art.Add(FaceShapeKind.Frame, cx, cy, w, h, color, thickness, radius);

    /// <summary>Text centered on (cx, cy) in a box of the given size, <paramref name="size"/> face units tall.</summary>
    public static FaceShape Glyph(FaceCanvas art, string text, float cx, float cy, float w, float h, string font, int size, Color color) =>
        art.Add(FaceShapeKind.Glyph, cx, cy, w, h, color, text: text, font: font, fontSize: size);

    public static FaceShape Teardrop(FaceCanvas art, float cx, float cy, float size, float degrees, Color color)
    {
        var r = Box(art, cx, cy, size, size, color, 1);
        r.RadiusTopLeft = size * 0.95f;
        r.RadiusBottomRight = size * 0.95f;
        r.Rotation = degrees;
        return r;
    }

    public static FaceShape Bar(FaceCanvas art, float x1, float y1, float x2, float y2, float thickness, Color color)
    {
        float dx = x2 - x1, dy = y2 - y1;
        var r = Box(art, (x1 + x2) / 2, (y1 + y2) / 2, MathF.Sqrt(dx * dx + dy * dy) + thickness, thickness, color, thickness / 2);
        r.Rotation = -MathF.Atan2(dy, dx) * 180 / MathF.PI;
        return r;
    }

    /// <summary>Adds the Gum element for <paramref name="shape"/> to <paramref name="parent"/>.</summary>
    /// <param name="pixelScale">Pixels per Gum unit glyphs are drawn at (see <see cref="Glyph(GraphicalUiElement, string, float, float, float, float, string, int, Color, float)"/>).</param>
    public static void Realize(GraphicalUiElement parent, FaceShape shape, float pixelScale)
    {
        var (cx, cy, w, h, color) = (shape.Cx, shape.Cy, shape.Width, shape.Height, shape.Color);
        switch (shape.Kind)
        {
            case FaceShapeKind.Disc: Disc(parent, cx, cy, w / 2, color); break;
            case FaceShapeKind.Ring: Ring(parent, cx, cy, w / 2, shape.Thickness, color); break;
            case FaceShapeKind.Glyph: Glyph(parent, shape.Text, cx, cy, w, h, shape.Font, shape.FontSize, color, pixelScale); break;
            default:
                var r = shape.Kind == FaceShapeKind.Frame
                    ? Frame(parent, cx, cy, w, h, shape.Thickness, color, shape.CornerRadius)
                    : Box(parent, cx, cy, w, h, color, shape.CornerRadius);
                r.Rotation = shape.Rotation;
                if (shape.RadiusTopLeft is float tl) r.CustomRadiusTopLeft = tl;
                if (shape.RadiusBottomRight is float br) r.CustomRadiusBottomRight = br;
                break;
        }
    }
}
