using Gum.Wireframe;
using Mahjong.Components;
using Mahjong.Logic;
using static Mahjong.ShapeArt;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

/// <summary>
/// The one place that turns a tile kind into its face: traditional Hong Kong style. Faces are Gum shapes and
/// text drawn into <c>TileGum.FaceArt</c>. Swapping to a sprite atlas later means replacing <see cref="Apply"/> only.
/// </summary>
/// <remarks>
/// Chinese characters come from <c>Fonts/NotoSerifSC-Mahjong.ttf</c>, a subset of Noto Serif SC (SIL OFL) holding
/// only 一二三四伍五六七八九萬東南西北中發. A new glyph needs the subset rebuilt from the full font.
/// </remarks>
internal static class TileFaces
{
    private const string CjkFont = "Fonts/NotoSerifSC-Mahjong.ttf";
    private static readonly string[] Numerals = ["一", "二", "三", "四", "伍", "六", "七", "八", "九"];
    private static readonly string[] Winds = ["東", "南", "西", "北"];
    private static readonly Color Blue = new(0x1F, 0x3F, 0x8F);
    private static readonly Color Green = new(0x1E, 0x7A, 0x3A);
    private static readonly Color Red = new(0xC0, 0x20, 0x2A);
    private static readonly Color Ivory = new(0xFB, 0xF7, 0xEA);
    private static readonly Color Orange = new(0xE0, 0x7A, 0x1F);
    private static readonly Color Ink = new(0x22, 0x22, 0x22);

    // Dot centers in a unit square with each dot's color.
    private static readonly (float X, float Y, char C)[][] DotLayouts =
    [
        [],
        [(0.5f, 0.5f, 'B')],
        [(0.5f, 0.27f, 'G'), (0.5f, 0.73f, 'B')],
        [(0.18f, 0.16f, 'B'), (0.5f, 0.5f, 'R'), (0.82f, 0.84f, 'G')],
        [(0.24f, 0.22f, 'B'), (0.76f, 0.22f, 'G'), (0.24f, 0.78f, 'G'), (0.76f, 0.78f, 'B')],
        [(0.2f, 0.18f, 'B'), (0.8f, 0.18f, 'G'), (0.5f, 0.5f, 'R'), (0.2f, 0.82f, 'G'), (0.8f, 0.82f, 'B')],
        [(0.26f, 0.14f, 'G'), (0.74f, 0.14f, 'G'), (0.26f, 0.54f, 'R'), (0.74f, 0.54f, 'R'), (0.26f, 0.88f, 'R'), (0.74f, 0.88f, 'R')],
        [(0.16f, 0.1f, 'G'), (0.5f, 0.21f, 'G'), (0.84f, 0.32f, 'G'), (0.28f, 0.6f, 'R'), (0.72f, 0.6f, 'R'), (0.28f, 0.9f, 'R'), (0.72f, 0.9f, 'R')],
        [(0.27f, 0.1f, 'B'), (0.73f, 0.1f, 'B'), (0.27f, 0.37f, 'B'), (0.73f, 0.37f, 'B'), (0.27f, 0.63f, 'B'), (0.73f, 0.63f, 'B'), (0.27f, 0.9f, 'B'), (0.73f, 0.9f, 'B')],
        [(0.16f, 0.12f, 'G'), (0.5f, 0.12f, 'G'), (0.84f, 0.12f, 'G'), (0.16f, 0.5f, 'R'), (0.5f, 0.5f, 'R'), (0.84f, 0.5f, 'R'), (0.16f, 0.88f, 'B'), (0.5f, 0.88f, 'B'), (0.84f, 0.88f, 'B')],
    ];

    private static readonly float[] DotRadius = [0, 0.36f, 0.17f, 0.15f, 0.15f, 0.14f, 0.13f, 0.115f, 0.115f, 0.12f];

