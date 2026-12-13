using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class BoardTests
{
    private static Board Create(int[] kinds, params TilePosition[] positions) => new(positions, kinds);

    [Fact]
    public void IsFree_TileBetweenTwoNeighbors_ReturnsFalse()
    {
        var board = Create([0, 1, 2], new(0, 0, 0), new(2, 0, 0), new(4, 0, 0));

        board.IsFree(1).ShouldBeFalse();
        board.IsFree(0).ShouldBeTrue();
        board.IsFree(2).ShouldBeTrue();
    }

    [Fact]
    public void IsFree_UpperTileAtHalfOffsetOverlapsFootprint_ReturnsFalse()
    {
        // Upper tile sits one half-unit right and down: it still overlaps the lower tile's 2x2 footprint.
        var board = Create([0, 1], new(0, 0, 0), new(1, 1, 1));

        board.IsFree(0).ShouldBeFalse();
        board.IsFree(1).ShouldBeTrue();
    }

    [Fact]
    public void IsFree_NeighborsHalfRowOffsetOnBothSides_ReturnsFalse()
    {
        // Brick layout: left neighbor half a row up, right neighbor half a row down; both touch an edge.
        var board = Create([0, 1, 2], new(0, 1, 0), new(2, 0, 0), new(4, 1, 0));
        var notTouching = Create([0, 1], new(2, 0, 0), new(4, 2, 0));

        board.IsFree(1).ShouldBeFalse();
        notTouching.IsFree(0).ShouldBeTrue();
    }

    [Fact]
    public void Tap_MatchingFreeTiles_RemovesBoth()
    {
        var board = Create([5, 5, 7], new(0, 0, 0), new(0, 4, 0), new(6, 0, 0));

        board.Tap(0).ShouldBe(TapResult.Selected);
        board.Tap(1).ShouldBe(TapResult.Matched);

        board.IsRemoved(0).ShouldBeTrue();
        board.IsRemoved(1).ShouldBeTrue();
        board.RemainingCount.ShouldBe(1);
        board.SelectedIndex.ShouldBeNull();
    }

    [Fact]
    public void Tap_BlockedOrNonMatching_DoesNotRemove()
    {
        var board = Create([5, 6, 5], new(0, 0, 0), new(2, 0, 0), new(4, 0, 0));

        board.Tap(1).ShouldBe(TapResult.Blocked);
        board.Tap(0).ShouldBe(TapResult.Selected);
        board.Tap(0).ShouldBe(TapResult.Deselected);
        board.Tap(0);
        board.Tap(2).ShouldBe(TapResult.Matched);
        board.Tap(1).ShouldBe(TapResult.Selected);
    }

    [Fact]
    public void Tap_NonMatchingFreeTile_ChangesSelection()
    {
        var board = Create([5, 6], new(0, 0, 0), new(0, 4, 0));

        board.Tap(0);
        board.Tap(1).ShouldBe(TapResult.SelectionChanged);
        board.SelectedIndex.ShouldBe(1);
    }

    [Fact]
    public void Undo_AfterMatch_RestoresPair()
    {
        var board = Create([5, 5], new(0, 0, 0), new(0, 4, 0));
        board.Tap(0);
        board.Tap(1);

        board.Undo().ShouldBe((0, 1));

        board.RemainingCount.ShouldBe(2);
        board.IsRemoved(0).ShouldBeFalse();
        board.Undo().ShouldBeNull();
    }

    [Fact]
    public void FindAvailablePair_OnlyFreePairCounts()
    {
        // Kind 3 at index 0 is covered by index 2, so the only free pair is kind 4.
        var board = Create([3, 3, 4, 4], new(0, 0, 0), new(6, 0, 0), new(0, 0, 1), new(6, 4, 0));

        board.FindAvailablePair().ShouldBe((2, 3));
        board.AvailableMoveCount.ShouldBe(1);
    }

    [Fact]
    public void Tap_TwoDifferentFlowers_Match()
    {
        // Plum = 34, chrysanthemum = 36.
        var board = Create([34, 36], new(0, 0, 0), new(6, 0, 0));

        board.Tap(0);

        board.Tap(1).ShouldBe(TapResult.Matched);
    }

    [Fact]
    public void FindAvailablePair_FlowerAndSeasonOnly_NoMove()
    {
        // Plum = 34, spring = 38: both bonus tiles, different groups.
        var board = Create([34, 38], new(0, 0, 0), new(6, 0, 0));

        board.FindAvailablePair().ShouldBeNull();
        board.AvailableMoveCount.ShouldBe(0);
    }

    [Fact]
    public void FindAvailablePair_TwoDifferentSeasons_IsAMove()
    {
        // Summer = 39, winter = 41.
        var board = Create([39, 41], new(0, 0, 0), new(6, 0, 0));

        board.FindAvailablePair().ShouldBe((0, 1));
        board.AvailableMoveCount.ShouldBe(1);
    }
}
