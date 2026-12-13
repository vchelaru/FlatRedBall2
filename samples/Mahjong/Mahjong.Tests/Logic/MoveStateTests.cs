using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class MoveStateTests
{
    [Fact]
    public void GetMoveState_FreeMatchingPair_HasMoves()
    {
        var board = new Board([new(0, 0, 0), new(2, 0, 0)], [4, 4]);

        board.GetMoveState(new Random(1)).ShouldBe(MoveState.HasMoves);
    }

    [Fact]
    public void GetMoveState_AllRemoved_Won()
    {
        var board = new Board([new(0, 0, 0), new(2, 0, 0)], [4, 4]);
        board.Tap(0);
        board.Tap(1);

        board.GetMoveState(new Random(1)).ShouldBe(MoveState.Won);
    }

    [Fact]
    public void GetMoveState_NoFreePairButRedealable_NoMovesCanShuffle()
    {
        // A B A B in a row: only the ends are free, and they differ. A re-deal can make the ends match.
        var board = new Board([new(0, 0, 0), new(2, 0, 0), new(4, 0, 0), new(6, 0, 0)], [1, 2, 1, 2]);

        board.GetMoveState(new Random(1)).ShouldBe(MoveState.NoMovesCanShuffle);
    }

    [Fact]
    public void GetMoveState_StackedPair_NoMovesCannotShuffle()
    {
        // Two tiles stacked: the bottom is never free while the top is there, so no deal clears them.
        var board = new Board([new(0, 0, 0), new(0, 0, 1)], [5, 5]);

        board.GetMoveState(new Random(1)).ShouldBe(MoveState.NoMovesCannotShuffle);
    }

    [Fact]
    public void GetMoveState_DoesNotChangeFaces()
    {
        var board = new Board([new(0, 0, 0), new(2, 0, 0), new(4, 0, 0), new(6, 0, 0)], [1, 2, 1, 2]);

        board.GetMoveState(new Random(1));

        Enumerable.Range(0, 4).Select(board.GetKind).ShouldBe([1, 2, 1, 2]);
    }
}
