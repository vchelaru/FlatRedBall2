using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class ScoreKeeperTests
{
    [Fact]
    public void Multiplier_StreakAndExtraBalls_AddTenthsEach()
    {
        // 2 streaks + 2 balls past 3 = 1 + 4/10.
        ScoreKeeper.Multiplier(streaks: 2, ballsRemoved: 5).ShouldBe(1.4f, tolerance: 0.0001f);
    }

    [Fact]
    public void ApplyShot_MatchWithUnconnected_ScoresAllBallsTimesBaseTimesMultiplier()
    {
        var keeper = new ScoreKeeper(baseValue: 10);

        // 4 matched + 2 unconnected = 6 removed, 3 past 3, no streak yet: 6 × 10 × 1.3 = 78.
        int points = keeper.ApplyShot(matchedCount: 4, unconnectedCount: 2).Points;

        points.ShouldBe(78);
        keeper.BallsCleared.ShouldBe(6);
    }

    [Fact]
    public void ApplyShot_InLandingOrder_AttachOnlyShotBreaksStreak()
    {
        var keeper = new ScoreKeeper(baseValue: 10);

        keeper.ApplyShot(3, 0);
        keeper.ApplyShot(3, 0).Points.ShouldBe(33); // second match in a row: 3 × 10 × 1.1
        keeper.ApplyShot(0, 0);
        keeper.ApplyShot(3, 0).Points.ShouldBe(30); // streak broken, back to ×1.0

        keeper.Streak.ShouldBe(1);
        keeper.BestStreak.ShouldBe(2);
    }

    [Fact]
    public void ApplyShot_BankSplitShot_ScoresFourTimesAndTagsBoth()
    {
        var keeper = new ScoreKeeper(baseValue: 10);

        var result = keeper.ApplyShot(matchedCount: 3, unconnectedCount: 0, bank: true, split: true);

        result.Points.ShouldBe(120); // 3 × 10 × 1.0, then × 2 × 2
        result.Tags.ShouldBe(ShotTags.Bank | ShotTags.Split);
        keeper.Score.ShouldBe(120);
    }

    [Fact]
    public void ApplyShot_FourthMatchInARow_TaggedCombo()
    {
        var keeper = new ScoreKeeper(baseValue: 10);
        for (int i = 0; i < 3; i++) keeper.ApplyShot(3, 0).Tags.ShouldBe(ShotTags.None);

        var fourth = keeper.ApplyShot(3, 0);

        fourth.Tags.ShouldBe(ShotTags.Combo);
        fourth.Combo.ShouldBe(4);
        keeper.Streak.ShouldBe(4);
    }
}
