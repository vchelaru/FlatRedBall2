using System.Numerics;

namespace IGB4.Logic;

/// <summary>Where a "+N" score popup sits: over the balls that earned it, rising as it ages.</summary>
public static class ScorePopupPlacement
{
    /// <summary>The centroid of the popped balls' world positions.</summary>
    public static Vector2 Anchor(IReadOnlyList<Vector2> popped)
    {
        var sum = Vector2.Zero;
        foreach (var position in popped) sum += position;
        return sum / popped.Count;
    }

    /// <summary>World position at <paramref name="age"/>: the anchor plus a linear rise over the lifetime.</summary>
    public static Vector2 WorldPositionAt(Vector2 anchor, float age, float lifetime, float rise) =>
        anchor + new Vector2(0f, rise * age / lifetime);
}
