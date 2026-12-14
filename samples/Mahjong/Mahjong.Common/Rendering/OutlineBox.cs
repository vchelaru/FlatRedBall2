namespace Mahjong.Rendering;

/// <summary>An axis-aligned rect, Y up.</summary>
public readonly record struct OutlineRect(float Left, float Bottom, float Right, float Top);

/// <summary>
/// Where a tile's selection outline goes: the largest rectangle of the face that no other tile covers, so the
/// outline never draws over a neighbor. A corner is rounded when it is the face's own corner, square where a
/// neighbor trims that side.
/// </summary>
public readonly record struct OutlineBox(OutlineRect Rect, bool TopLeft, bool TopRight, bool BottomRight, bool BottomLeft)
{
    // Covers that only touch the face, or overlap it by float noise, don't cut it.
    private const float Epsilon = 0.01f;

    /// <returns>The box, or null when the covers hide the whole face.</returns>
    public static OutlineBox? Fit(OutlineRect face, IEnumerable<OutlineRect> covers)
    {
        var cutting = covers.Where(c => Overlaps(c, face)).ToList();
        var xs = cutting.SelectMany(c => new[] { c.Left, c.Right }).Append(face.Left).Append(face.Right)
            .Where(x => x >= face.Left && x <= face.Right).Distinct().Order().ToArray();
        var ys = cutting.SelectMany(c => new[] { c.Bottom, c.Top }).Append(face.Bottom).Append(face.Top)
            .Where(y => y >= face.Bottom && y <= face.Top).Distinct().Order().ToArray();

        OutlineRect? best = null;
        float bestArea = 0;
        for (int l = 0; l < xs.Length; l++)
            for (int r = l + 1; r < xs.Length; r++)
                for (int b = 0; b < ys.Length; b++)
                    for (int t = b + 1; t < ys.Length; t++)
                    {
                        var rect = new OutlineRect(xs[l], ys[b], xs[r], ys[t]);
                        float area = (rect.Right - rect.Left) * (rect.Top - rect.Bottom);
                        if (area > bestArea && !cutting.Any(c => Overlaps(c, rect)))
                            (best, bestArea) = (rect, area);
                    }
        if (best is not { } box) return null;

        bool At(float a, float b) => MathF.Abs(a - b) <= Epsilon;
        return new OutlineBox(box,
            TopLeft: At(box.Left, face.Left) && At(box.Top, face.Top),
            TopRight: At(box.Right, face.Right) && At(box.Top, face.Top),
            BottomRight: At(box.Right, face.Right) && At(box.Bottom, face.Bottom),
            BottomLeft: At(box.Left, face.Left) && At(box.Bottom, face.Bottom));
    }

    private static bool Overlaps(OutlineRect a, OutlineRect b) =>
        a.Left < b.Right - Epsilon && a.Right > b.Left + Epsilon && a.Bottom < b.Top - Epsilon && a.Top > b.Bottom + Epsilon;
}
