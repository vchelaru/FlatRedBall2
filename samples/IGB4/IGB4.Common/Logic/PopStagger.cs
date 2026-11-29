using System.Numerics;

namespace IGB4.Logic;

/// <summary>Timing and order for the chain of pops a clear plays.</summary>
public static class PopStagger
{
    /// <summary>
    /// Start delay of each of <paramref name="count"/> pops: the first at 0, then gaps of
    /// <paramref name="firstGap"/>, <paramref name="firstGap"/> × <paramref name="shrink"/>, ×shrink², …
    /// never below <paramref name="minGap"/>, so a big clear speeds up into a rapid chain.
    /// </summary>
    public static float[] Delays(int count, float firstGap, float shrink, float minGap)
    {
        var delays = new float[count];
        float gap = firstGap;
        for (int i = 1; i < count; i++)
        {
            delays[i] = delays[i - 1] + gap;
            gap = System.Math.Max(gap * shrink, minGap);
        }
        return delays;
    }

    /// <summary>Sorts <paramref name="positions"/> nearest-first from <paramref name="impact"/>, returning their original indices.</summary>
    public static int[] OrderFromImpact(IReadOnlyList<Vector2> positions, Vector2 impact)
    {
        var order = Enumerable.Range(0, positions.Count).ToArray();
        Array.Sort(order, (a, b) =>
            Vector2.DistanceSquared(positions[a], impact).CompareTo(Vector2.DistanceSquared(positions[b], impact)));
        return order;
    }
}
