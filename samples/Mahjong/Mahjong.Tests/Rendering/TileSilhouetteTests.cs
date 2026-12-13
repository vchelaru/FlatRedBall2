using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileSilhouetteTests
{
    // Rects are (Left, Bottom, Right, Top), Y up; a tile's face has its top-left at the tile's position.

    [Fact]
    public void Rects_FaceAtThePosition_SlabTheSameSizeDownAndRightByTheDepth()
    {
        var rects = TileSilhouette.Rects(x: 10, y: 20, faceWidth: 40, faceHeight: 50, depth: 6);

        rects.ShouldBe([new OutlineRect(10, -30, 50, 20), new OutlineRect(16, -36, 56, 14)]);
    }

    [Fact]
    public void FaceOutline_RightNeighborCoversOnlyTheSlab_FaceKeepsAllFourEdges()
    {
        var face = new OutlineRect(0, -50, 40, 0);
        var neighbor = TileSilhouette.Rects(x: 40, y: 0, faceWidth: 40, faceHeight: 50, depth: 6);

        VisibleOutline.Trace(face, neighbor).Count.ShouldBe(4);
    }

    [Fact]
    public void FaceOutline_TileOnTheLayerAbove_CutsTheFaceByItsSlabToo()
    {
        // An upper-layer tile half a cell left (minus the layer lift): its face and slab cover the face's left half.
        var face = new OutlineRect(0, -50, 40, 0);
        var upper = TileSilhouette.Rects(x: -26, y: 6, faceWidth: 40, faceHeight: 50, depth: 6);

        var edges = VisibleOutline.Trace(face, upper);

        // Visible part starts where the upper tile's slab ends: x = -26 + 6 + 40 = 20.
        edges.Min(e => e.X1).ShouldBe(20f);
    }
}
