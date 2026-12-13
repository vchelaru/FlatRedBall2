using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class VisibleOutlineTests
{
    // Rects are (Left, Bottom, Right, Top), Y up. Edges come back as (X1, Y1, X2, Y2, Inside) with X1 <= X2, Y1 <= Y2.

    [Fact]
    public void Trace_NoOverlap_ReturnsTheFourTileEdges()
    {
        var tile = new OutlineRect(0, 0, 10, 12);

        var edges = VisibleOutline.Trace(tile, [new OutlineRect(20, 0, 30, 12)]);

        edges.ShouldBe([
            new OutlineEdge(0, 0, 10, 0, OutlineSide.Up),
            new OutlineEdge(0, 12, 10, 12, OutlineSide.Down),
            new OutlineEdge(0, 0, 0, 12, OutlineSide.Right),
            new OutlineEdge(10, 0, 10, 12, OutlineSide.Left),
        ], ignoreOrder: true);
    }

    [Fact]
    public void Trace_CoverAcrossBottom_RaisesTheBottomEdge()
    {
        var tile = new OutlineRect(0, 0, 10, 12);
        var rowBelow = new OutlineRect(-5, -10, 15, 3);

        var edges = VisibleOutline.Trace(tile, [rowBelow]);

        edges.ShouldBe([
            new OutlineEdge(0, 3, 10, 3, OutlineSide.Up),
            new OutlineEdge(0, 12, 10, 12, OutlineSide.Down),
            new OutlineEdge(0, 3, 0, 12, OutlineSide.Right),
            new OutlineEdge(10, 3, 10, 12, OutlineSide.Left),
        ], ignoreOrder: true);
    }

    [Fact]
    public void Trace_CoverOnBottomRightCorner_TurnsAlongTheCoverEdges()
    {
        var tile = new OutlineRect(0, 0, 10, 12);
        var corner = new OutlineRect(6, -5, 20, 3);

        var edges = VisibleOutline.Trace(tile, [corner]);

        edges.ShouldBe([
            new OutlineEdge(0, 0, 6, 0, OutlineSide.Up),
            new OutlineEdge(6, 3, 10, 3, OutlineSide.Up),
            new OutlineEdge(0, 12, 10, 12, OutlineSide.Down),
            new OutlineEdge(0, 0, 0, 12, OutlineSide.Right),
            new OutlineEdge(6, 0, 6, 3, OutlineSide.Left),
            new OutlineEdge(10, 3, 10, 12, OutlineSide.Left),
        ], ignoreOrder: true);
    }

    [Fact]
    public void Trace_FullyCovered_ReturnsNoEdges()
    {
        var tile = new OutlineRect(0, 0, 10, 12);

        VisibleOutline.Trace(tile, [new OutlineRect(-1, -1, 11, 13)]).ShouldBeEmpty();
    }
}
