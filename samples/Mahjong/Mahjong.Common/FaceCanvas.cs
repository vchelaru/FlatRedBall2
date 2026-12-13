using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

internal enum FaceShapeKind { Disc, Ring, Box, Frame, Glyph }

/// <summary>
/// One shape of a tile face, centered on (<see cref="Cx"/>, <see cref="Cy"/>) in face units (Y down), turned
/// <see cref="Rotation"/> degrees counter-clockwise about its center. <see cref="ShapeArt.Realize"/> makes the Gum element.
/// </summary>
internal sealed class FaceShape
{
    public FaceShapeKind Kind { get; init; }
    public float Cx { get; init; }
    public float Cy { get; init; }
    public float Width { get; init; }
    public float Height { get; init; }
    public Color Color { get; init; }
    /// <summary>Stroke width of a ring or frame.</summary>
    public float Thickness { get; init; }
    public float CornerRadius { get; init; }
    public float? RadiusTopLeft { get; set; }
    public float? RadiusBottomRight { get; set; }
    public float Rotation { get; set; }
    public string Text { get; init; } = "";
    public string Font { get; init; } = "";
    /// <summary>Glyph font size in face units.</summary>
    public int FontSize { get; init; }
    /// <summary>Part of the corner index (chip and label), not the art.</summary>
    public bool IsIndex { get; init; }
}

/// <summary>Collects a face's shapes; <see cref="Offset"/> gives a view that draws shifted into the same list.</summary>
internal sealed class FaceCanvas
{
    private readonly List<FaceShape> _shapes;
    private readonly float _x, _y;
    private readonly bool _index;

    public FaceCanvas() : this([], 0, 0, false) { }

    private FaceCanvas(List<FaceShape> shapes, float x, float y, bool index) => (_shapes, _x, _y, _index) = (shapes, x, y, index);

    public IReadOnlyList<FaceShape> Shapes => _shapes;

    public FaceCanvas Offset(float x, float y) => new(_shapes, _x + x, _y + y, _index);

    /// <summary>A view whose shapes are marked <see cref="FaceShape.IsIndex"/>.</summary>
    public FaceCanvas ForIndex() => new(_shapes, _x, _y, true);

    public FaceShape Add(FaceShapeKind kind, float cx, float cy, float w, float h, Color color,
        float thickness = 0, float radius = 0, string text = "", string font = "", int fontSize = 0)
    {
        var shape = new FaceShape
        {
            Kind = kind, Cx = _x + cx, Cy = _y + cy, Width = w, Height = h, Color = color,
            Thickness = thickness, CornerRadius = radius, Text = text, Font = font, FontSize = fontSize, IsIndex = _index,
        };
        _shapes.Add(shape);
        return shape;
    }
}
