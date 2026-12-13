using FlatRedBall2.Math;

namespace IGB4.Logic;

/// <summary>Trick-shot labels a scoring shot earned, shown under its "+N" popup.</summary>
[Flags]
public enum ShotTags
{
    None = 0,
    Bank = 1,
    Split = 2,
    Combo = 4,
}

/// <summary>The trick-shot rules: what a shot's facts multiply its points by, and which tags it shows.</summary>
public readonly record struct ShotBonus(int Factor, ShotTags Tags)
{
    /// <summary>A combo is announced once the streak passes this many matching shots in a row.</summary>
    public const int ComboThreshold = 3;

    /// <param name="bank">The shot bounced off a side wall before it landed. Doubles the points.</param>
    /// <param name="split">See <see cref="IsSplit"/>. Doubles the points, stacking with bank.</param>
    /// <param name="combo">Matching shots in a row, this one included. Announced only; the streak multiplier already rewards it.</param>
    public static ShotBonus Evaluate(bool bank, bool split, int combo)
    {
        int factor = 1;
        var tags = ShotTags.None;
        if (bank)
        {
            factor *= 2;
            tags |= ShotTags.Bank;
        }
        if (split)
        {
            factor *= 2;
            tags |= ShotTags.Split;
        }
        if (combo > ComboThreshold) tags |= ShotTags.Combo;
        return new ShotBonus(factor, tags);
    }

    /// <summary>The lines shown under the "+N" popup, one per tag, top to bottom; empty for no tags.</summary>
    public static string Label(ShotTags tags, int combo)
    {
        var lines = new List<string>(3);
        if (tags.HasFlag(ShotTags.Bank)) lines.Add("BANK");
        if (tags.HasFlag(ShotTags.Split)) lines.Add("SPLIT");
        if (tags.HasFlag(ShotTags.Combo)) lines.Add($"COMBO x{combo}");
        return string.Join("\n", lines);
    }

    /// <summary>
    /// True when the landing ball joined two same-color groups that were apart before it landed, one
    /// touching it from the left and one from the right. In this grid's axial coordinates a cell's
    /// horizontal position is proportional to <c>2Q + R</c>, so every neighbor is strictly left or right.
    /// </summary>
    /// <param name="matched">The removed same-color group, the landing cell included.</param>
    public static bool IsSplit(HexCoordinate landed, IReadOnlyCollection<HexCoordinate> matched)
    {
        var rest = new HashSet<HexCoordinate>(matched);
        rest.Remove(landed);

        // Label each group of the rest that touches the landing ball, then see which sides each group touches it from.
        var groupOf = new Dictionary<HexCoordinate, int>();
        int landedX = 2 * landed.Q + landed.R;
        int leftGroups = 0, rightGroups = 0, nextGroup = 0;
        foreach (var neighbor in landed.GetNeighbors())
        {
            if (!rest.Contains(neighbor)) continue;
            if (!groupOf.TryGetValue(neighbor, out int group))
            {
                group = nextGroup++;
                Fill(neighbor, group, rest, groupOf);
            }
            if (2 * neighbor.Q + neighbor.R < landedX) leftGroups |= 1 << group;
            else rightGroups |= 1 << group;
        }
        // Split unless every touching group is the same one: a left group and a different right group.
        for (int left = 0; left < nextGroup; left++)
        {
            if ((leftGroups & (1 << left)) == 0) continue;
            if ((rightGroups & ~(1 << left)) != 0) return true;
        }
        return false;
    }

    private static void Fill(HexCoordinate start, int group, HashSet<HexCoordinate> cells, Dictionary<HexCoordinate, int> groupOf)
    {
        var frontier = new Stack<HexCoordinate>();
        groupOf[start] = group;
        frontier.Push(start);
        while (frontier.Count > 0)
        {
            foreach (var neighbor in frontier.Pop().GetNeighbors())
            {
                if (cells.Contains(neighbor) && groupOf.TryAdd(neighbor, group))
                    frontier.Push(neighbor);
            }
        }
    }
}
