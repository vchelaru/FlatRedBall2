using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>flip-chain, and duplicate-chain with flip. Walk/2 has a rect at 1,2 and a circle at 0,-8.</summary>
public class FlipChainTests : InlineBatchTests
{
    private (bool H, bool V, float X)[] Poses(string chain) =>
        Frames("hero.achj", chain).Select(f => (f.FlipHorizontal, f.FlipVertical, f.RelativeX)).ToArray();

    [Fact]
    public async Task FlipChain_TogglesEachFrameOfAMixedChain_WithItsOffsetsAndShapes_AndTwiceIsNoChange()
    {
        await Ok("hero.achj", "set-frame-flip Walk/1 flipH=true", "set-frame-offset Walk/* x=3");
        var before = Raw("hero.achj");

        (await Ok("hero.achj", "flip-chain Walk axis=horizontal")).ShouldBe(["Walk"]);

        Poses("Walk").ShouldBe([(true, false, -3f), (false, false, -3f), (true, false, -3f)]);
        Frames("hero.achj", "Walk")[2].ShapesSave!.AARectSaves.Single().X.ShouldBe(-1f);
        await Ok("hero.achj", "flip-chain Walk axis=horizontal");
        Raw("hero.achj").ShouldBe(before);
    }

    [Theory]
    [InlineData("hero.achj", "horizontal")]
    [InlineData("hero.achj", "vertical")]
    [InlineData("hero.achx", "horizontal")]
    [InlineData("hero.achx", "diagonal")]
    public async Task FlipChain_LeavesAnOffsetOfZeroAlone(string file, string axis)
    {
        await Ok(file, "set-frame-flip Walk/1 flipV=true", "add-shape Walk/1 type=polygon name=Zone", $"flip-chain Walk axis={axis}");

        Raw(file).ShouldNotContain("-0,");
        Raw(file).ShouldNotContain(">-0<");
    }

    [Theory]
    [InlineData("vertical", false, true, false)]
    [InlineData("diagonal", false, false, true)]
    public async Task FlipChain_TakesAGlobAndEveryAxis(string axis, bool h, bool v, bool d)
    {
        await Ok("hero.achj", $"flip-chain * axis={axis}");

        foreach (var f in Frames("hero.achj", "Walk").Concat(Frames("hero.achj", "Idle")))
            (f.FlipHorizontal, f.FlipVertical, f.FlipDiagonal).ShouldBe((h, v, d));
    }

    [Fact]
    public async Task FlipChain_Locked_Fails() =>
        await Fails("hero.achj", "Locked", "set-chain-locked Walk value=true", "flip-chain Walk axis=horizontal");

    [Theory]
    [InlineData("WalkRight", "horizontal", "WalkLeft")]
    [InlineData("LeftPunch", "horizontal", "RightPunch")]
    [InlineData("LookUp", "vertical", "LookDown")]
    public async Task DuplicateFlipped_SwapsTheDirectionInTheName_AndLeavesTheSourceAlone(string name, string flip, string copy)
    {
        (await Ok("hero.achj", $"rename-chain Walk to={name}", $"duplicate-chain {name} flip={flip}")).ShouldContain(copy);

        Poses(name).ShouldAllBe(p => !p.H && !p.V);
        Poses(copy).ShouldAllBe(p => p.H == (flip == "horizontal") && p.V == (flip == "vertical"));
    }

    [Theory]
    [InlineData("Walk", "horizontal")]
    [InlineData("WalkRight", "vertical")]
    [InlineData("TurnLeftToRight", "horizontal")]
    public async Task DuplicateFlipped_WithoutOneClearDirection_AsksForTheName(string name, string flip)
    {
        string[] rename = name == "Walk" ? [] : [$"rename-chain Walk to={name}"];
        (await Fails("hero.achj", "InvalidValue", [.. rename, $"duplicate-chain {name} flip={flip}"])).ShouldContain("name=<new name>");

        await Ok("hero.achj", [.. rename, $"duplicate-chain {name} flip={flip} name=Other"]);
        Chains("hero.achj").Select(c => c.Name).ShouldBe([name, "Other", "Idle"]);
    }

    [Fact]
    public async Task DuplicateFlipped_WhenTheSwappedNameIsTaken_AsksForTheName() =>
        (await Fails("hero.achj", "DuplicateName", "rename-chain Walk to=WalkRight", "rename-chain Idle to=WalkLeft", "duplicate-chain WalkRight flip=horizontal"))
            .ShouldContain("would be 'WalkLeft', which already exists; name the copy with name=<new name>");

    [Theory]
    [InlineData("flip-chain Walk axis=horizontal")]
    [InlineData("duplicate-chain Walk flip=horizontal name=Other")]
    public async Task ATileset_CannotFlip(string op) => await Fails("tiles.tsx", "NotSupportedInTsx", op);
}
