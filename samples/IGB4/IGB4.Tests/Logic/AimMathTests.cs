using IGB4.Logic;
using System.Numerics;
using Shouldly;

namespace IGB4.Tests.Logic;

public class AimMathTests
{
    [Fact]
    public void AngleToward_TargetBelowLeft_ClampsShortOfLeftHorizontal()
    {
        float clamp = 10f * MathF.PI / 180f;

        float angle = AimMath.AngleToward(Vector2.Zero, new Vector2(-100f, -5f), clamp);

        angle.ShouldBe(MathF.PI - clamp, tolerance: 0.0001f);
    }

    [Fact]
    public void GuidePoints_PathCrossesWall_BouncesBack()
    {
        // 45° up-right from x=0 toward a wall limit at x=10: the path must turn back left.
        var points = AimMath.GuidePoints(Vector2.Zero, MathF.PI / 4f, length: 40f, spacing: 5f, minX: -10f, maxX: 10f);

        points.Count.ShouldBe(8);
        points.ShouldAllBe(p => p.X <= 10f && p.X >= -10f);
        points[^1].X.ShouldBeLessThan(points[^3].X);
    }
}
