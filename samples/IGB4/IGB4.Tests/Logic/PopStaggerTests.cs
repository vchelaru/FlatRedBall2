using IGB4.Logic;
using System.Numerics;
using Shouldly;

namespace IGB4.Tests.Logic;

public class PopStaggerTests
{
    [Fact]
    public void Delays_GapShrinksEachPop()
    {
        var delays = PopStagger.Delays(count: 4, firstGap: 0.1f, shrink: 0.5f, minGap: 0f);

        delays.ShouldBe(new[] { 0f, 0.1f, 0.15f, 0.175f }, tolerance: 0.0001f);
    }

    [Fact]
    public void Delays_GapNeverDropsBelowMinimum()
    {
        var delays = PopStagger.Delays(count: 5, firstGap: 0.1f, shrink: 0.5f, minGap: 0.04f);

        // Gaps: 0.1, 0.05, then clamped to 0.04, 0.04.
        delays.ShouldBe(new[] { 0f, 0.1f, 0.15f, 0.19f, 0.23f }, tolerance: 0.0001f);
    }

    [Fact]
    public void OrderFromImpact_NearestFirst()
    {
        var positions = new[] { new Vector2(100, 0), new Vector2(10, 0), new Vector2(50, 0) };

        PopStagger.OrderFromImpact(positions, Vector2.Zero).ShouldBe(new[] { 1, 2, 0 });
    }
}
