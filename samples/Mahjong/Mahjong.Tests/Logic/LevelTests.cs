using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class LevelTests
{
    public static TheoryData<int> LevelIndices()
    {
        var data = new TheoryData<int>();
        for (int i = 0; i < Levels.Count; i++) data.Add(i);
        return data;
    }

    private static Layout Load(int level) =>
        LayoutFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Levels.LayoutPath(level))));

    [Fact]
    public void Levels_ShipSixLayouts() => Levels.Count.ShouldBe(6);

    [Theory]
    [MemberData(nameof(LevelIndices))]
    public void EveryLevel_IsSixWide_OnWholeCells_WithUpperTilesResting(int level)
    {
        var positions = Load(level).Positions;
        var slots = positions.ToHashSet();

        positions.Where(p => p.Layer == 0).Select(p => p.X).Distinct().Count().ShouldBe(6);
        (positions.Count % 2).ShouldBe(0);
        foreach (var p in positions)
        {
            (p.X % 2, p.Y % 2).ShouldBe((0, 0), $"{p} is off the whole-cell grid");
            if (p.Layer > 0) slots.ShouldContain(p with { Layer = p.Layer - 1 }, $"{p} has no tile under it");
        }
    }

    [Theory]
    [MemberData(nameof(LevelIndices))]
    public void EveryLevel_IsDealableAndSolvableAcrossSeeds(int level)
    {
        var positions = Load(level).Positions;

        for (int seed = 0; seed < 50; seed++)
        {
            var deal = DealGenerator.Generate(positions, seed);
            var board = new Board(positions, deal.Kinds);
            foreach (var (a, b) in deal.Solution) { board.Tap(a); board.Tap(b).ShouldBe(TapResult.Matched); }
            board.IsWon.ShouldBeTrue();
        }
    }

    [Fact]
    public void Turtle_IsTheClassic144TileLayout_AndDealsTheStandardSetSolvably()
    {
        var positions = LayoutFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content/Data/Levels/turtle.layout.json"))).Positions;

        positions.Count.ShouldBe(144);
        positions.Distinct().Count().ShouldBe(144);
        // Layers of the Turtle: 87, 36, 16, 4 and the single top tile.
        positions.GroupBy(p => p.Layer).OrderBy(g => g.Key).Select(g => g.Count()).ShouldBe([87, 36, 16, 4, 1]);
        for (int seed = 0; seed < 20; seed++)
        {
            var deal = DealGenerator.Generate(positions, seed);
            deal.Kinds.Order().ShouldBe(TileKinds.StandardSet().Order());
            var board = new Board(positions, deal.Kinds);
            foreach (var (a, b) in deal.Solution) { board.Tap(a); board.Tap(b).ShouldBe(TapResult.Matched); }
            board.IsWon.ShouldBeTrue();
        }
    }

    [Fact]
    public void Next_AdvancesThenWrapsToTheFirstLevel()
    {
        Levels.Next(0).ShouldBe(1);
        Levels.Next(Levels.Count - 1).ShouldBe(0);
    }

    [Fact]
    public void Progress_RoundTrips() => Levels.ParseProgress(Levels.FormatProgress(4)).ShouldBe(4);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{ "level": -1 }""")]
    [InlineData("""{ "level": 99 }""")]
    [InlineData("""{ "other": 2 }""")]
    public void Progress_MissingOrInvalid_StartsAtTheFirstLevel(string? json) => Levels.ParseProgress(json).ShouldBe(0);
}
