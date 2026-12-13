using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class TileKindsTests
{
    // Kinds: flowers plum..bamboo = 34-37, seasons spring..winter = 38-41.
    [Fact]
    public void Matches_AnyTwoFlowersOrAnyTwoSeasons_True()
    {
        TileKinds.Matches(34, 37).ShouldBeTrue();
        TileKinds.Matches(38, 41).ShouldBeTrue();
    }

    [Fact]
    public void Matches_FlowerWithSeason_False() => TileKinds.Matches(34, 38).ShouldBeFalse();

    [Fact]
    public void Matches_SuitTiles_OnlyTheSameKind()
    {
        // 3 dots = 2, 4 dots = 3.
        TileKinds.Matches(2, 2).ShouldBeTrue();
        TileKinds.Matches(2, 3).ShouldBeFalse();
    }

    [Fact]
    public void StandardSet_Is144Tiles_FourOfEachSuitKind_OneOfEachBonus()
    {
        var set = TileKinds.StandardSet();

        set.Count.ShouldBe(144);
        foreach (var group in set.GroupBy(k => k))
            group.Count().ShouldBe(group.Key < 34 ? 4 : 1, $"kind {group.Key}");
    }
}
