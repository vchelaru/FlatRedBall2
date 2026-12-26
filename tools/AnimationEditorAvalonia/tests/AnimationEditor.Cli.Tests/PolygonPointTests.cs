using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>flip-polygon and the one-point ops, on a closed outline: four points and the repeated first one.</summary>
public class PolygonPointTests : InlineBatchTests
{
    private const string Zone = "Walk/0/polygon/Zone";
    private static readonly string[] Add = [$"add-shape Walk/0 type=polygon name=Zone", $"set-polygon {Zone} x=5 y=7 points=[[0,0],[8,0],[8,6],[2,6],[0,0]]"];

    private PolygonSave Polygon(int frame = 0) => Frames("hero.achj", "Walk")[frame].ShapesSave!.PolygonSaves.Single();

    private string Points(int frame = 0) => string.Join(" ", Polygon(frame).Points.Select(p => FormattableString.Invariant($"{p.X},{p.Y}")));

    [Theory]
    [InlineData("horizontal", "8,0 0,0 0,6 6,6 8,0")]
    [InlineData("vertical", "0,6 8,6 8,0 2,0 0,6")]
    public async Task Flip_MirrorsInPlace_KeepingTheOrigin(string axis, string points)
    {
        (await Ok("hero.achj", [.. Add, $"flip-polygon {Zone} axis={axis}"])).ShouldContain(Zone);

        Points().ShouldBe(points);
        (Polygon().X, Polygon().Y).ShouldBe((5f, 7f));
    }

    [Theory]
    [InlineData("add-polygon-point {0} x=-1 y=3", "0,0 8,0 8,6 2,6 -1,3 0,0")]
    [InlineData("add-polygon-point {0} x=4 y=-1 index=1", "0,0 4,-1 8,0 8,6 2,6 0,0")]
    [InlineData("add-polygon-point {0} x=-1 y=-1 index=0", "-1,-1 0,0 8,0 8,6 2,6 -1,-1")]
    [InlineData("set-polygon-point {0} index=2 x=9", "0,0 8,0 9,6 2,6 0,0")]
    [InlineData("set-polygon-point {0} index=0 x=\"- 1\" y=+1", "-1,1 8,0 8,6 2,6 -1,1")]
    [InlineData("delete-polygon-point {0} index=3", "0,0 8,0 8,6 0,0")]
    [InlineData("delete-polygon-point {0} index=0", "8,0 8,6 2,6 8,0")]
    public async Task OnePoint_ChangesAndTheOutlineStaysClosed(string op, string points)
    {
        (await Warnings("hero.achj", [.. Add, string.Format(op, Zone)])).ShouldBeEmpty();

        Points().ShouldBe(points);
    }

    [Fact]
    public async Task APointOp_TakesASelector()
    {
        await Ok("hero.achj", [.. Add, $"duplicate-shape {Zone} to=Walk/1", "set-polygon-point Walk/*/polygon/Zone index=1 x=+1"]);

        Points(0).ShouldBe("0,0 9,0 8,6 2,6 0,0");
        Points(1).ShouldBe(Points(0));
    }

    [Theory]
    [InlineData("add-polygon-point {0} x=0 y=0 index=5", "0 to 4")]
    [InlineData("add-polygon-point {0} x=0 y=0 index=-1", "0 to 4")]
    [InlineData("set-polygon-point {0} index=4 x=1", "0 to 3")]
    [InlineData("set-polygon-point {0} index=4 x=+1", "0 to 3")]
    [InlineData("delete-polygon-point {0} index=4", "0 to 3")]
    public async Task AnIndexPastTheEnd_FailsGivingTheValidOnes(string op, string range) =>
        (await Fails("hero.achj", "IndexOutOfRange", [.. Add, string.Format(op, Zone)])).ShouldContain(range);

    [Fact]
    public async Task BadEdits_FailSayingWhatToUse()
    {
        (await Fails("hero.achj", "InvalidValue", [.. Add, $"set-polygon-point {Zone} index=0"])).ShouldContain("needs x, y or both");
        (await Fails("hero.achj", "InvalidValue", [.. Add, $"delete-polygon-point {Zone} index=0", $"delete-polygon-point {Zone} index=0"])).ShouldContain("delete-shape");
        await Fails("hero.achj", "WrongShapeType", "flip-polygon Walk/2/rect/Hitbox axis=horizontal");
        foreach (var op in new[] { "flip-polygon {0} axis=vertical", "add-polygon-point {0} x=0 y=0", "set-polygon-point {0} index=0 x=1", "delete-polygon-point {0} index=0" })
            await Fails("hero.achj", "Locked", [.. Add, "set-chain-locked Walk value=true", string.Format(op, Zone)]);
    }

    [Fact]
    public async Task APolygonWithoutPoints_AsksForSetPolygon()
    {
        await Ok("hero.achx", Add);
        Write("hero.achx", System.Text.RegularExpressions.Regex.Replace(Raw("hero.achx"), "<Points>.*?</Points>", "<Points />", System.Text.RegularExpressions.RegexOptions.Singleline));

        foreach (var op in new[] { "flip-polygon {0} axis=vertical", "add-polygon-point {0} x=0 y=0", "set-polygon-point {0} index=0 x=1", "delete-polygon-point {0} index=0" })
            (await Fails("hero.achx", "InvalidValue", string.Format(op, Zone))).ShouldContain("set-polygon points=");
    }

    [Fact]
    public async Task AnOutlineThatCrossesItself_IsAWarning_Once()
    {
        (await Warnings("hero.achj", [.. Add, $"set-polygon-point {Zone} index=1 x=4 y=8"])).ShouldHaveSingleItem().ShouldContain("crosses itself");

        (await Warnings("hero.achj", $"set-polygon-point {Zone} index=1 y=9")).ShouldBeEmpty();
    }

    [Fact]
    public async Task SetPolygon_ToAnOutlineThatCrossesItself_IsAWarning() =>
        (await Warnings("hero.achj", [.. Add, $"set-polygon {Zone} points=[[0,0],[8,8],[8,0],[0,8]]"])).ShouldHaveSingleItem().ShouldContain("crosses itself");

    [Fact]
    public async Task SetPolygon_OnPointsThatAreNotAKeyframe_IsAWarning() =>
        (await Warnings("hero.achj", [.. Add, $"duplicate-shape {Zone} to=Walk/1", "set-shape-keyframe Walk/1/polygon/Zone group=points value=false",
            "set-polygon Walk/1/polygon/Zone points=[[0,0],[9,0],[9,9]]"])).ShouldHaveSingleItem().ShouldContain("set-shape-keyframe group=points value=true");

    [Fact]
    public async Task PointsThatAreNotAKeyframe_AreAWarning() =>
        (await Warnings("hero.achj", [.. Add, $"duplicate-shape {Zone} to=Walk/1", "set-shape-keyframe Walk/1/polygon/Zone group=points value=false",
            "set-polygon-point Walk/1/polygon/Zone index=1 x=9"])).ShouldHaveSingleItem().ShouldContain("set-shape-keyframe group=points value=true");
}
