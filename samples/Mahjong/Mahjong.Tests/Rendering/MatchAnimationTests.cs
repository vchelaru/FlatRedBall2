using System.Numerics;
using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class MatchAnimationTests
{
    [Fact]
    public void TileAt_Anticipation_GrowsInPlace()
    {
        var pose = MatchAnimation.TileAt(MatchAnimation.AnticipationEnd);

        pose.Travel.ShouldBe(0f);
        pose.Scale.ShouldBeGreaterThan(1f);
        pose.Alpha.ShouldBe(1f);
    }

    [Fact]
    public void TileAt_Flight_EasesIn()
    {
        float halfway = (MatchAnimation.AnticipationEnd + MatchAnimation.MeetTime) / 2;

        // Ease-in: less than half the distance covered at half the flight time.
        MatchAnimation.TileAt(halfway).Travel.ShouldBeLessThan(0.5f);
        MatchAnimation.TileAt(MatchAnimation.MeetTime).Travel.ShouldBe(1f);
    }

    [Fact]
    public void TileAt_End_IsGoneAndSmaller()
    {
        var pose = MatchAnimation.TileAt(1f);

        pose.Alpha.ShouldBe(0f);
        pose.Scale.ShouldBeLessThan(1f);
    }

    [Fact]
    public void MeetTarget_FarApart_StopsWhereTheTilesTouch()
    {
        var rest = new Vector2(-100, 0);
        var other = new Vector2(100, 0);
        float width = 40, height = 50;

        var target = MatchAnimation.MeetTarget(rest, other, width, height);

        // Midpoint is 0; at meet scale each tile's half width keeps them edge to edge.
        target.X.ShouldBe(-width / 2 * MatchAnimation.MeetScale, tolerance: 0.001f);
        target.Y.ShouldBe(0f, tolerance: 0.001f);
    }

    [Fact]
    public void MeetTarget_AlreadyTouching_StaysPut()
    {
        var rest = new Vector2(0, 0);
        var other = new Vector2(30, 0);

        MatchAnimation.MeetTarget(rest, other, tileWidth: 40, tileHeight: 50).ShouldBe(rest);
    }

    [Fact]
    public void BurstAt_BeforeTheMeet_IsHidden()
    {
        MatchAnimation.BurstAt(MatchAnimation.MeetTime * 0.9f).Visible.ShouldBeFalse();
        MatchAnimation.BurstAt(MatchAnimation.MeetTime + 0.01f).Visible.ShouldBeTrue();
    }
}
