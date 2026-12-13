using FlatRedBall2.Math;
using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class ShotBonusTests
{
    [Theory]
    [InlineData(false, false, 1, ShotTags.None)]
    [InlineData(true, false, 2, ShotTags.Bank)]
    [InlineData(false, true, 2, ShotTags.Split)]
    [InlineData(true, true, 4, ShotTags.Bank | ShotTags.Split)]
    public void Evaluate_BankAndSplit_EachDoublePoints(bool bank, bool split, int factor, ShotTags tags)
    {
        var bonus = ShotBonus.Evaluate(bank, split, combo: 1);

        bonus.Factor.ShouldBe(factor);
        bonus.Tags.ShouldBe(tags);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Evaluate_Combo_TaggedOnlyPastThree(int combo, bool tagged)
    {
        var bonus = ShotBonus.Evaluate(bank: false, split: false, combo);

        bonus.Tags.HasFlag(ShotTags.Combo).ShouldBe(tagged);
        bonus.Factor.ShouldBe(1);
    }

    [Fact]
    public void IsSplit_GroupsLeftAndRightJoinedByLandingBall_ReturnsTrue()
    {
        var landed = new HexCoordinate(5, 0);
        var matched = new[] { landed, new HexCoordinate(4, 0), new HexCoordinate(3, 0), new HexCoordinate(6, 0) };

        ShotBonus.IsSplit(landed, matched).ShouldBeTrue();
    }

    [Fact]
    public void IsSplit_OneGroupOnOneSide_ReturnsFalse()
    {
        var landed = new HexCoordinate(5, 0);
        // West, then north-west of the west ball: one connected group on the left.
        var matched = new[] { landed, new HexCoordinate(4, 0), new HexCoordinate(4, 1) };

        ShotBonus.IsSplit(landed, matched).ShouldBeFalse();
    }

    [Fact]
    public void IsSplit_GroupWrapsAroundLandingBall_ReturnsFalse()
    {
        var landed = new HexCoordinate(5, 0);
        // West and east neighbors already joined above the landing ball: one group, not two.
        var matched = new[] { landed, new HexCoordinate(4, 0), new HexCoordinate(4, 1), new HexCoordinate(5, 1), new HexCoordinate(6, 0) };

        ShotBonus.IsSplit(landed, matched).ShouldBeFalse();
    }

    [Fact]
    public void Label_AllTags_OneLinePerTagWithComboCount()
    {
        ShotBonus.Label(ShotTags.Bank | ShotTags.Split | ShotTags.Combo, combo: 5).ShouldBe("BANK\nSPLIT\nCOMBO x5");
    }

    [Fact]
    public void Label_ComboOnly_ShowsCountNeverBareCombo()
    {
        ShotBonus.Label(ShotTags.Combo, combo: 4).ShouldBe("COMBO x4");
    }
}