    // Bamboo sticks in a unit square: center, tilt in degrees (counter-clockwise), color.
    private static readonly (float X, float Y, float Tilt, char C)[][] BambooLayouts =
    [
        [], [],
        [(0.5f, 0.25f, 0, 'B'), (0.5f, 0.75f, 0, 'G')],
        [(0.5f, 0.25f, 0, 'B'), (0.28f, 0.75f, 0, 'G'), (0.72f, 0.75f, 0, 'G')],
        [(0.28f, 0.25f, 0, 'B'), (0.72f, 0.25f, 0, 'G'), (0.28f, 0.75f, 0, 'G'), (0.72f, 0.75f, 0, 'B')],
        [(0.15f, 0.25f, 0, 'G'), (0.85f, 0.25f, 0, 'B'), (0.5f, 0.5f, 0, 'R'), (0.15f, 0.75f, 0, 'B'), (0.85f, 0.75f, 0, 'G')],
        [(0.15f, 0.25f, 0, 'B'), (0.5f, 0.25f, 0, 'B'), (0.85f, 0.25f, 0, 'B'), (0.15f, 0.75f, 0, 'G'), (0.5f, 0.75f, 0, 'G'), (0.85f, 0.75f, 0, 'G')],
        [(0.5f, 0.15f, 0, 'R'), (0.15f, 0.5f, 0, 'G'), (0.5f, 0.5f, 0, 'B'), (0.85f, 0.5f, 0, 'G'), (0.15f, 0.85f, 0, 'G'), (0.5f, 0.85f, 0, 'B'), (0.85f, 0.85f, 0, 'G')],
        // Two rows of four: the inner sticks lean together, an M over its mirror (a W).
        [(0.06f, 0.25f, 0, 'G'), (0.38f, 0.25f, 22, 'G'), (0.62f, 0.25f, -22, 'G'), (0.94f, 0.25f, 0, 'G'),
         (0.06f, 0.75f, 0, 'G'), (0.38f, 0.75f, -22, 'G'), (0.62f, 0.75f, 22, 'G'), (0.94f, 0.75f, 0, 'G')],
        [(0.15f, 0.15f, 0, 'G'), (0.5f, 0.15f, 0, 'R'), (0.85f, 0.15f, 0, 'G'), (0.15f, 0.5f, 0, 'G'), (0.5f, 0.5f, 0, 'R'),
         (0.85f, 0.5f, 0, 'G'), (0.15f, 0.85f, 0, 'G'), (0.5f, 0.85f, 0, 'R'), (0.85f, 0.85f, 0, 'G')],
    ];

    public static void Apply(TileGum tile, int kind)
    {
        float w = tile.Width;
        float h = tile.Height + tile.FaceArt.Height; // FaceArt is RelativeToParent: Height is -band.
        var art = tile.FaceArt;
        Clear(art);

        var rank = TileKinds.GetRank(kind);
        switch (TileKinds.GetSuit(kind))
        {
            case Suit.Dots: DrawDots(art, rank, w, h); break;
            case Suit.Bamboo: DrawBamboo(art, rank, w, h); break;
            case Suit.Characters:
                Glyph(art, Numerals[rank - 1], w / 2, h * 0.29f, w, h * 0.5f, CjkFont, Size(w, 0.46f), Blue);
                Glyph(art, "萬", w / 2, h * 0.71f, w, h * 0.5f, CjkFont, Size(w, 0.46f), Red);
                break;
            case Suit.Wind: Glyph(art, Winds[rank - 1], w / 2, h / 2, w, h, CjkFont, Size(w, 0.66f), Blue); break;
            case Suit.Dragon:
                if (rank == 1) Glyph(art, "中", w / 2, h / 2, w, h, CjkFont, Size(w, 0.7f), Red);
                else if (rank == 2) Glyph(art, "發", w / 2, h / 2, w, h, CjkFont, Size(w, 0.68f), Green);
                else
                {
                    // White dragon: a double blue frame inset about 12% from the edges.
                    Frame(art, w / 2, h / 2, w * 0.74f, h * 0.76f, w * 0.06f, Blue, w * 0.03f);
                    Frame(art, w / 2, h / 2, w * 0.54f, h * 0.56f, w * 0.025f, Blue, w * 0.015f);
                }
                break;
        }
    }

    // Font sizes are whole pixels; a fraction of the face width keeps glyphs in scale with the tile.
    private static int Size(float w, float fraction) => (int)MathF.Round(w * fraction);

    private static Color ColorOf(char c) => c switch { 'R' => Red, 'G' => Green, _ => Blue };

    private static void DrawDots(GraphicalUiElement art, int rank, float w, float h)
    {
        float mx = w * 0.14f, my = h * 0.12f;
        float r = DotRadius[rank] * w;
        foreach (var (ux, uy, c) in DotLayouts[rank])
        {
            float cx = mx + ux * (w - 2 * mx), cy = my + uy * (h - 2 * my);
            if (rank == 1) Medallion(art, cx, cy, r);
            else Pip(art, cx, cy, r, ColorOf(c));
        }
    }

    // A dot: outer ring, ivory gap, inner ring, solid center.
    private static void Pip(GraphicalUiElement art, float cx, float cy, float r, Color color)
    {
        Ring(art, cx, cy, r * 0.88f, r * 0.24f, color);
        Ring(art, cx, cy, r * 0.5f, r * 0.12f, color);
        Disc(art, cx, cy, r * 0.22f, color);
    }

