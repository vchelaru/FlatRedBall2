namespace Mahjong.Rendering;

/// <summary>An axis-aligned rect, Y up.</summary>
public readonly record struct OutlineRect(float Left, float Bottom, float Right, float Top);

/// <summary>Which side of an edge the visible region lies on.</summary>
public enum OutlineSide { Up, Down, Left, Right }

/// <summary>A horizontal or vertical outline edge, with X1 &lt;= X2 and Y1 &lt;= Y2.</summary>
public readonly record struct OutlineEdge(float X1, float Y1, float X2, float Y2, OutlineSide Inside)
{
    public bool IsHorizontal => Y1 == Y2;
}

/// <summary>
/// The outline of the part of a tile that other tiles don't cover: the tile rect minus every cover rect,
/// traced as maximal horizontal and vertical edges. Where a cover overlaps, the outline turns along its edge.
/// </summary>
public static class VisibleOutline
{
    public static List<OutlineEdge> Trace(OutlineRect tile, IEnumerable<OutlineRect> covers)
    {
        var cover = covers.Where(c => c.Left < tile.Right && c.Right > tile.Left && c.Bottom < tile.Top && c.Top > tile.Bottom).ToList();
        var xs = Cuts(tile.Left, tile.Right, cover.SelectMany(c => new[] { c.Left, c.Right }));
        var ys = Cuts(tile.Bottom, tile.Top, cover.SelectMany(c => new[] { c.Bottom, c.Top }));

        // A grid cell is visible when no cover contains its center.
        int nx = xs.Count - 1, ny = ys.Count - 1;
        var visible = new bool[nx, ny];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
            {
                float cx = (xs[i] + xs[i + 1]) / 2, cy = (ys[j] + ys[j + 1]) / 2;
                visible[i, j] = !cover.Any(c => cx > c.Left && cx < c.Right && cy > c.Bottom && cy < c.Top);
            }
        bool At(int i, int j) => i >= 0 && i < nx && j >= 0 && j < ny && visible[i, j];

        var edges = new List<OutlineEdge>();
        // Vertical edges on each x cut, merged along y while the visible side stays the same.
        for (int k = 0; k <= nx; k++)
        {
            OutlineSide? run = null;
            float start = 0;
            for (int j = 0; j <= ny; j++)
            {
                OutlineSide? side = j == ny || At(k - 1, j) == At(k, j) ? null : At(k, j) ? OutlineSide.Right : OutlineSide.Left;
                if (side == run) continue;
                if (run != null) edges.Add(new OutlineEdge(xs[k], start, xs[k], ys[j], run.Value));
                run = side;
                if (j < ny) start = ys[j];
            }
        }
        // Horizontal edges on each y cut, merged along x.
        for (int k = 0; k <= ny; k++)
        {
            OutlineSide? run = null;
            float start = 0;
            for (int i = 0; i <= nx; i++)
            {
                OutlineSide? side = i == nx || At(i, k - 1) == At(i, k) ? null : At(i, k) ? OutlineSide.Up : OutlineSide.Down;
                if (side == run) continue;
                if (run != null) edges.Add(new OutlineEdge(start, ys[k], xs[i], ys[k], run.Value));
                run = side;
                if (i < nx) start = xs[i];
            }
        }
        return edges;
    }

    private static List<float> Cuts(float min, float max, IEnumerable<float> inner) =>
        inner.Where(v => v > min && v < max).Append(min).Append(max).Distinct().Order().ToList();
}
