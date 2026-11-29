using FlatRedBall2.Math;
using IGB4.Logic;
using System.Numerics;
using Shouldly;

namespace IGB4.Tests.Logic;

public class BallGridTests
{
    private const float Radius = 20f;

    [Fact]
    public void ColumnCount_OddRow_IsOneLessThanWidth()
    {
        var grid = new BallGrid(12, Radius);

        grid.ColumnCount(0).ShouldBe(12);
        grid.ColumnCount(1).ShouldBe(11);
        grid.ColumnCount(-1).ShouldBe(11);
    }

    [Fact]
    public void GetLocalPosition_NeighboringBalls_AreOneDiameterApart()
    {
        var grid = new BallGrid(12, Radius);

        var sameRow = grid.GetLocalPosition(BallGrid.CellAt(0, 1)) - grid.GetLocalPosition(BallGrid.CellAt(0, 0));
        var rowAbove = grid.GetLocalPosition(BallGrid.CellAt(1, 0)) - grid.GetLocalPosition(BallGrid.CellAt(0, 0));

        sameRow.Length().ShouldBe(40f, tolerance: 0.01f);
        rowAbove.Length().ShouldBe(40f, tolerance: 0.01f);
        // Odd rows sit half a ball to the right, so column 0 of row 1 is up-right of column 0 of row 0.
        rowAbove.X.ShouldBe(20f, tolerance: 0.01f);
        rowAbove.Y.ShouldBeGreaterThan(0f);
    }

    [Fact]
    public void FindAttachCell_ShotJustBelowABall_SnapsToEmptyCellUnderIt()
    {
        var grid = new BallGrid(12, Radius);
        var anchor = BallGrid.CellAt(0, 5);
        grid.Set(anchor, 0);
        var below = grid.GetLocalPosition(anchor) - new Vector2(4f, 34f);

        var cell = grid.FindAttachCell(below);

        cell.ShouldNotBeNull();
        cell.Value.R.ShouldBe(-1);
        grid.Cells.ContainsKey(cell.Value).ShouldBeFalse();
    }

    [Fact]
    public void FindAttachCell_PastTheWall_StaysInBounds()
    {
        var grid = new BallGrid(12, Radius);
        // Far left edge of an odd row: column -1 would be out of bounds.
        var leftOfRow = grid.GetLocalPosition(BallGrid.CellAt(1, 0)) - new Vector2(30f, 0f);

        var cell = grid.FindAttachCell(leftOfRow);

        cell.ShouldNotBeNull();
        grid.IsInBounds(cell.Value).ShouldBeTrue();
    }

    [Fact]
    public void Attach_ThirdSameColor_RemovesMatchedGroup()
    {
        var grid = new BallGrid(12, Radius);
        grid.AddRow(0, () => 1);
        grid.Set(BallGrid.CellAt(-1, 3), 2);
        grid.Set(BallGrid.CellAt(-1, 4), 2);

        var resolution = grid.Attach(BallGrid.CellAt(-1, 5), 2);

        resolution.IsMatch.ShouldBeTrue();
        resolution.Matched.Count.ShouldBe(3);
        grid.Cells.ContainsKey(BallGrid.CellAt(-1, 3)).ShouldBeFalse();
    }

    [Fact]
    public void Attach_TwoSameColor_OnlyAttaches()
    {
        var grid = new BallGrid(12, Radius);
        grid.AddRow(0, () => 1);
        grid.Set(BallGrid.CellAt(-1, 3), 2);

        var resolution = grid.Attach(BallGrid.CellAt(-1, 4), 2);

        resolution.IsMatch.ShouldBeFalse();
        grid.Cells.Count.ShouldBe(14);
    }

    [Fact]
    public void Attach_MatchCutsOffBallsBelow_RemovesThemAsUnconnected()
    {
        var grid = new BallGrid(12, Radius);
        grid.AddRow(0, () => 1);
        // Two red balls hang under the ceiling row; a blue hangs below them only.
        var redA = BallGrid.CellAt(-1, 4);
        grid.Set(redA, 2);
        grid.Set(BallGrid.CellAt(-1, 5), 2);
        var blue = BallGrid.CellAt(-2, 5);
        grid.Set(blue, 3);

        // Row 0 stays the top row, so the hanging blue only connects through the reds.
        var resolution = grid.Attach(BallGrid.CellAt(-1, 6), 2);

        resolution.Matched.Count.ShouldBe(3);
        resolution.Unconnected.ShouldContain(new GridBall(blue, 3));
        grid.Cells.ContainsKey(blue).ShouldBeFalse();
    }

    [Fact]
    public void RemoveUnconnected_BallsTouchingTopRow_AreKept()
    {
        var grid = new BallGrid(12, Radius);
        grid.AddRow(0, () => 1);
        grid.Set(BallGrid.CellAt(-1, 0), 2);

        grid.RemoveUnconnected().ShouldBeEmpty();
    }

    [Fact]
    public void AnyBallWithin_BallTouchingShooter_ReturnsTrue()
    {
        var grid = new BallGrid(12, Radius);
        var cell = new HexCoordinate(0, 0);
        grid.Set(cell, 0);
        var shooter = grid.GetLocalPosition(cell) - new Vector2(0f, 50f);

        grid.AnyBallWithin(shooter, Radius + 32f).ShouldBeTrue();
        grid.AnyBallWithin(shooter, Radius + 20f).ShouldBeFalse();
    }
}
