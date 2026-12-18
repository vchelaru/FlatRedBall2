using Gum.GueDeriving;
using Gum.Wireframe;
using Mahjong.Components;
using Mahjong.Logic;
using Mahjong.Rendering;
using static Mahjong.ShapeArt;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

/// <summary>
/// The one place that turns a tile kind into its face: traditional Hong Kong style art plus a corner index
/// (<see cref="TileIndex"/>) for players who don't read Chinese. Faces are Gum shapes and text drawn into
/// <c>TileGum.FaceArt</c>.
/// </summary>
/// <remarks>
/// Chinese characters come from <c>Fonts/NotoSerifSC-Mahjong.ttf</c>, a subset of Noto Serif SC (SIL OFL) holding
/// only 一二三四伍五六七八九萬東南西北中發. Index labels come from <c>Fonts/NotoSansSC-Bold-Index.otf</c>, Noto Sans SC
/// Bold (SIL OFL) subset to <c>0123456789ESWNRGh</c> (<c>pyftsubset NotoSansSC-Bold.otf --text=... --layout-features=*</c>).
/// A new glyph needs its subset rebuilt from the full font, and a new index glyph needs an <c>IndexInk</c> entry.
/// </remarks>
internal static class TileFaces
{
    private const string CjkFont = "Fonts/NotoSerifSC-Mahjong.ttf";
    internal const string IndexFont = "Fonts/NotoSansSC-Bold-Index.otf";
    private static readonly string[] Numerals = ["一", "二", "三", "四", "伍", "六", "七", "八", "九"];
    private static readonly string[] Winds = ["東", "南", "西", "北"];
    private static readonly Color Blue = new(0x1F, 0x3F, 0x8F);
    private static readonly Color Green = new(0x1E, 0x7A, 0x3A);
    private static readonly Color Red = new(0xC0, 0x20, 0x2A);
    private static readonly Color Ivory = new(0xFB, 0xF7, 0xEA);
    private static readonly Color Orange = new(0xE0, 0x7A, 0x1F);
    private static readonly Color Ink = new(0x22, 0x22, 0x22);

    /// <summary>Gap between the face edge and the index corner, as a fraction of the face width.</summary>
    private const float IndexInset = 0.065f;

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

    /// <param name="pixelScale">
    /// Pixels per Gum unit the face is rendered at. Text rasterizes at that exact pixel size (see <see cref="PixelFont"/>);
    /// 1 leaves sizing to Gum, for faces Gum draws live.
    /// </param>
    public static void Apply(TileGum tile, int kind, float pixelScale = 1) =>
        // FaceArt is RelativeToParent (minus the block depth), so the face is the tile plus those negative sizes.
        Draw(tile.FaceArt, kind, tile.Width + tile.FaceArt.Width, tile.Height + tile.FaceArt.Height, tile.Face.CornerRadius, pixelScale);

    /// <summary>Draws <paramref name="kind"/>'s face into <paramref name="art"/>, a face <paramref name="w"/> by <paramref name="h"/>.</summary>
    public static void Draw(GraphicalUiElement art, int kind, float w, float h, float cornerRadius, float pixelScale = 1)
    {
        Clear(art);
        foreach (var shape in Shapes(kind, w, h, cornerRadius)) Realize(art, shape, pixelScale);
    }

    /// <summary>The shapes of <paramref name="kind"/>'s face on a face <paramref name="w"/> by <paramref name="h"/>, Y down.</summary>
    /// <param name="cornerRadius">The face's corner radius; the index corner keeps clear of its rounding.</param>
    public static IReadOnlyList<FaceShape> Shapes(int kind, float w, float h, float cornerRadius)
    {
        var art = new FaceCanvas();
        var (label, chip, icon) = TileIndex.For(kind);
        DrawIndex(art.ForIndex(), kind, label, chip, icon, w, h, cornerRadius);
        var (l, t, r, b) = FaceShapeGeometry.Bounds(FaceShapeGeometry.Points(art.Shapes, w * SampleStep));
        float gap = w * IndexGap;
        FitArt(art, kind, w, h, cornerRadius, (l - gap, t - gap, r + gap, b + gap));
        return art.Shapes;
    }

    // Art fitting: the art is centered on the face at the largest size (up to MaxArtScale of the face) that stays
    // ArtMargin inside the rounded face and clear of the index box.
    private const float MaxArtScale = 0.86f, MinArtScale = 0.5f, ArtMargin = 0.07f, IndexGap = 0.025f, SampleStep = 0.02f;

