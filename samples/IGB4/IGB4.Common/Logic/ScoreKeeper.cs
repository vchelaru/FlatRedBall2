namespace IGB4.Logic;

/// <summary>What one landed shot scored, the trick-shot tags it earned, and its place in the streak (1 for the first match in a row).</summary>
public readonly record struct ShotScore(int Points, ShotTags Tags, int Combo);

/// <summary>
/// Score, streak and multiplier. Feed it one call per shot, in the order the shots landed.
/// </summary>
public sealed class ScoreKeeper
{
    private readonly int _baseValue;

    public ScoreKeeper(int baseValue) => _baseValue = baseValue;

    public int Score { get; private set; }

    /// <summary>Consecutive matching shots so far. An attach-only shot resets it.</summary>
    public int Streak { get; private set; }

    public int BestStreak { get; private set; }

    public int BallsCleared { get; private set; }

    /// <summary>The multiplier the next 3-ball match would get: the streak part only.</summary>
    public float StreakMultiplier => Multiplier(Streak, 3);

    /// <summary>
    /// <c>1 + (streaks + ballsPast3) / 10</c>, where ballsPast3 counts every removed ball beyond the
    /// third: matched balls and the balls the match cut off alike.
    /// </summary>
    public static float Multiplier(int streaks, int ballsRemoved) =>
        1f + (streaks + System.Math.Max(0, ballsRemoved - 3)) / 10f;

    /// <summary>Records one landed shot and returns what it scored. The <see cref="ShotBonus"/> factor applies on top of the multiplier.</summary>
    /// <param name="matchedCount">Balls in the 3+ match, or 0 when the shot only attached.</param>
    /// <param name="unconnectedCount">Balls removed because the match cut them off.</param>
    /// <param name="bank">The shot bounced off a side wall before landing.</param>
    /// <param name="split">The shot joined two groups; see <see cref="ShotBonus.IsSplit"/>.</param>
    public ShotScore ApplyShot(int matchedCount, int unconnectedCount, bool bank = false, bool split = false)
    {
        if (matchedCount == 0)
        {
            Streak = 0;
            return default;
        }

        int ballsScored = matchedCount + unconnectedCount;
        int combo = Streak + 1;
        var bonus = ShotBonus.Evaluate(bank, split, combo);
        int points = (int)MathF.Round(ballsScored * _baseValue * Multiplier(Streak, ballsScored)) * bonus.Factor;
        Score += points;
        BallsCleared += ballsScored;
        Streak++;
        BestStreak = System.Math.Max(BestStreak, Streak);
        return new ShotScore(points, bonus.Tags, combo);
    }
}
