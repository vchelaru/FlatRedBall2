namespace Mahjong.Logic;

public enum LayoutShape { Pyramid, Towers, Ring, Bridge, Diamond }

/// <summary>
/// Builds portrait layouts in code: 6 columns on the whole-cell grid, mirror-symmetric left to right, every upper
/// tile resting on the tile below it, and dealable by <see cref="DealGenerator"/>. Difficulty 1-3 sets the number
/// of layers above the base (so 2-4 layers in all).
/// </summary>
public static class LayoutGenerator
{
    public const int Columns = 6;
    public const int MinTiles = 60;
    public const int MaxTiles = 90;
    private const int Half = Columns / 2;
    private const int SolvableSeeds = 50;

    public static Layout Generate(LayoutShape shape, int difficulty, int seed)
    {
        if (difficulty is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(difficulty), "Difficulty is 1 to 3.");
        // Not HashCode.Combine: it is randomized per process, and a layout must be the same on every run.
        var random = new Random(unchecked(seed * 1000003 + (int)shape * 101 + difficulty));
        for (int attempt = 0; attempt < 200; attempt++)
        {
            int rows = random.Next(6, 9);
            var layers = Build(shape, rows, difficulty + 1, random);
            FitCount(layers, random);
            var positions = ToPositions(layers);
            if (positions.Count is >= MinTiles and <= MaxTiles && positions.Max(p => p.Layer) == difficulty && IsSolvable(positions))
                return new Layout($"{shape} {difficulty}", positions);
        }
        throw new InvalidOperationException($"No {shape} layout at difficulty {difficulty} met the rules.");
    }

