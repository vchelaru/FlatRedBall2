namespace Solitaire.Board;

/// <summary>An axis-aligned rectangle in world space (Y+ up).</summary>
public readonly record struct WorldRect(float Left, float Bottom, float Right, float Top)
{
    public float CenterX => (Left + Right) / 2f;
    public float CenterY => (Bottom + Top) / 2f;

    public float OverlapArea(WorldRect other)
    {
        float w = MathF.Min(Right, other.Right) - MathF.Max(Left, other.Left);
        float h = MathF.Min(Top, other.Top) - MathF.Max(Bottom, other.Bottom);
        return w > 0 && h > 0 ? w * h : 0;
    }
}

/// <summary>
/// Chooses where a dropped card lands. Callers pass only legal targets, each with a generous drop
/// zone; zones may overlap, and the dragged card's rectangle decides between them.
/// </summary>
public static class DropTargetPicker
{
    /// <summary>
    /// Returns the target whose zone overlaps <paramref name="dragged"/> the most, breaking ties by
    /// the nearest zone center. Null when no zone overlaps.
    /// </summary>
    public static T? Pick<T>(WorldRect dragged, IEnumerable<(T Target, WorldRect Zone)> candidates) where T : class
    {
        T? best = null;
        float bestArea = 0;
        float bestDistanceSquared = float.PositiveInfinity;
        foreach (var (target, zone) in candidates)
        {
            float area = zone.OverlapArea(dragged);
            if (area <= 0) continue;
            float dx = zone.CenterX - dragged.CenterX;
            float dy = zone.CenterY - dragged.CenterY;
            float distanceSquared = dx * dx + dy * dy;
            if (area > bestArea || (area == bestArea && distanceSquared < bestDistanceSquared))
            {
                best = target;
                bestArea = area;
                bestDistanceSquared = distanceSquared;
            }
        }
        return best;
    }
}
