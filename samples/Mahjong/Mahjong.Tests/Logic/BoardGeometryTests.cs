using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class BoardGeometryTests
{
    // Two columns, one row, plus a tile on layer 1 over the left cell.
    private static readonly TilePosition[] TwoByOne =
        [new(0, 0, 0), new(2, 0, 0), new(0, 0, 1)];

    [Fact]
    public void TileWidth_FillsBoardWidth_WhenHeightAllows()
    {
        var g = new BoardGeometry(TwoByOne, boardWidth: 600, boardMaxHeight: 1000, tileAspect: 1.2f, layerLiftRatio: 0.1f, centerY: 0);

        g.TileWidth.ShouldBe(300);
        g.TileHeight.ShouldBe(360, 0.001);
    }

    [Fact]
    public void TileWidth_ShrinksToFitHeight_WhenRowsWouldOverflow()
    {
        TilePosition[] tall = [new(0, 0, 0), new(0, 2, 0), new(0, 4, 0), new(0, 6, 0)];

        var g = new BoardGeometry(tall, boardWidth: 600, boardMaxHeight: 400, tileAspect: 1f, layerLiftRatio: 0, centerY: 0);

        g.TileWidth.ShouldBe(100);
    }

    [Fact]
    public void TopLeft_StepsOneTilePerCell_AndCentersTheBaseGrid()
    {
        var g = new BoardGeometry(TwoByOne, boardWidth: 600, boardMaxHeight: 1000, tileAspect: 1f, layerLiftRatio: 0.1f, centerY: 20);

        g.TopLeft(new TilePosition(0, 0, 0)).ShouldBe((-300f, 170f));
        g.TopLeft(new TilePosition(2, 0, 0)).ShouldBe((0f, 170f));
    }

    [Fact]
    public void LayerShade_TopLayerIsUnshaded_EachLayerBelowDarkerByTheStep()
    {
        BoardGeometry.LayerShade(layer: 4, topLayer: 4, step: 0.05f).ShouldBe(1f);
        BoardGeometry.LayerShade(layer: 0, topLayer: 4, step: 0.05f).ShouldBe(0.8f, 0.0001);
    }

    [Fact]
    public void TopLeft_UpperLayer_SitsOnItsCellLiftedUpAndLeft()
    {
        var g = new BoardGeometry(TwoByOne, boardWidth: 600, boardMaxHeight: 1000, tileAspect: 1f, layerLiftRatio: 0.1f, centerY: 0);

        var baseCell = g.TopLeft(new TilePosition(0, 0, 0));
        var lifted = g.TopLeft(new TilePosition(0, 0, 2));

        lifted.Left.ShouldBe(baseCell.Left - 2 * 0.1f * 300, 0.001);
        lifted.Top.ShouldBe(baseCell.Top + 2 * 0.1f * 300, 0.001);
    }
}
