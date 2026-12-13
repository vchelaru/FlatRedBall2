using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileIndexTests
{
    [Fact]
    public void For_ThreeOfEachSuit_SameNumeralDifferentChip()
    {
        // Kinds: 3 dots = 2, 3 bamboo = 11, 3 characters = 20.
        TileIndex.For(2).ShouldBe(("3", IndexChip.Circle));
        TileIndex.For(11).ShouldBe(("3", IndexChip.Capsule));
        TileIndex.For(20).ShouldBe(("3", IndexChip.Square));
    }

    [Fact]
    public void For_WestAndWhiteDragon_HaveDistinctLabels()
    {
        // Kinds: West = 29, white dragon = 33.
        TileIndex.For(29).ShouldBe(("W", IndexChip.None));
        TileIndex.For(33).ShouldBe(("Wh", IndexChip.None));
    }

    [Fact]
    public void For_FlowerAndSeason_SameNumeralDifferentChip()
    {
        // Kinds: orchid (flower 2) = 35, summer (season 2) = 39.
        TileIndex.For(35).ShouldBe(("2", IndexChip.Diamond));
        TileIndex.For(39).ShouldBe(("2", IndexChip.Outline));
    }
}