    // Each layer is a [row, column] mask of the left half; the right half mirrors it.
    private static List<bool[,]> Build(LayoutShape shape, int rows, int layerCount, Random random)
    {
        var layers = new List<bool[,]>();
        for (int k = 0; k < layerCount; k++) layers.Add(new bool[rows, Half]);
        int mid = rows / 2;
        switch (shape)
        {
            case LayoutShape.Pyramid:
                // Each layer steps in a column and, on a coin flip, a row at top and bottom.
                int inset = 0;
                for (int k = 0; k < layerCount; k++)
                {
                    int col = Math.Min(k, Half - 1);
                    Fill(layers[k], inset, rows - 1 - inset, col, Half - 1);
                    inset += random.Next(2) == 0 ? 1 : (k == 0 ? 1 : 0);
                }
                break;
            case LayoutShape.Towers:
                // A base with notches between the towers, then single-cell stacks on a checkerboard.
                Fill(layers[0], 0, rows - 1, 0, Half - 1);
                layers[0][0, Half - 1] = layers[0][rows - 1, Half - 1] = false;
                int parity = random.Next(2);
                for (int r = 1; r < rows - 1; r++)
                    for (int c = 1; c < Half; c++)
                        if ((r + c) % 2 == parity)
                            for (int k = 1; k < layerCount; k++) layers[k][r, c] = true;
                break;
            case LayoutShape.Ring:
                // A hole in the middle; each layer is a narrower frame around it.
                int holeTop = 2, holeBottom = rows - 3;
                Fill(layers[0], 0, rows - 1, 0, Half - 1);
                Fill(layers[0], holeTop, holeBottom, Half - 1, Half - 1, false);
                if (layerCount > 1)
                {
                    Fill(layers[1], 1, rows - 2, 1, Half - 1);
                    Fill(layers[1], holeTop, holeBottom, Half - 1, Half - 1, false);
                }
                for (int k = 2; k < layerCount; k++) Fill(layers[k], k - 1, rows - k, 1, 1);
                break;
            case LayoutShape.Bridge:
                // Two piers joined by a top, bottom and middle span, built up along the piers and the middle span.
                Fill(layers[0], 0, rows - 1, 0, 1);
                foreach (int r in new[] { 0, mid, rows - 1 }) layers[0][r, Half - 1] = true;
                for (int k = 1; k < layerCount; k++)
                {
                    Fill(layers[k], k - 1 + random.Next(2), rows - k - random.Next(2), 1, 1);
                    layers[k][mid, 1] = true;
                    if (k < layerCount - 1 || random.Next(2) == 0) layers[k][mid, Half - 1] = true;
                }
                break;
            case LayoutShape.Diamond:
                // Row width grows to full at the middle and back; each layer is the diamond shrunk by one.
                for (int k = 0; k < layerCount; k++)
                    for (int r = 0; r < rows; r++)
                    {
                        int width = Half - Math.Abs(r - mid) + 1 - k;
                        if (width > 0) Fill(layers[k], r, r, Half - Math.Min(width, Half), Half - 1);
                    }
                break;
        }
        // Builders may place a cell without support; drop it (and so everything on it).
        for (int k = 1; k < layerCount; k++)
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < Half; c++)
                    layers[k][r, c] &= layers[k - 1][r, c];
        return layers;
    }

    // Adds supported cells to the lowest upper layer, nearest the middle first, or removes uncovered cells from the top, until in range.
    private static void FitCount(List<bool[,]> layers, Random random)
    {
        int rows = layers[0].GetLength(0);
        for (int guard = 0; guard < 200 && Count(layers) < MinTiles; guard++)
        {
            var spots = (from k in Enumerable.Range(1, layers.Count - 1)
                         from r in Enumerable.Range(0, rows)
                         from c in Enumerable.Range(0, Half)
                         where !layers[k][r, c] && layers[k - 1][r, c]
                         select (k, r, c)).ToList();
            if (spots.Count == 0) return;
            int lowest = spots.Min(s => s.k);
            // Grow from the middle out, so padding reads as part of the shape rather than scattered tiles.
            var pick = spots.Where(s => s.k == lowest)
                .OrderBy(s => Math.Abs(s.r - (rows - 1) / 2f) + (Half - 1 - s.c)).ThenBy(_ => random.Next()).First();
            layers[pick.k][pick.r, pick.c] = true;
        }
        for (int guard = 0; guard < 200 && Count(layers) > MaxTiles; guard++)
        {
            var spots = (from k in Enumerable.Range(1, layers.Count - 1)
                         from r in Enumerable.Range(0, rows)
                         from c in Enumerable.Range(0, Half)
                         where layers[k][r, c] && (k == layers.Count - 1 || !layers[k + 1][r, c])
                         // Keep at least one pair on the top layer so the layer count holds.
                         where k < layers.Count - 1 || CountLayer(layers[k]) > 1
                         select (k, r, c)).ToList();
            if (spots.Count == 0) return;
            var pick = spots[random.Next(spots.Count)];
            layers[pick.k][pick.r, pick.c] = false;
        }
    }

    private static void Fill(bool[,] mask, int r0, int r1, int c0, int c1, bool value = true)
    {
        for (int r = Math.Max(0, r0); r <= Math.Min(mask.GetLength(0) - 1, r1); r++)
            for (int c = Math.Max(0, c0); c <= Math.Min(Half - 1, c1); c++)
                mask[r, c] = value;
    }

    private static int CountLayer(bool[,] mask) => mask.Cast<bool>().Count(b => b);

    private static int Count(List<bool[,]> layers) => layers.Sum(CountLayer) * 2;

    private static List<TilePosition> ToPositions(List<bool[,]> layers)
    {
        var positions = new List<TilePosition>();
        for (int k = 0; k < layers.Count; k++)
            for (int r = 0; r < layers[k].GetLength(0); r++)
                for (int col = 0; col < Columns; col++)
                    if (layers[k][r, col < Half ? col : Columns - 1 - col])
                        positions.Add(new TilePosition(col * 2, r * 2, k));
        return positions;
    }

    private static bool IsSolvable(List<TilePosition> positions)
    {
        for (int seed = 0; seed < SolvableSeeds; seed++)
        {
            try { DealGenerator.Generate(positions, seed); }
            catch (InvalidOperationException) { return false; }
        }
        return true;
    }
}
