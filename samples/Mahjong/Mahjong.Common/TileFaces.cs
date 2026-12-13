using Mahjong.Components;
using Mahjong.Logic;
using static Mahjong.ShapeArt;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

/// <summary>
/// The one place that turns a tile kind into its face. Faces are Gum shapes drawn into
/// <c>TileGum.FaceArt</c>, plus <c>TileGum.FaceText</c> for letters and numerals. Swapping to a sprite
/// atlas later means replacing <see cref="Apply"/> only.
/// </summary>
/// <remarks>
/// Characters, winds and dragons use Latin glyphs because no CJK-capable font ships with the project.
/// With one in the Gum project, change <see cref="WindGlyphs"/> to 東南西北, the dragons to 中 發, and the
/// character numerals to 一-九.
/// </remarks>
internal static class TileFaces
{
    private static readonly string[] WindGlyphs = ["E", "S", "W", "N"];
    private static readonly Color Blue = new(0x1F, 0x5F, 0xA8);
    private static readonly Color Red = new(0xB8, 0x32, 0x2D);
    private static readonly Color Green = new(0x2F, 0x7A, 0x2A);
    private static readonly Color LightGreen = new(0x7F, 0xB8, 0x6A);
    private static readonly Color Navy = new(0x1E, 0x2A, 0x4A);
    private static readonly Color Ivory = new(0xFB, 0xF7, 0xEA);

    // Dot positions in a unit square, with each dot's color, in traditional arrangements.
    private static readonly (float X, float Y, char C)[][] DotLayouts =
    [
        [],
        [(0.5f, 0.5f, 'B')],
        [(0.5f, 0.24f, 'G'), (0.5f, 0.76f, 'B')],
        [(0.18f, 0.16f, 'B'), (0.5f, 0.5f, 'R'), (0.82f, 0.84f, 'G')],
        [(0.24f, 0.22f, 'B'), (0.76f, 0.22f, 'G'), (0.24f, 0.78f, 'G'), (0.76f, 0.78f, 'B')],
        [(0.2f, 0.18f, 'B'), (0.8f, 0.18f, 'G'), (0.5f, 0.5f, 'R'), (0.2f, 0.82f, 'G'), (0.8f, 0.82f, 'B')],
        [(0.26f, 0.14f, 'G'), (0.74f, 0.14f, 'G'), (0.26f, 0.54f, 'R'), (0.74f, 0.54f, 'R'), (0.26f, 0.88f, 'R'), (0.74f, 0.88f, 'R')],
        [(0.16f, 0.1f, 'G'), (0.5f, 0.21f, 'G'), (0.84f, 0.32f, 'G'), (0.28f, 0.6f, 'R'), (0.72f, 0.6f, 'R'), (0.28f, 0.9f, 'R'), (0.72f, 0.9f, 'R')],
        [(0.27f, 0.1f, 'B'), (0.73f, 0.1f, 'B'), (0.27f, 0.37f, 'B'), (0.73f, 0.37f, 'B'), (0.27f, 0.63f, 'B'), (0.73f, 0.63f, 'B'), (0.27f, 0.9f, 'B'), (0.73f, 0.9f, 'B')],
        [(0.16f, 0.12f, 'B'), (0.5f, 0.12f, 'B'), (0.84f, 0.12f, 'B'), (0.16f, 0.5f, 'R'), (0.5f, 0.5f, 'R'), (0.84f, 0.5f, 'R'), (0.16f, 0.88f, 'G'), (0.5f, 0.88f, 'G'), (0.84f, 0.88f, 'G')],
    ];

    private static readonly float[] DotRadius = [0, 0.3f, 0.17f, 0.15f, 0.15f, 0.14f, 0.13f, 0.115f, 0.115f, 0.12f];

    // Bamboo stick centers in a unit square. The first stick is red on the higher counts.
    private static readonly (float X, float Y)[][] BambooLayouts =
    [
        [], [],
        [(0.5f, 0.25f), (0.5f, 0.75f)],
        [(0.5f, 0.25f), (0.3f, 0.75f), (0.7f, 0.75f)],
        [(0.3f, 0.25f), (0.7f, 0.25f), (0.3f, 0.75f), (0.7f, 0.75f)],
        [(0.5f, 0.5f), (0.2f, 0.25f), (0.8f, 0.25f), (0.2f, 0.75f), (0.8f, 0.75f)],
        [(0.18f, 0.25f), (0.5f, 0.25f), (0.82f, 0.25f), (0.18f, 0.75f), (0.5f, 0.75f), (0.82f, 0.75f)],
        [(0.5f, 0.15f), (0.18f, 0.5f), (0.5f, 0.5f), (0.82f, 0.5f), (0.18f, 0.85f), (0.5f, 0.85f), (0.82f, 0.85f)],
        [(0.14f, 0.27f), (0.38f, 0.27f), (0.62f, 0.27f), (0.86f, 0.27f), (0.14f, 0.73f), (0.38f, 0.73f), (0.62f, 0.73f), (0.86f, 0.73f)],
        [(0.5f, 0.15f), (0.5f, 0.5f), (0.5f, 0.85f), (0.18f, 0.15f), (0.82f, 0.15f), (0.18f, 0.5f), (0.82f, 0.5f), (0.18f, 0.85f), (0.82f, 0.85f)],
    ];

