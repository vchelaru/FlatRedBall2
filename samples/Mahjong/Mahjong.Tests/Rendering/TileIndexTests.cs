using Mahjong.Logic;
using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileIndexTests
{
    [Fact]
    public void For_ThreeOfEachSuit_SameNumeralDifferentChip()
    {
        // Kinds: 3 dots = 2, 3 bamboo = 11, 3 characters = 20.
        TileIndex.For(2).ShouldBe(("3", IndexChip.Circle, IndexIcon.None));
        TileIndex.For(11).ShouldBe(("3", IndexChip.Capsule, IndexIcon.None));
        TileIndex.For(20).ShouldBe(("3", IndexChip.Square, IndexIcon.None));
    }

    [Fact]
    public void For_WestAndWhiteDragon_HaveDistinctLabels()
    {
        // Kinds: West = 29, white dragon = 33.
        TileIndex.For(29).ShouldBe(("W", IndexChip.None, IndexIcon.None));
        TileIndex.For(33).ShouldBe(("Wh", IndexChip.None, IndexIcon.None));
    }

    [Fact]
    public void For_EveryFlowerAndEverySeason_SharesOneUnnumberedIndexPerGroup()
    {
        // Any flower matches any flower (and any season any season), so a rank number would suggest they don't.
        int[] flowers = [34, 35, 36, 37], seasons = [38, 39, 40, 41];
        foreach (int kind in flowers)
        {
            TileKinds.GetSuit(kind).ShouldBe(Suit.Flower);
            TileIndex.For(kind).ShouldBe(("", IndexChip.Diamond, IndexIcon.Flower));
        }
        foreach (int kind in seasons)
        {
            TileKinds.GetSuit(kind).ShouldBe(Suit.Season);
            TileIndex.For(kind).ShouldBe(("", IndexChip.Outline, IndexIcon.Leaf));
        }
    }
}
