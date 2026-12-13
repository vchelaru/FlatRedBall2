using System.Numerics;

namespace Mahjong;

/// <summary>
/// HUD icon outlines as polylines in Lucide's 24x24 box (Y down), traced from Lucide's published SVG
/// paths (lucide.dev, ISC license): arrow-left, settings, lightbulb, undo-2, shuffle.
/// </summary>
public static class IconPaths
{
    public static IReadOnlyList<IReadOnlyList<Vector2>> Get(HudIcon icon) => icon switch
    {
        HudIcon.Back =>
        [
            Line(12, 19, 5, 12, 12, 5),
            Line(19, 12, 5, 12),
        ],
        HudIcon.Settings => [Gear(), Circle(12, 12, 3)],
        HudIcon.Hint =>
        [
            new PathBuilder(15, 14).Cubic(15.2f, 13, 15.7f, 12.3f, 16.5f, 11.5f).Cubic(17.5f, 10.6f, 18, 9.3f, 18, 8)
                .Arc(6, 0, 6, 8).Cubic(6, 9, 6.2f, 10.2f, 7.5f, 11.5f).Cubic(8.2f, 12.2f, 8.8f, 13, 9, 14).Points,
            Line(9, 18, 15, 18),
            Line(10, 22, 14, 22),
        ],
        HudIcon.Undo =>
        [
            Line(9, 14, 4, 9, 9, 4),
            new PathBuilder(4, 9).To(14.5f, 9).Arc(5.5f, 1, 20, 14.5f).Arc(5.5f, 1, 14.5f, 20).To(11, 20).Points,
        ],
        HudIcon.Shuffle =>
        [
            Line(18, 14, 22, 18, 18, 22),
            Line(18, 2, 22, 6, 18, 10),
            new PathBuilder(2, 18).To(3.973f, 18).Arc(4, 0, 7.273f, 16.3f).To(12.727f, 7.7f).Arc(4, 1, 16.027f, 6).To(22, 6).Points,
            new PathBuilder(2, 6).To(3.972f, 6).Arc(4, 1, 7.572f, 8.2f).Points,
            new PathBuilder(22, 18).To(15.959f, 18).Arc(4, 1, 12.659f, 16.2f).To(12.3f, 15.75f).Points,
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(icon)),
    };

    private static List<Vector2> Line(params float[] xy)
    {
        var points = new List<Vector2>();
        for (int i = 0; i < xy.Length; i += 2) points.Add(new Vector2(xy[i], xy[i + 1]));
        return points;
    }

    private static List<Vector2> Circle(float cx, float cy, float r)
    {
        var b = new PathBuilder(cx, cy - r);
        return b.Arc(r, 1, cx, cy + r).Arc(r, 1, cx, cy - r).Points;
    }

    // Lucide's settings gear: six teeth, every corner a radius-2.34 arc, alternating outward (sweep 1)
    // and inward (sweep 0).
    private static List<Vector2> Gear()
    {
        float[] xy =
        [
            14.33f, 4.136f, 17.649f, 6.051f, 19.979f, 10.084f, 19.979f, 13.915f, 17.649f, 17.948f, 14.33f, 19.863f,
            9.671f, 19.863f, 6.351f, 17.948f, 4.021f, 13.915f, 4.021f, 10.084f, 6.35f, 6.051f, 9.671f, 4.136f,
        ];
        var b = new PathBuilder(9.671f, 4.136f);
        for (int i = 0; i < xy.Length; i += 2) b.Arc(2.34f, i % 4 == 0 ? 1 : 0, xy[i], xy[i + 1]);
        return b.Points;
    }
}

/// <summary>Builds a polyline from SVG-style segments in a Y-down box. Curves are sampled into points.</summary>
public sealed class PathBuilder
{
    private const int Samples = 10;

    public PathBuilder(float x, float y) => Points.Add(new Vector2(x, y));

    public List<Vector2> Points { get; } = [];

    private Vector2 Last => Points[^1];

    public PathBuilder To(float x, float y)
    {
        Points.Add(new Vector2(x, y));
        return this;
    }

    public PathBuilder Cubic(float c1x, float c1y, float c2x, float c2y, float x, float y)
    {
        Vector2 p0 = Last, c1 = new(c1x, c1y), c2 = new(c2x, c2y), p3 = new(x, y);
        for (int i = 1; i <= Samples; i++)
        {
            float t = i / (float)Samples, u = 1 - t;
            Points.Add(u * u * u * p0 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * p3);
        }
        return this;
    }

    /// <summary>SVG <c>A r r 0 0 sweep x y</c>: the shorter circular arc. Sweep 1 turns clockwise on screen.</summary>
    public PathBuilder Arc(float r, int sweep, float x, float y)
    {
        Vector2 a = Last, b = new(x, y), mid = (a + b) / 2, half = (b - a) / 2;
        float h = MathF.Sqrt(MathF.Max(0, r * r - half.LengthSquared()));
        var normal = Vector2.Normalize(new Vector2(-half.Y, half.X));
        foreach (var center in new[] { mid + normal * h, mid - normal * h })
        {
            float a0 = MathF.Atan2(a.Y - center.Y, a.X - center.X);
            float delta = MathF.Atan2(b.Y - center.Y, b.X - center.X) - a0;
            // Y down: increasing angle is clockwise on screen, which is SVG sweep 1.
            if (sweep == 1) { while (delta <= 0) delta += 2 * MathF.PI; }
            else { while (delta >= 0) delta -= 2 * MathF.PI; }
            if (MathF.Abs(delta) > MathF.PI + 0.001f) continue;
            for (int i = 1; i < Samples; i++)
            {
                float angle = a0 + delta * i / Samples;
                Points.Add(center + r * new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            }
            Points.Add(b);
            return this;
        }
        throw new InvalidOperationException("No arc of that radius joins the points.");
    }
}
