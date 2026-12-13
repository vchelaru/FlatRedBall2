using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class ShuffleTests
{
    [Fact]
    public void Shuffle_AfterSomeMatches_KeepsKindsAndStaysSolvable()
    {
        var positions = DealGeneratorTests.Pyramid();
        var deal = DealGenerator.Generate(positions, 7);
        var board = new Board(positions, deal.Kinds);
        for (int i = 0; i < 4; i++)
        {
            board.Tap(deal.Solution[i].A);
            board.Tap(deal.Solution[i].B);
        }
        var before = Enumerable.Range(0, board.Count).Where(i => !board.IsRemoved(i)).Select(board.GetKind).Order().ToList();

        var solution = board.Shuffle(new Random(3));

        solution.ShouldNotBeNull();
        Enumerable.Range(0, board.Count).Where(i => !board.IsRemoved(i)).Select(board.GetKind).Order().ShouldBe(before);
        foreach (var (a, b) in solution)
        {
            board.Tap(a);
            board.Tap(b).ShouldBe(TapResult.Matched);
        }
        board.IsWon.ShouldBeTrue();
    }
}
