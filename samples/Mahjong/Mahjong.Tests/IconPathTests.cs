using System.Numerics;
using Shouldly;

namespace Mahjong.Tests;

public class IconPathTests
{
    [Fact]
    public void Arc_EndsAtTarget_AndStaysOnItsCircle()
    {
        // Lucide undo-2: from (14.5, 9) a quarter turn clockwise (sweep 1, Y down) to (20, 14.5), center (14.5, 14.5).
        var points = new PathBuilder(14.5f, 9).Arc(5.5f, 1, 20, 14.5f).Points;

        points[^1].ShouldBe(new Vector2(20, 14.5f));
        foreach (var p in points) Vector2.Distance(p, new Vector2(14.5f, 14.5f)).ShouldBe(5.5f, 0.01f);
        // Clockwise on screen from the top passes the upper right, not the lower left.
        points[points.Count / 2].X.ShouldBeGreaterThan(14.5f);
    }

    [Fact]
    public void Arc_Semicircle_SweepZeroGoesOverTheTop()
    {
        // Lucide lightbulb: A6 6 0 0 0 6 8 from (18, 8). Y down, so "over the top" is smaller Y.
        var points = new PathBuilder(18, 8).Arc(6, 0, 6, 8).Points;

        points[points.Count / 2].Y.ShouldBe(2, 0.1f);
    }

    [Fact]
    public void Cubic_StartsAndEndsOnItsEndpoints()
    {
        var points = new PathBuilder(15, 14).Cubic(15.2f, 13, 15.7f, 12.3f, 16.5f, 11.5f).Points;

        points[0].ShouldBe(new Vector2(15, 14));
        points[^1].ShouldBe(new Vector2(16.5f, 11.5f));
    }

    [Fact]
    public void Settings_GearOutlineIsClosed_WithSixTeeth()
    {
        var gear = IconPaths.Get(HudIcon.Settings)[0];

        gear[0].ShouldBe(gear[^1]);
        var center = new Vector2(12, 12);
        int teeth = 0;
        for (int i = 1; i < gear.Count - 1; i++)
        {
            float r = Vector2.Distance(gear[i], center);
            if (r > Vector2.Distance(gear[i - 1], center) && r >= Vector2.Distance(gear[i + 1], center) && r > 9) teeth++;
        }
        teeth.ShouldBe(6);
    }

    [Theory]
    [InlineData(HudIcon.Back)]
    [InlineData(HudIcon.Settings)]
    [InlineData(HudIcon.Hint)]
    [InlineData(HudIcon.Undo)]
    [InlineData(HudIcon.Shuffle)]
    public void EveryIcon_StaysInsideTheLucideBox(HudIcon icon)
    {
        foreach (var line in IconPaths.Get(icon))
            foreach (var p in line)
            {
                p.X.ShouldBeInRange(1.7f, 22.3f);
                p.Y.ShouldBeInRange(1.7f, 22.3f);
            }
    }
}
