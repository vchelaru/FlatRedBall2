using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileFacesBoundsTests
{
    // TileGum's face corner radius, in the same world units as the tile.
    private const float CornerRadius = 11;
    // Every face's art stays this far inside the face's rounded outline, as a fraction of the face width.
    private const float InnerMargin = 0.06f;

    // The shipped levels' tile widths (Turtle 44, Crab and Spider 47, Ziggurat and Fortress 55); the face is the
    // tile (height 1.12 x width) minus the 0.12 x width layer lift each way.
    public static TheoryData<int, float> KindsAndSizes()
    {
        var data = new TheoryData<int, float>();
        foreach (float tileWidth in (float[])[44, 47, 55])
            for (int kind = 0; kind < TileKinds.Count; kind++) data.Add(kind, tileWidth);
        return data;
    }

    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void Shapes_EveryKind_StayInsideTheRoundedFaceMargin(int kind, float tileWidth)
    {
        float w = tileWidth * 0.88f, h = tileWidth * 1.12f - tileWidth * 0.12f, margin = InnerMargin * w;

        var outside = Points(TileFaces.Shapes(kind, w, h, CornerRadius))
            .Where(p => !InsideInsetFace(p.X, p.Y, w, h, margin))
            .Select(p => $"({p.X:F1}, {p.Y:F1})")
            .ToList();

        outside.ShouldBeEmpty($"kind {kind} on a {w:F0}x{h:F0} face");
    }

    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void Shapes_EveryKind_ArtStaysClearOfTheIndex(int kind, float tileWidth)
    {
        float w = tileWidth * 0.88f, h = tileWidth * 1.12f - tileWidth * 0.12f;
        var shapes = TileFaces.Shapes(kind, w, h, CornerRadius);
        var index = Points(shapes.Where(s => s.IsIndex)).ToList();
        float left = index.Min(p => p.X), top = index.Min(p => p.Y), right = index.Max(p => p.X), bottom = index.Max(p => p.Y);

        var overlapping = Points(shapes.Where(s => !s.IsIndex))
            .Where(p => p.X > left && p.X < right && p.Y > top && p.Y < bottom)
            .Select(p => $"({p.X:F1}, {p.Y:F1})")
            .ToList();

        overlapping.ShouldBeEmpty($"kind {kind} on a {w:F0}x{h:F0} face, index box ({left:F1}, {top:F1})-({right:F1}, {bottom:F1})");
    }

    // Whether (x, y) lies inside the face's rounded rectangle shrunk by `margin` on every side.
    private static bool InsideInsetFace(float x, float y, float w, float h, float margin)
    {
        if (x < margin || y < margin || x > w - margin || y > h - margin) return false;
        float cx = Math.Clamp(x, CornerRadius, w - CornerRadius), cy = Math.Clamp(y, CornerRadius, h - CornerRadius);
        float dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= MathF.Pow(MathF.Max(0, CornerRadius - margin), 2) + 1e-3f;
    }

    // Outline points of every shape (Y down), strokes included. Gum rotation is counter-clockwise degrees about the center.
    private static IEnumerable<(float X, float Y)> Points(IEnumerable<FaceShape> shapes)
    {
        foreach (var s in shapes)
            foreach (var (x, y) in Outline(s))
            {
                float a = s.Rotation * MathF.PI / 180, cos = MathF.Cos(a), sin = MathF.Sin(a);
                yield return (s.Cx + x * cos + y * sin, s.Cy - x * sin + y * cos);
            }
    }

    // Outline points around the shape's center, before rotation.
    private static IEnumerable<(float X, float Y)> Outline(FaceShape s)
    {
        if (s.Kind == FaceShapeKind.Glyph)
        {
            // Glyph ink, centered on the shape: a CJK character fills about 0.9 em square; index letters and figures
            // are 0.75 em tall and at most about 0.65 em wide each.
            bool cjk = s.Text.Any(c => c > 0x2E80);
            float hw = s.FontSize * (cjk ? 0.45f : 0.33f * s.Text.Length), hh = s.FontSize * (cjk ? 0.45f : 0.375f);
            // Index glyphs are placed by their measured ink center, which sits off the text box's center.
            var (ix, iy) = s.Font == TileFaces.IndexFont ? TileFaces.IndexInk[s.Text] : (0, 0);
            float ox = ix * s.FontSize, oy = iy * s.FontSize;
            return [(ox - hw, oy - hh), (ox + hw, oy - hh), (ox - hw, oy + hh), (ox + hw, oy + hh)];
        }
        float grow = s.Kind is FaceShapeKind.Ring or FaceShapeKind.Frame ? s.Thickness / 2 : 0;
        float halfW = s.Width / 2 + grow, halfH = s.Height / 2 + grow, max = MathF.Min(halfW, halfH);
        if (s.Kind is FaceShapeKind.Disc or FaceShapeKind.Ring)
            return Arc(halfW, halfH, halfW, -1, -1).Concat(Arc(halfW, halfH, halfW, 1, 1)).Concat(Arc(halfW, halfH, halfW, -1, 1)).Concat(Arc(halfW, halfH, halfW, 1, -1));
        float Radius(float? custom) => MathF.Min(custom ?? s.CornerRadius, max);
        return Arc(halfW, halfH, Radius(s.RadiusTopLeft), -1, -1)
            .Concat(Arc(halfW, halfH, Radius(null), 1, -1))
            .Concat(Arc(halfW, halfH, Radius(null), -1, 1))
            .Concat(Arc(halfW, halfH, Radius(s.RadiusBottomRight), 1, 1));
    }

    // A rounded corner's quarter arc of the given radius, in the (sx, sy) quadrant.
    private static IEnumerable<(float X, float Y)> Arc(float halfW, float halfH, float radius, float sx, float sy)
    {
        for (int i = 0; i <= 8; i++)
        {
            float a = i * MathF.PI / 16;
            yield return (sx * (halfW - radius + MathF.Cos(a) * radius), sy * (halfH - radius + MathF.Sin(a) * radius));
        }
    }
}
