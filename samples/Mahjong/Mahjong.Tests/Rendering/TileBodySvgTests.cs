using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Mahjong.Components;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileBodySvgTests
{
    private static string ContentPath(string relative) => Path.Combine(AppContext.BaseDirectory, "Content", relative);

    // The body SVG is stretched to the tile's full size, so a viewBox of another aspect would bend its corners
    // away from the Face rectangle drawn over it.
    [Fact]
    public void BodySvg_Ships_WithTheTileAspectFromTuning()
    {
        var svgPath = ContentPath(Path.Combine("GumProject", TileGum.BodySourceFile));
        File.Exists(svgPath).ShouldBeTrue(svgPath);
        var tuning = JsonSerializer.Deserialize(File.ReadAllText(ContentPath("Data/tuning.json")), TuningJsonContext.Default.Tuning)!;

        var viewBox = XDocument.Load(svgPath).Root!.Attribute("viewBox")!.Value
            .Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();

        (viewBox[3] / viewBox[2]).ShouldBe(tuning.TileAspect, tolerance: 0.001f);
    }
}
