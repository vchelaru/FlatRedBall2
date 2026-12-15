using System.Text.Json;
using Mahjong.Logic;
using Mahjong.Rendering;
using Mahjong.Tests.Logic;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileAtlasTests
{
    // At max zoom the camera's pixels per unit is maxZoomTilePoints / tile width, and the atlas bakes at that scale.
    // If the cells don't fit the texture the layout shrinks the scale and max-zoom tiles draw upscaled (blurry).
    [Theory]
    [MemberData(nameof(LevelTests.LevelIndices), MemberType = typeof(LevelTests))]
    public void CreateLayout_EveryLevelAtMaxZoom_KeepsFullScale(int level)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        var tuning = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(content, "Data/tuning.json")), TuningJsonContext.Default.Tuning)!;
        var positions = LayoutFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Levels.LayoutPath(level)))).Positions;
        var geometry = new BoardGeometry(positions, tuning.BoardWidth, tuning.BoardMaxHeight, tuning.TileAspect, tuning.LayerLiftRatio, 0);
        float maxZoomScale = tuning.MaxZoomTilePoints / geometry.TileWidth;

        var layout = TileAtlas.CreateLayout(geometry.TileWidth - tuning.TileGap, geometry.TileHeight - tuning.TileGap, maxZoomScale);

        layout.Scale.ShouldBe(maxZoomScale);
    }
}
