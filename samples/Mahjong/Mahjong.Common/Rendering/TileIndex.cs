using Mahjong.Logic;

namespace Mahjong.Rendering;

/// <summary>The chip behind a suit tile's corner numeral. Its shape repeats the suit, so it does not rely on color.</summary>
public enum IndexChip { None, Circle, Capsule, Square, Diamond, Outline }

/// <summary>
/// The corner label that lets players who don't read Chinese tell tiles apart: 1-9 on suit tiles, E/S/W/N on
/// winds, R/G/Wh on dragons ("Wh", not "W", so the white dragon never reads as West), 1-4 on flowers and seasons.
/// </summary>
public static class TileIndex
{
    private static readonly string[] WindLabels = ["E", "S", "W", "N"];
    private static readonly string[] DragonLabels = ["R", "G", "Wh"];

    public static (string Label, IndexChip Chip) For(int kind)
    {
        int rank = TileKinds.GetRank(kind);
        return TileKinds.GetSuit(kind) switch
        {
            Suit.Dots => (rank.ToString(), IndexChip.Circle),
            Suit.Bamboo => (rank.ToString(), IndexChip.Capsule),
            Suit.Characters => (rank.ToString(), IndexChip.Square),
            Suit.Wind => (WindLabels[rank - 1], IndexChip.None),
            Suit.Dragon => (DragonLabels[rank - 1], IndexChip.None),
            Suit.Flower => (rank.ToString(), IndexChip.Diamond),
            _ => (rank.ToString(), IndexChip.Outline),
        };
    }
}