    public static void Apply(TileGum tile, int kind)
    {
        float w = tile.Width;
        float h = tile.Height + tile.FaceArt.Height; // FaceArt is RelativeToParent: Height is -band.
        Clear(tile.FaceArt);
        tile.FaceText.Visible = false;
        tile.FaceText.Y = 0;

        var rank = TileKinds.GetRank(kind);
        switch (TileKinds.GetSuit(kind))
        {
            case Suit.Dots: DrawDots(tile, rank, w, h); break;
            case Suit.Bamboo: DrawBamboo(tile, rank, w, h); break;
            case Suit.Characters: DrawCharacter(tile, rank, w, h); break;
            case Suit.Wind: SetText(tile, WindGlyphs[rank - 1], Navy); break;
            case Suit.Dragon:
                if (rank == 1) SetText(tile, "C", Red);
                else if (rank == 2) SetText(tile, "F", Green);
                else
                {
                    Frame(tile.FaceArt, w / 2, h / 2, w * 0.6f, h * 0.66f, w * 0.06f, Blue, w * 0.04f);
                    Frame(tile.FaceArt, w / 2, h / 2, w * 0.42f, h * 0.5f, w * 0.025f, Blue, w * 0.02f);
                }
                break;
        }
    }

    private static void SetText(TileGum tile, string text, Color color)
    {
        if (tile.FaceText.Text != text) tile.FaceText.Text = text;
        tile.FaceText.Color = color;
        tile.FaceText.Visible = true;
    }

    private static Color ColorOf(char c) => c switch { 'R' => Red, 'G' => Green, _ => Blue };

    private static void DrawDots(TileGum tile, int rank, float w, float h)
    {
        float mx = w * 0.14f, my = h * 0.12f;
        float r = DotRadius[rank] * w;
        foreach (var (ux, uy, c) in DotLayouts[rank])
        {
            float cx = mx + ux * (w - 2 * mx), cy = my + uy * (h - 2 * my);
            var color = ColorOf(c);
            Ring(tile.FaceArt, cx, cy, r, r * 0.28f, color);
            Disc(tile.FaceArt, cx, cy, r * 0.36f, color);
            if (rank == 1)
            {
                // The one of dots is a large ornate medallion.
                Ring(tile.FaceArt, cx, cy, r * 0.68f, r * 0.1f, Green);
                Disc(tile.FaceArt, cx, cy, r * 0.36f, Red);
            }
        }
    }

    private static void DrawBamboo(TileGum tile, int rank, float w, float h)
    {
        if (rank == 1)
        {
            DrawLeaf(tile, w, h);
            return;
        }
        float mx = w * 0.16f, my = h * 0.1f;
        var layout = BambooLayouts[rank];
        float stickH = (rank >= 7 ? 0.27f : 0.4f) * h;
        float stickW = w * (rank == 8 ? 0.11f : 0.13f);
        for (int i = 0; i < layout.Length; i++)
        {
            var (ux, uy) = layout[i];
            float cx = mx + ux * (w - 2 * mx), cy = my + uy * (h - 2 * my);
            bool red = rank >= 5 && (i == 0 || (rank == 9 && i < 3));
            var body = red ? Red : Green;
            Box(tile.FaceArt, cx, cy, stickW, stickH, body, stickW * 0.45f);
            Box(tile.FaceArt, cx, cy, stickW * 0.28f, stickH * 0.8f, red ? new Color(0xE0, 0x7A, 0x70) : LightGreen, stickW * 0.14f);
            Box(tile.FaceArt, cx, cy, stickW * 1.15f, stickW * 0.22f, body);
        }
    }

    private static void DrawLeaf(TileGum tile, float w, float h)
    {
        float size = w * 0.56f, cx = w / 2, cy = h / 2;
        var leaf = Box(tile.FaceArt, cx, cy, size, size, Green);
        leaf.CornerRadius = 1;
        leaf.CustomRadiusTopLeft = size * 0.95f;
        leaf.CustomRadiusBottomRight = size * 0.95f;
        Bar(tile.FaceArt, cx - size * 0.32f, cy + size * 0.32f, cx + size * 0.32f, cy - size * 0.32f, w * 0.035f, LightGreen);
        Bar(tile.FaceArt, cx - size * 0.42f, cy + size * 0.42f, cx - size * 0.62f, cy + size * 0.62f, w * 0.05f, Green);
        Disc(tile.FaceArt, cx - size * 0.66f, cy + size * 0.66f, w * 0.06f, Red);
    }

    private static void DrawCharacter(TileGum tile, int rank, float w, float h)
    {
        SetText(tile, rank.ToString(), Navy);
        tile.FaceText.Y = -h * 0.16f;
        float cx = w / 2, cy = h * 0.74f, s = w * 0.24f;
        var mark = Box(tile.FaceArt, cx, cy, s, s, Red, s * 0.12f);
        mark.Rotation = 45;
        var inner = Box(tile.FaceArt, cx, cy, s * 0.42f, s * 0.42f, Ivory);
        inner.Rotation = 45;
    }
}
