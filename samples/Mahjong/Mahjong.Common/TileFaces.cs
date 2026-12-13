using Mahjong.Components;
using Mahjong.Logic;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

/// <summary>
/// The one place that turns a tile kind into its face. Placeholder faces are text; swapping to a sprite
/// atlas later means replacing <see cref="Apply"/> (and the TileGum face instances) only.
/// </summary>
/// <remarks>
/// Winds and dragons use Latin letters because no CJK-capable font ships with the project yet. With a
/// CJK font in the Gum project, change <see cref="WindGlyphs"/> to 東南西北 and the dragon glyphs to 中 發.
/// </remarks>
internal static class TileFaces
{
    private static readonly string[] WindGlyphs = ["E", "S", "W", "N"];
    private static readonly Color DotsColor = new(30, 90, 170);
    private static readonly Color BambooColor = new(20, 120, 60);
    private static readonly Color CharactersColor = new(170, 30, 30);
    private static readonly Color WindColor = new(30, 30, 30);

    public static void Apply(TileGum tile, int kind)
    {
        var rank = TileKinds.GetRank(kind);
        tile.FaceFrame.Visible = false;
        switch (TileKinds.GetSuit(kind))
        {
            case Suit.Dots: Set(tile, rank.ToString(), "dots", DotsColor); break;
            case Suit.Bamboo: Set(tile, rank.ToString(), "bamboo", BambooColor); break;
            case Suit.Characters: Set(tile, rank.ToString(), "wan", CharactersColor); break;
            case Suit.Wind: Set(tile, WindGlyphs[rank - 1], "wind", WindColor); break;
            case Suit.Dragon:
                if (rank == 1) Set(tile, "C", "red", CharactersColor);
                else if (rank == 2) Set(tile, "F", "green", BambooColor);
                else
                {
                    Set(tile, "", "", DotsColor);
                    tile.FaceFrame.Visible = true;
                }
                break;
        }
    }

    private static void Set(TileGum tile, string face, string suit, Color color)
    {
        if (tile.FaceText.Text != face) tile.FaceText.Text = face;
        if (tile.SuitText.Text != suit) tile.SuitText.Text = suit;
        tile.FaceText.Color = color;
        tile.SuitText.Color = color;
    }
}
