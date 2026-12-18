using Mahjong.Logic;

namespace Mahjong.Rendering;

/// <summary>The chip behind a suit tile's corner numeral. Its shape repeats the suit, so it does not rely on color.</summary>
public enum IndexChip { None, Circle, Capsule, Square, Diamond, Outline }

/// <summary>A small picture drawn in the chip in place of a label.</summary>
public enum IndexIcon { None, Flower, Leaf }

/// <summary>
/// The corner label that lets players who don't read Chinese tell tiles apart: 1-9 on suit tiles, E/S/W/N on
/// winds, R/G/Wh on dragons ("Wh", not "W", so the white dragon never reads as West). Flowers and seasons get one
/// icon per group and no number, since any flower matches any flower and any season any season.
/// </summary>
public static class TileIndex
{
    private static readonly string[] WindLabels = ["E", "S", "W", "N"];
    private static readonly string[] DragonLabels = ["R", "G", "Wh"];

    public static (string Label, IndexChip Chip, IndexIcon Icon) For(int kind)
    {
        int rank = TileKinds.GetRank(kind);
        return TileKinds.GetSuit(kind) switch
        {
            Suit.Dots => (rank.ToString(), IndexChip.Circle, IndexIcon.None),
            Suit.Bamboo => (rank.ToString(), IndexChip.Capsule, IndexIcon.None),
            Suit.Characters => (rank.ToString(), IndexChip.Square, IndexIcon.None),
            Suit.Wind => (WindLabels[rank - 1], IndexChip.None, IndexIcon.None),
            Suit.Dragon => (DragonLabels[rank - 1], IndexChip.None, IndexIcon.None),
            Suit.Flower => ("", IndexChip.Diamond, IndexIcon.Flower),
            _ => ("", IndexChip.Outline, IndexIcon.Leaf),
        };
    }
}
