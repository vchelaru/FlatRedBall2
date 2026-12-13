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
    public void FirstLevel_IsTheClassicTurtle()
    {
        Load(0).Name.ShouldBe("Turtle");
        // Layers of the Turtle: 87, 36, 16, 4 and the single top tile.
        Load(0).Positions.GroupBy(p => p.Layer).OrderBy(g => g.Key).Select(g => g.Count()).ShouldBe([87, 36, 16, 4, 1]);
    }

    [Theory]
    [MemberData(nameof(LevelIndices))]
    public void EveryLevel_Is144DistinctTiles_WithUpperTilesFullyResting(int level)
    {
        var positions = Load(level).Positions;

        positions.Count.ShouldBe(144);
        positions.Distinct().Count().ShouldBe(144);
        foreach (var p in positions.Where(p => p.Layer > 0))
        {
            // Each half-unit quarter of the tile sits on some tile of the layer below.
            foreach (var (qx, qy) in new[] { (p.X, p.Y), (p.X + 1, p.Y), (p.X, p.Y + 1), (p.X + 1, p.Y + 1) })
            {
                positions.ShouldContain(b => b.Layer == p.Layer - 1 && qx >= b.X && qx < b.X + 2 && qy >= b.Y && qy < b.Y + 2,
                    $"{p} overhangs at ({qx}, {qy})");
            }
        }
    }

    [Theory]
    [MemberData(nameof(LevelIndices))]
    public void EveryLevel_DealsTheStandardSetSolvablyAcrossSeeds(int level)
    {
        var positions = Load(level).Positions;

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