    private static void FitArt(FaceCanvas art, int kind, float w, float h, float cornerRadius,
        (float Left, float Top, float Right, float Bottom) keepOut)
    {
        float margin = w * ArtMargin;
        bool Clear(float x, float y) =>
            FaceShapeGeometry.InsideRoundedRect(x, y, w, h, cornerRadius, margin)
            && !(x > keepOut.Left && x < keepOut.Right && y > keepOut.Top && y < keepOut.Bottom);

        for (float s = MaxArtScale; s >= MinArtScale; s -= 0.02f)
        {
            var trial = new FaceCanvas();
            DrawArt(trial, kind, w * s, h * s);
            var points = FaceShapeGeometry.Points(trial.Shapes, w * SampleStep).ToList();
            var (l, t, r, b) = FaceShapeGeometry.Bounds(points);
            float ox = (w - l - r) / 2, oy = (h - t - b) / 2;
            if (points.All(p => Clear(p.X + ox, p.Y + oy)))
            {
                DrawArt(art.Offset(ox, oy), kind, w * s, h * s);
                return;
            }
        }
        throw new InvalidOperationException($"Tile kind {kind}'s art does not fit a {w}x{h} face beside its index.");
    }

    private static void DrawIndex(FaceCanvas art, int kind, string label, IndexChip chip, IndexIcon icon, float w, float h, float cornerRadius)
    {
        var suit = TileKinds.GetSuit(kind);
        int rank = TileKinds.GetRank(kind);
        var color = suit switch
        {
            Suit.Dots => Blue,
            Suit.Bamboo => Green,
            Suit.Characters => Red,
            Suit.Dragon => rank == 1 ? Red : rank == 2 ? Green : Blue,
            Suit.Flower => Red,
            Suit.Season => Blue,
            _ => Ink,
        };
        int size = Size(w, label.Length > 1 ? 0.14f : 0.19f);
        // Every index sits with its outer edge (chip, or bare label ink) the same inset from the face's top-left.
        float inset = w * IndexInset;
        // The index's bounding box starts where the corner, inset by that gap, still clears the rounded corner.
        inset += MathF.Max(0, cornerRadius - inset) * (1 - MathF.Sqrt(0.5f));
        if (chip == IndexChip.None)
        {
            // Letters and figures are 0.75 em tall and up to about 0.65 em wide.
            IndexText(art, label, inset + size * 0.33f * label.Length, inset + size * 0.375f, size, color);
            return;
        }
        // A pale chip sized to the numeral's ink.
        float chipH = size * 0.75f + w * 0.05f, chipW = size * 0.55f + w * 0.05f, square = MathF.Max(chipH, chipW);
        // The diamond is shrunk so its points reach as far as the circle's edge.
        float diamond = square * 0.72f, outlineStroke = w * 0.022f;
        var (halfW, halfH) = chip switch
        {
            IndexChip.Capsule => (chipW / 2, (chipH + w * 0.04f) / 2),
            IndexChip.Diamond => (diamond * MathF.Sqrt(0.5f), diamond * MathF.Sqrt(0.5f)),
            IndexChip.Outline => ((square + outlineStroke) / 2, (square + outlineStroke) / 2),
            _ => (square / 2, square / 2),
        };
        float cx = inset + halfW, cy = inset + halfH;
        var fill = Color.Lerp(Ivory, color, 0.16f);
        switch (chip)
        {
            case IndexChip.Circle: Disc(art, cx, cy, square / 2, fill); break;
            case IndexChip.Capsule: Box(art, cx, cy, chipW, chipH + w * 0.04f, fill, chipW / 2); break;
            case IndexChip.Diamond: Box(art, cx, cy, diamond, diamond, fill, w * 0.02f).Rotation = 45; break;
            case IndexChip.Outline: Frame(art, cx, cy, square, square, outlineStroke, Color.Lerp(Ivory, color, 0.45f), w * 0.04f); break;
            default: Box(art, cx, cy, square, square, fill, w * 0.025f); break;
        }
        switch (icon)
        {
            case IndexIcon.Flower: FlowerIcon(art, cx, cy, square * 0.34f, color, fill); break;
            case IndexIcon.Leaf: LeafIcon(art, cx, cy, square * 0.56f, color, Color.Lerp(Ivory, color, 0.16f), w); break;
            default: IndexText(art, label, cx, cy, size, color); break;
        }
    }

