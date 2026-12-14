using System.Xml.Linq;
using Shouldly;

namespace Mahjong.Tests;

public class FontRangeTests
{
    // Every Chinese character TileFaces draws. Gum bakes only the project's FontRanges, and a character outside
    // them draws as nothing (the CJK subset font has no '?' to fall back to).
    private const string TileGlyphs = "一二三四伍六七八九萬東南西北中發";

    // The only non-ASCII character the HUD draws (the stats line's separator).
    private const string HudExtraGlyphs = "·";

    [Fact]
    public void ProjectFontRanges_CoverEveryTileGlyph()
    {
        foreach (var c in TileGlyphs)
            Covers(c).ShouldBeTrue($"'{c}' (U+{(int)c:X4}) is missing from FontRanges");
    }

    [Fact]
    public void ProjectFontRanges_CoverAsciiAndHudGlyphs()
    {
        for (char c = ' '; c <= '~'; c++)
            Covers(c).ShouldBeTrue($"'{c}' is missing from FontRanges");
        foreach (var c in HudExtraGlyphs)
            Covers(c).ShouldBeTrue($"'{c}' (U+{(int)c:X4}) is missing from FontRanges");
    }

    // Every font build rasterizes every code point in FontRanges, and on web that is most of each build's time,
    // so the ranges hold only what the game draws (no Latin-1 block).
    [Fact]
    public void ProjectFontRanges_HoldOnlyDrawnGlyphs()
    {
        int count = Ranges().Sum(r => r.End - r.Start + 1);
        count.ShouldBe(95 + HudExtraGlyphs.Length + TileGlyphs.Length);
    }

    private static bool Covers(char c) => Ranges().Any(r => c >= r.Start && c <= r.End);

    private static List<(int Start, int End)> Ranges()
    {
        var gumx = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Content/GumProject/GumProject.gumx"));
        return gumx.Root!.Element("FontRanges")!.Value.Split(',')
            .Select(part => part.Split('-').Select(int.Parse).ToArray())
            .Select(p => (Start: p[0], End: p[^1]))
            .ToList();
    }
}
