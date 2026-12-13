using System.Xml.Linq;
using Shouldly;

namespace Mahjong.Tests;

public class FontRangeTests
{
    // Every Chinese character TileFaces draws. Gum bakes only the project's FontRanges, and a character outside
    // them draws as nothing (the CJK subset font has no '?' to fall back to).
    private const string TileGlyphs = "一二三四伍六七八九萬東南西北中發";

    [Fact]
    public void ProjectFontRanges_CoverEveryTileGlyph()
    {
        var gumx = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Content/GumProject/GumProject.gumx"));
        var ranges = gumx.Root!.Element("FontRanges")!.Value.Split(',')
            .Select(part => part.Split('-').Select(int.Parse).ToArray())
            .Select(p => (Start: p[0], End: p[^1]))
            .ToList();

        foreach (var c in TileGlyphs)
            ranges.Any(r => c >= r.Start && c <= r.End).ShouldBeTrue($"'{c}' (U+{(int)c:X4}) is missing from FontRanges");
    }
}
