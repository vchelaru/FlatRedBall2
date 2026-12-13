namespace Mahjong.Logic;

public sealed record Deal(int[] Kinds, IReadOnlyList<(int A, int B)> Solution);

/// <summary>
/// Builds solvable deals by play-out: from the full layout, repeatedly take two tiles that are free at the
/// same time, give them a pair of one kind, and remove them. The removal order is a valid solution.
/// </summary>
public static class DealGenerator
{
    internal const int DefaultAttempts = 500;

    public static Deal Generate(IReadOnlyList<TilePosition> positions, int seed)
    {
        if (positions.Count % 2 != 0) throw new ArgumentException($"A layout needs an even tile count; got {positions.Count}.");
        var random = new Random(seed);
        var pairKinds = PickPairKinds(positions.Count / 2, random);
        var all = Enumerable.Range(0, positions.Count).ToArray();
        if (!TryDeal(positions.ToArray(), all, pairKinds, random, DefaultAttempts, out var kinds, out var solution))
            throw new InvalidOperationException("Layout has no solvable deal: its shape can't be cleared in pairs.");
        return new Deal(kinds, solution);
    }

    // Pairs drawn from the standard set (72 pairs: two of each suit kind, flowers and seasons paired within their
    // group), so 144 positions get exactly one set; smaller layouts take part of a set, larger ones start another.
    private static List<(int A, int B)> PickPairKinds(int pairCount, Random random)
    {
        var result = new List<(int A, int B)>(pairCount);
        while (result.Count < pairCount)
        {
            var set = new List<(int, int)>();
            for (int kind = 0; kind < TileKinds.FirstFlower; kind++) set.AddRange([(kind, kind), (kind, kind)]);
            foreach (int first in (int[])[TileKinds.FirstFlower, TileKinds.FirstSeason])
            {
                int[] bonus = [first, first + 1, first + 2, first + 3];
                random.Shuffle(bonus);
                set.AddRange([(bonus[0], bonus[1]), (bonus[2], bonus[3])]);
            }
            random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(set));
            result.AddRange(set.Take(pairCount - result.Count));
        }
        return result;
    }

    internal static bool TryDeal(TilePosition[] positions, int[] indices, List<(int A, int B)> pairKinds, Random random,
        int attempts, out int[] kinds, out IReadOnlyList<(int A, int B)> solution)
    {
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            if (TryPlayOut(positions, indices, random, out var order))
            {
                kinds = new int[positions.Length];
                var shuffledKinds = pairKinds.ToArray();
                random.Shuffle(shuffledKinds);
                for (int i = 0; i < order.Count; i++)
                    (kinds[order[i].A], kinds[order[i].B]) = shuffledKinds[i];
                solution = order;
                return true;
            }
        }
        kinds = [];
        solution = [];
        return false;
    }

    private static bool TryPlayOut(TilePosition[] positions, int[] indices, Random random, out List<(int A, int B)> order)
    {
        // Positions outside `indices` count as already removed.
        var removed = Enumerable.Repeat(true, positions.Length).ToArray();
        foreach (var i in indices) removed[i] = false;
        order = new List<(int, int)>(indices.Length / 2);
        var free = new List<int>();

        for (int left = indices.Length; left > 0; left -= 2)
        {
            free.Clear();
            foreach (var i in indices)
                if (!removed[i] && FreeRules.IsFree(positions, removed, i)) free.Add(i);
            if (free.Count < 2) return false;

            int a = free[random.Next(free.Count)];
            int b;
            do b = free[random.Next(free.Count)]; while (b == a);
            removed[a] = removed[b] = true;
            order.Add((a, b));
        }
        return true;
    }
}
