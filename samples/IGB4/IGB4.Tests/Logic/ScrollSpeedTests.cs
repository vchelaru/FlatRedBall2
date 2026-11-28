using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class ScrollSpeedTests
{
    [Fact]
    public void Update_OverTime_RampsBaseUpToCap()
    {
        var speed = new ScrollSpeed(start: 10f, rampPerSecond: 2f, max: 15f, boostSpeed: 100f, boostAcceleration: 50f);

        speed.Update(1f, boostHeld: false).ShouldBe(12f, tolerance: 0.001f);
        speed.Update(10f, boostHeld: false).ShouldBe(15f, tolerance: 0.001f);
    }

    [Fact]
    public void Update_BoostTapped_GivesSmallBoostThatEasesBack()
    {
        var speed = new ScrollSpeed(start: 10f, rampPerSecond: 0f, max: 10f, boostSpeed: 100f, boostAcceleration: 50f);

        speed.Update(0.1f, boostHeld: true).ShouldBe(15f, tolerance: 0.001f);
        speed.Update(0.05f, boostHeld: false).ShouldBe(12.5f, tolerance: 0.001f);
        speed.Update(1f, boostHeld: false).ShouldBe(10f, tolerance: 0.001f);
    }

    [Fact]
    public void Update_BoostHeld_StopsAtBoostSpeed()
    {
        var speed = new ScrollSpeed(start: 10f, rampPerSecond: 0f, max: 10f, boostSpeed: 100f, boostAcceleration: 50f);

        speed.Update(5f, boostHeld: true).ShouldBe(100f, tolerance: 0.001f);
    }
}
