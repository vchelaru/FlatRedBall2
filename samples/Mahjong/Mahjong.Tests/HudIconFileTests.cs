using System.Xml.Linq;
using Shouldly;

namespace Mahjong.Tests;

public class HudIconFileTests
{
    private static string GumProjectPath(string relative) => Path.Combine(AppContext.BaseDirectory, "Content/GumProject", relative);

    // SvgRuntime has no tint on KNI, so each icon's color lives in its SVG. Lucide ships stroke="currentColor",
    // which nothing resolves here.
    [Theory]
    [InlineData(HudIcon.Pause)]
    [InlineData(HudIcon.Settings)]
    [InlineData(HudIcon.Hint)]
    [InlineData(HudIcon.Undo)]
    [InlineData(HudIcon.Shuffle)]
    public void EveryIcon_HasAShippedSvg_StrokedInTheIconGreen(HudIcon icon)
    {
        var path = GumProjectPath(Icons.SourceFile(icon));

        File.Exists(path).ShouldBeTrue(path);
        XDocument.Load(path).Root!.Attribute("stroke")!.Value.ShouldBe(Icons.Green);
    }

    [Fact]
    public void LucideLicense_ShipsBesideTheIcons() =>
        File.ReadAllText(GumProjectPath("Icons/LICENSE")).ShouldContain("ISC License");
}
