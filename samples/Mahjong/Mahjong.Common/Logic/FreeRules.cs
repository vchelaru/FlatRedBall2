namespace Mahjong.Logic;

internal static class FreeRules
{
    /// <summary>
    /// Free = nothing on a higher layer overlaps the 2x2 footprint, and the left or right edge has no
    /// same-layer neighbor overlapping it vertically.
    /// </summary>
    public static bool IsFree(TilePosition[] positions, bool[] removed, int index)
    {
        var p = positions[index];
        bool leftBlocked = false, rightBlocked = false;
        for (int i = 0; i < positions.Length; i++)
        {
            if (i == index || removed[i]) continue;
            var o = positions[i];
            bool rowsOverlap = Math.Abs(o.Y - p.Y) < 2;
            if (!rowsOverlap) continue;
            if (o.Layer > p.Layer && Math.Abs(o.X - p.X) < 2) return false;
            if (o.Layer != p.Layer) continue;
            if (o.X == p.X - 2) leftBlocked = true;
            else if (o.X == p.X + 2) rightBlocked = true;
        }
        return !(leftBlocked && rightBlocked);
    }
}
