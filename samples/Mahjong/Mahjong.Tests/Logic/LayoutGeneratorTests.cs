using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class LayoutGeneratorTests
{
    public static TheoryData<LayoutShape, int> ShapesAndDifficulties()
    {
        var data = new TheoryData<LayoutShape, int>();
        foreach (var shape in Enum.GetValues<LayoutShape>())
            for (int difficulty = 1; difficulty <= 3; difficulty++)
                data.Add(shape, difficulty);
        return data;
    }

    [Theory]
    [MemberData(nameof(ShapesAndDifficulties))]
    public void Generate_MeetsEveryLayoutRule(LayoutShape shape, int difficulty)
    {
        for (int seed = 0; seed < 3; seed++)
        {
            var positions = LayoutGenerator.Generate(shape, difficulty, seed).Positions;
            var slots = positions.ToHashSet();

            positions.Count.ShouldBeInRange(LayoutGenerator.MinTiles, LayoutGenerator.MaxTiles);
            (positions.Count % 2).ShouldBe(0);
            slots.Count.ShouldBe(positions.Count, "duplicate slot");
            positions.Max(p => p.Layer).ShouldBe(difficulty, $"{shape} d{difficulty} seed {seed} layer count");
            positions.Min(p => p.X).ShouldBe(0);
            positions.Max(p => p.X).ShouldBe(2 * (LayoutGenerator.Columns - 1));
            foreach (var p in positions)
            {
                (p.X % 2, p.Y % 2).ShouldBe((0, 0), $"{p} is off the whole-cell grid");
                slots.ShouldContain(p with { X = 2 * (LayoutGenerator.Columns - 1) - p.X }, $"{p} has no mirror");
                if (p.Layer > 0) slots.ShouldContain(p with { Layer = p.Layer - 1 }, $"{p} has no tile under it");
            }
        }
    }

    [Theory]
    [MemberData(nameof(ShapesAndDifficulties))]
    public void Generate_IsDealableAndSolvableAcrossSeeds(LayoutShape shape, int difficulty)
    {
        var positions = LayoutGenerator.Generate(shape, difficulty, seed: 7).Positions;

        for (int seed = 0; seed < 50; seed++)
        {
            var deal = DealGenerator.Generate(positions, seed);
            var board = new Board(positions, deal.Kinds);
            foreach (var (a, b) in deal.Solution) { board.Tap(a); board.Tap(b).ShouldBe(TapResult.Matched); }
            board.IsWon.ShouldBeTrue();
        }
    }

    [Fact]
    public void Generate_SameArguments_SameLayout() =>
        LayoutGenerator.Generate(LayoutShape.Ring, 2, 5).Positions
            .ShouldBe(LayoutGenerator.Generate(LayoutShape.Ring, 2, 5).Positions);

    [Fact]
    public void Generate_DifferentShapes_GiveDifferentBaseOutlines()
    {
        var outlines = Enum.GetValues<LayoutShape>()
            .Select(s => string.Join(";", LayoutGenerator.Generate(s, 2, 0).Positions
                .Where(p => p.Layer == 0).OrderBy(p => p.Y).ThenBy(p => p.X).Select(p => $"{p.X},{p.Y}")))
            .ToList();

        outlines.Distinct().Count().ShouldBe(outlines.Count);
    }
}
