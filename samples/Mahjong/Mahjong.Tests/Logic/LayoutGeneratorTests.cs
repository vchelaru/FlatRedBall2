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

    // Pinned output: catches a seed that varies between processes (HashCode.Combine does), which the
    // same-process comparison above cannot. Each entry is column, row, layer. Regenerate deliberately if the
    // generator changes on purpose.
    [Fact]
    public void Generate_PyramidEasySeedZero_IsPinned() =>
        string.Join(" ", LayoutGenerator.Generate(LayoutShape.Pyramid, 1, 0).Positions.Select(p => $"{p.X / 2}{p.Y / 2}{p.Layer}"))
            .ShouldBe("000 100 200 300 400 500 010 110 210 310 410 510 020 120 220 320 420 520 030 130 230 330 430 530 040 140 240 340 440 540 050 150 250 350 450 550 201 301 111 211 311 411 021 121 221 321 421 521 031 131 231 331 431 531 141 241 341 441 251 351");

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