    // Five round petals around a pale center, `r` from the center to the petal tips.
    private static void FlowerIcon(FaceCanvas art, float cx, float cy, float r, Color color, Color center)
    {
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72 - 90) * MathF.PI / 180;
            Disc(art, cx + MathF.Cos(a) * r * 0.58f, cy + MathF.Sin(a) * r * 0.58f, r * 0.42f, color);
        }
        Disc(art, cx, cy, r * 0.26f, center);
    }

    // A leaf pointing up-right with a pale midrib and a short stem off its lower-left tip; `size` is the leaf's box.
    private static void LeafIcon(FaceCanvas art, float cx, float cy, float size, Color color, Color vein, float w)
    {
        // Shift up-right so leaf plus stem, not the leaf alone, sit centered.
        float lx = cx + size * 0.08f, ly = cy - size * 0.08f;
        Bar(art, lx - size * 0.45f, ly + size * 0.45f, lx - size * 0.62f, ly + size * 0.62f, w * 0.02f, color);
        Teardrop(art, lx, ly, size, 0, color);
        Bar(art, lx - size * 0.3f, ly + size * 0.3f, lx + size * 0.22f, ly - size * 0.22f, w * 0.012f, vein);
    }

    // Ink-center offset of each index glyph from Gum's line-box center, as a fraction of font size (+Y is down),
    // measured from a render of IndexFont. Gum centers the line box, so lining figures sit about 6% low.
    internal static readonly IReadOnlyDictionary<string, (float X, float Y)> IndexInk = new Dictionary<string, (float X, float Y)>
    {
        ["1"] = (0.032f, 0.060f), ["2"] = (0.012f, 0.052f), ["3"] = (0.000f, 0.052f), ["4"] = (-0.004f, 0.060f),
        ["5"] = (0.008f, 0.052f), ["6"] = (0.012f, 0.052f), ["7"] = (0.016f, 0.060f), ["8"] = (0.028f, 0.052f),
        ["9"] = (0.020f, 0.056f), ["E"] = (0.040f, 0.064f), ["S"] = (0.028f, 0.056f), ["W"] = (0.008f, 0.064f),
        ["N"] = (0.044f, 0.064f), ["R"] = (0.048f, 0.064f), ["G"] = (0.020f, 0.056f), ["Wh"] = (-0.016f, 0.040f),
    };

    /// <summary>An index label whose ink, not its line box, is centered on (cx, cy).</summary>
    private static void IndexText(FaceCanvas art, string text, float cx, float cy, int size, Color color)
    {
        var (dx, dy) = IndexInk[text];
        Glyph(art, text, cx - dx * size, cy - dy * size, size * 3, size * 2, IndexFont, size, color);
    }

    private static void DrawArt(FaceCanvas art, int kind, float w, float h)
    {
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
            case Suit.Flower: DrawFlower(art, rank, w, h); break;
            case Suit.Season: DrawSeason(art, rank, w, h); break;
        }
    }

    private static readonly Color Bark = new(0x6B, 0x3E, 0x22);
    private static readonly Color Pink = new(0xE0, 0x4A, 0x6A);
    private static readonly Color Purple = new(0x7A, 0x3E, 0x9E);
    private static readonly Color Gold = new(0xE8, 0xA8, 0x1C);
    private static readonly Color DeepGreen = new(0x16, 0x5E, 0x2E);

    // A pointed leaf or petal centered `dist` from (cx, cy) at screen angle `degrees` (0 = right, Y down), pointing outward.
    private static void Petal(FaceCanvas art, float cx, float cy, float degrees, float dist, float size, Color color)
    {
        float a = degrees * MathF.PI / 180;
        // Teardrop points along its diagonal (-45 degrees at rest).
        Teardrop(art, cx + MathF.Cos(a) * dist, cy + MathF.Sin(a) * dist, size, -degrees - 45, color);
    }

    // The four flowers in the traditional painted style: plum, orchid, chrysanthemum, bamboo.
    private static void DrawFlower(FaceCanvas art, int rank, float w, float h)
    {
        switch (rank)
        {
            case 1:
                // Plum: a crooked branch with five-petal blossoms.
                Bar(art, w * 0.18f, h * 0.9f, w * 0.48f, h * 0.55f, w * 0.06f, Bark);
                Bar(art, w * 0.48f, h * 0.55f, w * 0.82f, h * 0.2f, w * 0.045f, Bark);
                Bar(art, w * 0.48f, h * 0.55f, w * 0.3f, h * 0.3f, w * 0.035f, Bark);
                foreach (var (bx, by, s) in new[] { (0.82f, 0.22f, 1f), (0.3f, 0.3f, 0.85f), (0.55f, 0.6f, 1.1f) })
                {
                    float x = bx * w, y = by * h, r = w * 0.1f * s;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i * 72 - 90) * MathF.PI / 180;
                        Disc(art, x + MathF.Cos(a) * r * 0.75f, y + MathF.Sin(a) * r * 0.75f, r * 0.55f, Pink);
                    }
                    Disc(art, x, y, r * 0.3f, Gold);
                }
                break;
            case 2:
                // Orchid: long arching leaves from one base and a few purple blooms.
                float baseX = w * 0.45f, baseY = h * 0.92f;
                foreach (var (tx, ty) in new[] { (0.1f, 0.35f), (0.3f, 0.12f), (0.88f, 0.3f), (0.68f, 0.5f) })
                {
                    float mx = (baseX + tx * w) / 2 + (tx < 0.45f ? -w * 0.06f : w * 0.06f), my = (baseY + ty * h) / 2;
                    Bar(art, baseX, baseY, mx, my, w * 0.04f, Green);
                    Bar(art, mx, my, tx * w, ty * h, w * 0.025f, Green);
                }
                foreach (var (fx, fy) in new[] { (0.62f, 0.22f), (0.45f, 0.4f) })
                    for (int i = 0; i < 3; i++)
                        Petal(art, fx * w, fy * h, -150 + i * 60, w * 0.07f, w * 0.13f, Purple);
                Disc(art, w * 0.62f, h * 0.22f, w * 0.03f, Gold);
                Disc(art, w * 0.45f, h * 0.4f, w * 0.03f, Gold);
                break;
            case 3:
                // Chrysanthemum: a full head of petals on a leafy stem.
                Bar(art, w * 0.5f, h * 0.95f, w * 0.5f, h * 0.5f, w * 0.05f, Green);
                Petal(art, w * 0.5f, h * 0.75f, 200, w * 0.14f, w * 0.18f, DeepGreen);
                Petal(art, w * 0.5f, h * 0.68f, -20, w * 0.14f, w * 0.18f, DeepGreen);
                for (int i = 0; i < 16; i++)
                    Petal(art, w * 0.5f, h * 0.36f, i * 22.5f, w * 0.17f, w * 0.15f, i % 2 == 0 ? Gold : Orange);
                Disc(art, w * 0.5f, h * 0.36f, w * 0.1f, Orange);
                break;
            default:
                // Bamboo: two jointed stalks with leaves sprouting at the joints.
                foreach (var (sx, top) in new[] { (0.38f, 0.12f), (0.64f, 0.3f) })
                {
                    Box(art, sx * w, (top + 0.95f) / 2 * h, w * 0.09f, (0.95f - top) * h, Green, w * 0.03f);
                    for (float j = top + 0.2f; j < 0.9f; j += 0.22f)
                        Box(art, sx * w, j * h, w * 0.11f, h * 0.02f, DeepGreen, h * 0.01f);
                }
                Petal(art, w * 0.38f, h * 0.32f, 200, w * 0.15f, w * 0.2f, DeepGreen);
                Petal(art, w * 0.38f, h * 0.5f, 160, w * 0.14f, w * 0.18f, DeepGreen);
                Petal(art, w * 0.64f, h * 0.5f, -20, w * 0.15f, w * 0.2f, DeepGreen);
                Petal(art, w * 0.64f, h * 0.72f, 20, w * 0.14f, w * 0.18f, DeepGreen);
                break;
        }
    }

    // The four seasons as emblems: spring sprout, summer sun, autumn leaf, winter snowflake.
    private static void DrawSeason(FaceCanvas art, int rank, float w, float h)
    {
        float cx = w * 0.5f, cy = h * 0.5f;
        switch (rank)
        {
            case 1:
                // Spring: a sprout with two leaves and a pink bud.
                Bar(art, cx, h * 0.92f, cx, h * 0.35f, w * 0.05f, Green);
                Petal(art, cx, h * 0.62f, 205, w * 0.18f, w * 0.26f, Green);
                Petal(art, cx, h * 0.52f, -25, w * 0.18f, w * 0.26f, DeepGreen);
                for (int i = 0; i < 3; i++) Petal(art, cx, h * 0.3f, -150 + i * 60, w * 0.06f, w * 0.13f, Pink);
                break;
            case 2:
                // Summer: the sun.
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30 * MathF.PI / 180, r0 = w * 0.3f, r1 = w * (i % 2 == 0 ? 0.44f : 0.39f);
                    Bar(art, cx + MathF.Cos(a) * r0, cy + MathF.Sin(a) * r0, cx + MathF.Cos(a) * r1, cy + MathF.Sin(a) * r1, w * 0.05f, Orange);
                }
                Disc(art, cx, cy, w * 0.25f, Red);
                Disc(art, cx, cy, w * 0.18f, Orange);
                break;
            case 3:
                // Autumn: a maple leaf on its stem.
                Bar(art, cx, h * 0.92f, cx, h * 0.55f, w * 0.04f, Bark);
                for (int i = 0; i < 5; i++)
                    Petal(art, cx, h * 0.48f, -90 + (i - 2) * 45, w * 0.17f, w * 0.24f, i % 2 == 0 ? Red : Orange);
                Disc(art, cx, h * 0.5f, w * 0.1f, Red);
                break;
            default:
                // Winter: a snowflake.
                for (int i = 0; i < 3; i++)
                {
                    float a = (90 + i * 60) * MathF.PI / 180, r = w * 0.4f;
                    float dx = MathF.Cos(a) * r, dy = MathF.Sin(a) * r;
                    Bar(art, cx - dx, cy - dy, cx + dx, cy + dy, w * 0.05f, Blue);
                    foreach (float sign in (float[])[-1, 1])
                    {
                        float bx = cx + sign * dx * 0.62f, by = cy + sign * dy * 0.62f;
                        foreach (float turn in (float[])[-0.6f, 0.6f])
                        {
                            float b = a + (sign > 0 ? 0 : MathF.PI) + turn;
                            Bar(art, bx, by, bx + MathF.Cos(b) * w * 0.12f, by + MathF.Sin(b) * w * 0.12f, w * 0.035f, Blue);
                        }
                    }
                }
                Disc(art, cx, cy, w * 0.06f, Blue);
                break;
        }
    }

    // Font sizes are whole pixels; a fraction of the face width keeps glyphs in scale with the tile.
    private static int Size(float w, float fraction) => (int)MathF.Round(w * fraction);

    private static Color ColorOf(char c) => c switch { 'R' => Red, 'G' => Green, _ => Blue };

    private static void DrawDots(FaceCanvas art, int rank, float w, float h)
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
    private static void Pip(FaceCanvas art, float cx, float cy, float r, Color color)
    {
        Ring(art, cx, cy, r * 0.88f, r * 0.24f, color);
        Ring(art, cx, cy, r * 0.5f, r * 0.12f, color);
        Disc(art, cx, cy, r * 0.22f, color);
    }

    // The one of dots: blue rim, a ring of green petals, a red ring and a red-and-blue center.
    private static void Medallion(FaceCanvas art, float cx, float cy, float r)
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

    private static void DrawBamboo(FaceCanvas art, int rank, float w, float h)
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
    private static void Stick(FaceCanvas art, float cx, float cy, float len, float width, float tilt, Color color)
    {
        // Parts sit `along` the stick's axis; tilting (counter-clockwise, Y down) turns that axis toward +X.
        float a = tilt * MathF.PI / 180, sin = MathF.Sin(a), cos = MathF.Cos(a);
        void Part(float along, float w, float h, Color c, float radius) =>
            Box(art, cx + along * sin, cy + along * cos, w, h, c, radius).Rotation = tilt;
        var joint = Color.Lerp(color, Color.Black, 0.35f);
        Part(0, width, len, color, width / 2);
        foreach (float k in (float[])[-1f / 6, 1f / 6])
            Part(k * len, width * 1.1f, len * 0.07f, joint, len * 0.035f);
        foreach (float k in (float[])[-1f / 3, 0, 1f / 3])
            Part(k * len, width * 0.18f, len * 0.14f, Ivory, width * 0.09f);
    }

    // The one of bamboo: a sparrow on a short perch.
    private static void DrawSparrow(FaceCanvas art, float w, float h)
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
