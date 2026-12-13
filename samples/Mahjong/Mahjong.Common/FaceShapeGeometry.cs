namespace Mahjong;

/// <summary>
/// Points along each <see cref="FaceShape"/>'s outline, in face units (Y down), strokes included and spaced at most
/// <c>step</c> apart, so a shape crossing a region always leaves a point inside it. Glyph ink is estimated.
/// </summary>
internal static class FaceShapeGeometry
{
    public static IEnumerable<(float X, float Y)> Points(IEnumerable<FaceShape> shapes, float step)
    {
        foreach (var s in shapes)
        {
            // Gum rotation is counter-clockwise degrees (Y down) about the shape's center.
            float a = s.Rotation * MathF.PI / 180, cos = MathF.Cos(a), sin = MathF.Sin(a);
            var outline = Outline(s);
            for (int i = 0; i < outline.Count; i++)
            {
                var (x1, y1) = outline[i];
                var (x2, y2) = outline[(i + 1) % outline.Count];
                int pieces = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)) / step));
                for (int k = 0; k < pieces; k++)
                {
                    float x = x1 + (x2 - x1) * k / pieces, y = y1 + (y2 - y1) * k / pieces;
                    yield return (s.Cx + x * cos + y * sin, s.Cy - x * sin + y * cos);
                }
            }
        }
    }

    /// <summary>Whether (x, y) is inside a w by h rectangle with corners of <paramref name="radius"/>, shrunk by <paramref name="margin"/>.</summary>
    public static bool InsideRoundedRect(float x, float y, float w, float h, float radius, float margin)
    {
        if (x < margin || y < margin || x > w - margin || y > h - margin) return false;
        float cx = Math.Clamp(x, radius, w - radius), cy = Math.Clamp(y, radius, h - radius);
        float dx = x - cx, dy = y - cy, inner = MathF.Max(0, radius - margin);
        return dx * dx + dy * dy <= inner * inner + 1e-3f;
    }

    public static (float Left, float Top, float Right, float Bottom) Bounds(IEnumerable<(float X, float Y)> points)
    {
        float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
        foreach (var (x, y) in points) (l, t, r, b) = (MathF.Min(l, x), MathF.Min(t, y), MathF.Max(r, x), MathF.Max(b, y));
        return (l, t, r, b);
    }

    // The outline around the shape's center, before rotation, in perimeter order.
    private static List<(float X, float Y)> Outline(FaceShape s)
    {
        if (s.Kind == FaceShapeKind.Glyph)
        {
            // A CJK character's ink fills about 0.9 em square; index letters and figures are 0.75 em tall and up to
            // about 0.65 em wide each. Index glyphs are placed by their measured ink center, off the box center.
            bool cjk = s.Text.Any(c => c > 0x2E80);
            float hw = s.FontSize * (cjk ? 0.45f : 0.33f * s.Text.Length), hh = s.FontSize * (cjk ? 0.45f : 0.375f);
            var (ix, iy) = s.Font == TileFaces.IndexFont ? TileFaces.IndexInk[s.Text] : (0, 0);
            float ox = ix * s.FontSize, oy = iy * s.FontSize;
            return [(ox - hw, oy - hh), (ox + hw, oy - hh), (ox + hw, oy + hh), (ox - hw, oy + hh)];
        }
        float grow = s.Kind is FaceShapeKind.Ring or FaceShapeKind.Frame ? s.Thickness / 2 : 0;
        float halfW = s.Width / 2 + grow, halfH = s.Height / 2 + grow, max = MathF.Min(halfW, halfH);
        float Radius(float? custom) => s.Kind is FaceShapeKind.Disc or FaceShapeKind.Ring ? halfW : MathF.Min(custom ?? s.CornerRadius, max);
        var points = new List<(float, float)>();
        // Corners clockwise from top-left (Y down), each a quarter arc from its incoming to its outgoing edge.
        foreach (var (sx, sy, radius, start) in new[]
        {
            (-1f, -1f, Radius(s.RadiusTopLeft), 180f), (1f, -1f, Radius(null), 270f),
            (1f, 1f, Radius(s.RadiusBottomRight), 0f), (-1f, 1f, Radius(null), 90f),
        })
        {
            float cx = sx * (halfW - radius), cy = sy * (halfH - radius);
            for (int i = 0; i <= 4; i++)
            {
                float t = (start + i * 22.5f) * MathF.PI / 180;
                points.Add((cx + MathF.Cos(t) * radius, cy + MathF.Sin(t) * radius));
            }
        }
        return points;
    }
}
