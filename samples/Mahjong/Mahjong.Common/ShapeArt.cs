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

    /// <summary>
    /// A container placed at (cx, cy) and rotated by <paramref name="degrees"/> (counter-clockwise); its children
    /// rotate with it, so draw them around (0, 0).
    /// </summary>
    public static ContainerRuntime Pivot(GraphicalUiElement parent, float cx, float cy, float degrees)
    {
        var c = new ContainerRuntime { Width = 0, Height = 0, X = cx, Y = cy, Rotation = degrees };
        c.Parent = parent;
        return c;
    }

    /// <summary>A teardrop: a square with two opposite corners fully rounded, pointed along its diagonal.</summary>
    public static RectangleRuntime Teardrop(GraphicalUiElement parent, float cx, float cy, float size, float degrees, Color color)
    {
        var r = Box(parent, cx, cy, size, size, color, 1);
        r.CustomRadiusTopLeft = size * 0.95f;
        r.CustomRadiusBottomRight = size * 0.95f;
        r.Rotation = degrees;
        return r;
    }

    /// <summary>A round-capped line from (x1, y1) to (x2, y2).</summary>
    public static RectangleRuntime Bar(GraphicalUiElement parent, float x1, float y1, float x2, float y2, float thickness, Color color)
    {
        float dx = x2 - x1, dy = y2 - y1;
        float length = MathF.Sqrt(dx * dx + dy * dy) + thickness;
        var r = Box(parent, (x1 + x2) / 2, (y1 + y2) / 2, length, thickness, color, thickness / 2);
        // Gum rotation is counter-clockwise in degrees with Y down, so negate the screen angle.
        r.Rotation = -MathF.Atan2(dy, dx) * 180 / MathF.PI;
        return r;
    }
}