    // The one of dots: blue rim, a ring of green petals, a red ring and a red-and-blue center.
    private static void Medallion(GraphicalUiElement art, float cx, float cy, float r)
    {
        Ring(art, cx, cy, r * 0.94f, r * 0.12f, Blue);
        const int petals = 12;
        for (int i = 0; i < petals; i++)
        {
            float a = i * MathF.Tau / petals;
            float px = cx + MathF.Cos(a) * r * 0.66f, py = cy + MathF.Sin(a) * r * 0.66f;
            // Teardrop points along its diagonal (-45 degrees at rest); turn each one to point at the center.
            Teardrop(art, px, py, r * 0.2f, -a * 180 / MathF.PI - 45 + 180, Green);
        }
        Ring(art, cx, cy, r * 0.42f, r * 0.1f, Red);
        Disc(art, cx, cy, r * 0.24f, Red);
        Disc(art, cx, cy, r * 0.1f, Blue);
    }

    private static void DrawBamboo(GraphicalUiElement art, int rank, float w, float h)
    {
        if (rank == 1)
        {
            DrawSparrow(art, w, h);
            return;
        }
        float mx = w * 0.16f, my = h * 0.1f;
        float len = (rank == 7 || rank == 9 ? 0.21f : 0.3f) * h;
        float stickW = len / (rank == 7 || rank == 9 ? 1.9f : rank == 8 ? 3f : 2.2f);
        foreach (var (ux, uy, tilt, c) in BambooLayouts[rank])
            Stick(art, mx + ux * (w - 2 * mx), my + uy * (h - 2 * my), len, stickW, tilt, ColorOf(c));
    }

    // A bamboo stick: rounded body in three segments, joints that bulge a little, a light mark in each segment.
    private static void Stick(GraphicalUiElement art, float cx, float cy, float len, float width, float tilt, Color color)
    {
        var pivot = tilt == 0 ? null : Pivot(art, cx, cy, tilt);
        GraphicalUiElement parent = pivot ?? art;
        float ox = pivot == null ? cx : 0, oy = pivot == null ? cy : 0;
        var joint = Color.Lerp(color, Color.Black, 0.35f);
        Box(parent, ox, oy, width, len, color, width / 2);
        foreach (float k in (float[])[-1f / 6, 1f / 6])
            Box(parent, ox, oy + k * len, width * 1.1f, len * 0.07f, joint, len * 0.035f);
        foreach (float k in (float[])[-1f / 3, 0, 1f / 3])
            Box(parent, ox, oy + k * len, width * 0.18f, len * 0.14f, Ivory, width * 0.09f);
    }

    // The one of bamboo: a sparrow on a short perch.
    private static void DrawSparrow(GraphicalUiElement art, float w, float h)
    {
        float cx = w * 0.48f, cy = h * 0.56f;
        // Tail: long teardrops fanning up and to the right.
        Color[] tail = [Blue, Green, Red, Blue, Green];
        for (int i = 0; i < tail.Length; i++)
        {
            float a = (-20 - i * 16) * MathF.PI / 180;
            float len = w * 0.2f;
            Teardrop(art, cx + w * 0.16f + MathF.Cos(a) * len, cy + MathF.Sin(a) * len, w * 0.16f, -a * 180 / MathF.PI - 45, tail[i]);
        }
        // Perch and legs.
        Box(art, w * 0.5f, h * 0.84f, w * 0.62f, w * 0.07f, Green, w * 0.035f);
        Bar(art, cx - w * 0.04f, cy + w * 0.1f, cx - w * 0.07f, h * 0.82f, w * 0.025f, Ink);
        Bar(art, cx + w * 0.06f, cy + w * 0.1f, cx + w * 0.07f, h * 0.82f, w * 0.025f, Ink);
        // Body: a tilted capsule, with a blue wing over it.
        var body = Box(art, cx, cy, w * 0.5f, w * 0.3f, Green, w * 0.15f);
        body.Rotation = -20;
        Teardrop(art, cx + w * 0.04f, cy - w * 0.02f, w * 0.2f, 160, Blue);
        // Head with crest, beak and eye.
        float hx = cx - w * 0.22f, hy = cy - w * 0.14f, hr = w * 0.11f;
        foreach (float a in (float[])[100, 125, 150])
        {
            float rad = a * MathF.PI / 180;
            Bar(art, hx + MathF.Cos(rad) * hr * 0.8f, hy - MathF.Sin(rad) * hr * 0.8f,
                hx + MathF.Cos(rad) * hr * 1.5f, hy - MathF.Sin(rad) * hr * 1.5f, w * 0.03f, Red);
        }
        var beak = Box(art, hx - hr * 1.0f, hy + hr * 0.15f, hr * 0.7f, hr * 0.7f, Orange);
        beak.Rotation = 45;
        Disc(art, hx, hy, hr, Green);
        Disc(art, hx - hr * 0.35f, hy - hr * 0.15f, hr * 0.2f, Ink);
    }
}
