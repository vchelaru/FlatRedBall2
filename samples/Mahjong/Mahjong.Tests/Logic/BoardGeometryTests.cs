using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class BoardGeometryTests
{
    // Two columns, one row, plus a tile on layer 1 over the left cell.
    private static readonly TilePosition[] TwoByOne =
        [new(0, 0, 0), new(2, 0, 0), new(0, 0, 1)];

    [Fact]
    public void BaseGrid_SpansBoardWidth_FacesPlusOneSlab_WhenHeightAllows()
    {
        // Two faces plus the right tile's slab: 2 * 0.75w + 0.25w = 1.75w = 500.
        var g = new BoardGeometry(TwoByOne, boardWidth: 500, boardMaxHeight: 1000, tileAspect: 1.2f, layerLiftRatio: 0.25f, centerY: 0);

        g.TileWidth.ShouldBe(285.714f, 0.001);
        g.TileHeight.ShouldBe(g.TileWidth * 1.2f, 0.001);
        g.FaceWidth.ShouldBe(g.TileWidth - g.LayerLift, 0.001);
        g.FaceHeight.ShouldBe(g.TileHeight - g.LayerLift, 0.001);
        float right = g.TopLeft(new TilePosition(2, 0, 0)).Left + g.TileWidth;
        (right - g.TopLeft(new TilePosition(0, 0, 0)).Left).ShouldBe(500, 0.001);
    }

    [Fact]
    public void BaseGrid_ShrinksToFitHeight_WhenRowsWouldOverflow()
    {
        TilePosition[] tall = [new(0, 0, 0), new(0, 2, 0), new(0, 4, 0), new(0, 6, 0)];

        // Four faces plus the bottom slab: 4 * 0.75w + 0.25w = 3.25w = 325.
        var g = new BoardGeometry(tall, boardWidth: 600, boardMaxHeight: 325, tileAspect: 1f, layerLiftRatio: 0.25f, centerY: 0);

        g.TileWidth.ShouldBe(100, 0.001);
    }

    [Fact]
    public void Cells_StepByTheFace_SoEachTileCoversTheSlabOfItsLeftAndUpperNeighbor()
    {
        TilePosition[] grid = [new(0, 0, 0), new(2, 0, 0), new(0, 2, 0), new(1, 2, 0)];
        var g = new BoardGeometry(grid, boardWidth: 600, boardMaxHeight: 1000, tileAspect: 1.1f, layerLiftRatio: 0.12f, centerY: 0);

        var origin = g.TopLeft(new TilePosition(0, 0, 0));
        (g.TopLeft(new TilePosition(2, 0, 0)).Left - origin.Left).ShouldBe(g.FaceWidth, 0.001);
        (origin.Top - g.TopLeft(new TilePosition(0, 2, 0)).Top).ShouldBe(g.FaceHeight, 0.001);
        (g.TopLeft(new TilePosition(1, 2, 0)).Left - origin.Left).ShouldBe(g.FaceWidth / 2, 0.001);
    }

    [Fact]
    public void BaseGrid_IsCenteredOnZeroAndCenterY()
    {
        TilePosition[] grid = [new(0, 0, 0), new(2, 2, 0)];
        var g = new BoardGeometry(grid, boardWidth: 600, boardMaxHeight: 1000, tileAspect: 1f, layerLiftRatio: 0.1f, centerY: 20);

        var topLeft = g.TopLeft(new TilePosition(0, 0, 0));
        var bottomRight = g.TopLeft(new TilePosition(2, 2, 0));
        (topLeft.Left + bottomRight.Left + g.TileWidth).ShouldBe(0, 0.001);
        (topLeft.Top + bottomRight.Top - g.TileHeight).ShouldBe(40, 0.001);
    }

    [Theory]
    // Each case: a neighbor whose face covers the slab of the tile at (10, 10), so it draws later.
    [InlineData(12, 10)] // right
    [InlineData(10, 12)] // below
    [InlineData(12, 12)] // below right
    [InlineData(12, 9)] // right, half a row up
    [InlineData(9, 12)] // below, half a column left
    public void DrawOrder_NeighborCoveringTheSlab_DrawsLater(int x, int y)
    {
        BoardGeometry.DrawOrder(new TilePosition(x, y, 0)).ShouldBeGreaterThan(BoardGeometry.DrawOrder(new TilePosition(10, 10, 0)));
    }

    [Theory]
    // Each case: a neighbor whose slab the tile at (10, 10) covers, so it draws earlier.
    [InlineData(8, 11)] // left, half a row down
    [InlineData(11, 8)] // above, half a column right
    public void DrawOrder_NeighborWhoseSlabIsCovered_DrawsEarlier(int x, int y)
    {
        BoardGeometry.DrawOrder(new TilePosition(x, y, 0)).ShouldBeLessThan(BoardGeometry.DrawOrder(new TilePosition(10, 10, 0)));
    }

    [Fact]
    public void DrawOrder_HigherLayer_DrawsOverEveryLowerLayerTile()
    {
        BoardGeometry.DrawOrder(new TilePosition(0, 0, 1)).ShouldBeGreaterThan(BoardGeometry.DrawOrder(new TilePosition(40, 20, 0)));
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

        g.LayerLift.ShouldBe(0.1f * g.TileWidth, 0.001);
        lifted.Left.ShouldBe(baseCell.Left - 2 * g.LayerLift, 0.001);
        lifted.Top.ShouldBe(baseCell.Top + 2 * g.LayerLift, 0.001);
    }
}
