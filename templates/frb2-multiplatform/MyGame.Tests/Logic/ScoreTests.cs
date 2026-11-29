using GameNamespace.Logic;
using Shouldly;

namespace GameNamespace.Tests.Logic;

public class ScoreTests
{
    [Fact]
    public void Reset_AfterHigherScore_KeepsBest()
    {
        var score = new Score();
        score.Add(50);
        score.Reset();
        score.Add(20);

        score.Points.ShouldBe(20);
        score.Best.ShouldBe(50);
    }
}
