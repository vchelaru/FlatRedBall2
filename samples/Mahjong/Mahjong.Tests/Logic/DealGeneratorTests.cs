using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class DealGeneratorTests
{
    // 6x4 base, a 3x3 layer at half offsets over its left part, a 2x2 layer, one cap = 38 tiles.
    internal static List<TilePosition> Pyramid()
    {
        var list = new List<TilePosition>();
        for (int x = 0; x < 6; x++) for (int y = 0; y < 4; y++) list.Add(new(x * 2, y * 2, 0));
        for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++) list.Add(new(x * 2 + 1, y * 2 + 1, 1));
        for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) list.Add(new(x * 2 + 2, y * 2 + 2, 2));
        list.Add(new(3, 3, 3));
        return list;
    }

    [Fact]
    public void Generate_ManySeeds_SolutionReplaysToWin()
    {
        var positions = Pyramid();

        for (int seed = 0; seed < 200; seed++)
        {
            var deal = DealGenerator.Generate(positions, seed);
            var board = new Board(positions, deal.Kinds);

            foreach (var (a, b) in deal.Solution)
            {
                board.Tap(a).ShouldBe(TapResult.Selected, $"seed {seed}");
                board.Tap(b).ShouldBe(TapResult.Matched, $"seed {seed}");
            }
            board.IsWon.ShouldBeTrue();
        }
    }

    [Fact]
    public void Generate_SameSeed_SameDeal()
    {
        var positions = Pyramid();

        DealGenerator.Generate(positions, 42).Kinds.ShouldBe(DealGenerator.Generate(positions, 42).Kinds);
    }
}

public class StarterLayoutTests
{
    [Fact]
    public void Generate_StarterLayoutFile_IsDealableAcrossSeeds()
    {
        var layout = LayoutFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content/Data/starter.layout.json")));

        layout.Positions.Count.ShouldBe(78);
        for (int seed = 0; seed < 50; seed++)
        {
            var deal = DealGenerator.Generate(layout.Positions, seed);
            var board = new Board(layout.Positions, deal.Kinds);
            foreach (var (a, b) in deal.Solution) { board.Tap(a); board.Tap(b).ShouldBe(TapResult.Matched); }
            board.IsWon.ShouldBeTrue();
        }
    }

    [Fact]
    public void StarterLayout_IsSixWide_AndEveryUpperTileSitsSquarelyOnALowerOne()
    {
        var layout = LayoutFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content/Data/starter.layout.json")));
        var slots = layout.Positions.ToHashSet();

        layout.Positions.Where(p => p.Layer == 0).Select(p => p.X).Distinct().Count().ShouldBe(6);
        foreach (var p in layout.Positions)
        {
            (p.X % 2, p.Y % 2).ShouldBe((0, 0), $"{p} is off the whole-cell grid");
            if (p.Layer > 0) slots.ShouldContain(p with { Layer = p.Layer - 1 }, $"{p} has no tile under it");
        }
    }
}
