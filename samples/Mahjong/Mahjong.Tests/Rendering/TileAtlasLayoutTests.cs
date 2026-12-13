using Mahjong.Logic;
using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileAtlasLayoutTests
{
    [Fact]
    public void Constructor_CellsFitAtMaxScale_UsesMaxScale()
    {
        var layout = new TileAtlasLayout(cellWidth: 100, cellHeight: 120, maxScale: 2, maxTextureSize: 2048);

        layout.Scale.ShouldBe(2f);
        layout.TextureWidth.ShouldBeLessThanOrEqualTo(2048);
        layout.TextureHeight.ShouldBeLessThanOrEqualTo(2048);
    }

    [Fact]
    public void Constructor_CellsTooBigForMaxScale_ShrinksScaleToFit()
    {
        var layout = new TileAtlasLayout(cellWidth: 300, cellHeight: 300, maxScale: 2, maxTextureSize: 2048);

        layout.Scale.ShouldBeLessThan(2f);
        int cells = (layout.TextureWidth / layout.CellPixelWidth) * (layout.TextureHeight / layout.CellPixelHeight);
        cells.ShouldBeGreaterThanOrEqualTo(TileAtlasLayout.CellCount);
        layout.TextureWidth.ShouldBeLessThanOrEqualTo(2048);
        layout.TextureHeight.ShouldBeLessThanOrEqualTo(2048);
    }

    [Fact]
    public void GetCell_EveryCell_NoOverlapAndInsideTexture()
    {
        var layout = new TileAtlasLayout(cellWidth: 132, cellHeight: 167, maxScale: 2, maxTextureSize: 2048);

        var cells = Enumerable.Range(0, TileAtlasLayout.CellCount).Select(layout.GetCell).ToList();

        foreach (var c in cells)
        {
            c.Left.ShouldBeGreaterThanOrEqualTo(0);
            c.Top.ShouldBeGreaterThanOrEqualTo(0);
            c.Right.ShouldBeLessThanOrEqualTo(layout.TextureWidth);
            c.Bottom.ShouldBeLessThanOrEqualTo(layout.TextureHeight);
        }
        for (int i = 0; i < cells.Count; i++)
            for (int j = i + 1; j < cells.Count; j++)
                cells[i].Intersects(cells[j]).ShouldBeFalse($"cells {i} and {j}");
    }

    [Fact]
    public void CellIndices_FacesBodiesHighlightsAndDim_AreDistinct()
    {
        var indices = Enumerable.Range(0, TileKinds.Count).Select(TileAtlasLayout.FaceCell)
            .Concat([TileAtlasLayout.BodyCell(TileLook.None), TileAtlasLayout.BodyCell(TileLook.Selected), TileAtlasLayout.BodyCell(TileLook.Hovered)])
            .Concat([TileAtlasLayout.HighlightCell(TileLook.Selected)!.Value, TileAtlasLayout.HighlightCell(TileLook.Hinted)!.Value, TileAtlasLayout.HighlightCell(TileLook.Hovered)!.Value])
            .Append(TileAtlasLayout.DimCell)
            .ToList();

        indices.Distinct().Count().ShouldBe(indices.Count);
        indices.Count.ShouldBe(TileAtlasLayout.CellCount);
        indices.Max().ShouldBe(TileAtlasLayout.CellCount - 1);
    }

    [Fact]
    public void BodyCell_Hinted_SharesTheUnhighlightedBody()
    {
        // The Hinted state changes only the outline, so it reuses the plain body.
        TileAtlasLayout.BodyCell(TileLook.Hinted).ShouldBe(TileAtlasLayout.BodyCell(TileLook.None));
        TileAtlasLayout.HighlightCell(TileLook.None).ShouldBeNull();
    }
}
