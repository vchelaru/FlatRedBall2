using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class LayoutFileTests
{
    [Fact]
    public void Parse_Json_ReadsNameAndPositions()
    {
        var json = """{ "name": "Test", "tiles": [ { "x": 0, "y": 0, "layer": 0 }, { "x": 1, "y": 3, "layer": 2 } ] }""";

        var layout = LayoutFile.Parse(json);

        layout.Name.ShouldBe("Test");
        layout.Positions.ShouldBe([new TilePosition(0, 0, 0), new TilePosition(1, 3, 2)]);
    }
}
