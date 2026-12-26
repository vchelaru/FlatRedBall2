using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>rename-shape over many frames, sort-chains, and what the ops that take one address say to a selector.</summary>
public class RenameAndSortTests : InlineBatchTests
{
    private string[] Names() => Chains("hero.achj").Select(c => c.Name).ToArray();

    [Fact]
    public async Task RenameShape_RenamesItInEveryFrameTheSelectorFinds()
    {
        string[] setup = ["duplicate-shape Walk/2/rect/Hitbox to=Walk/0", "duplicate-shape Walk/2/rect/Hitbox to=Idle/0"];

        await Ok("hero.achj", [.. setup, "rename-shape */*/rect/Hitbox to=Body"]);

        Frames("hero.achj", "Walk").Concat(Frames("hero.achj", "Idle"))
            .Select(f => f.ShapesSave?.AARectSaves.SingleOrDefault()?.Name).ShouldBe(["Body", null, "Body", "Body"]);
    }

    [Theory]
    [InlineData("DuplicateName", "rename-shape Walk/*/rect/Hitbox to=Foot")]
    [InlineData("NoMatch", "rename-shape Walk/*/rect/Nope to=Body")]
    public async Task RenameShape_OneBadFrame_WritesNothing(string code, string op) => await Fails("hero.achj", code, op);

    [Fact]
    public async Task SortChains_OrdersByName_AndNamesOnlyTheChainsThatMoved()
    {
        await Ok("hero.achj", "add-chain Zap", "add-chain Attack");

        (await Ok("hero.achj", "sort-chains")).ShouldBe(["Attack", "Walk", "Zap"], ignoreOrder: true);

        Names().ShouldBe(["Attack", "Idle", "Walk", "Zap"]);
        (await Ok("hero.achj", "sort-chains")).ShouldBeEmpty();
    }

    [Fact]
    public async Task SortChains_OnATileset_IsRefused() =>
        (await Fails("tiles.tsx", "NotSupportedInTsx", "sort-chains")).ShouldContain("lists its animations by tile");

    [Fact]
    public async Task ReorderChain_OnATileset_IsRefused() =>
        (await Fails("tiles.tsx", "NotSupportedInTsx", "reorder-chain ID:5 index=0")).ShouldContain("lists its animations by tile");

    [Theory]
    [InlineData("rename-chain W* to=Run", "one exact chain name")]
    [InlineData("duplicate-chain *", "one exact chain name")]
    [InlineData("reorder-chain W* index=0", "one exact chain name")]
    [InlineData("add-frame W* texture=sheet.png", "one exact chain name")]
    [InlineData("reorder-frame Walk/0-1 index=0", "one exact frame address")]
    [InlineData("reorder-shape Walk/*/rect/Hitbox index=0", "one exact shape address")]
    [InlineData("duplicate-frame Walk/0 to=Idl*", "one exact chain name")]
    [InlineData("import-frames Walk/0 from=hero.achx to=Idl*", "one exact chain name")]
    public async Task ASelectorWhereOneAddressIsNeeded_SaysSo(string op, string message)
    {
        var error = await Fails("hero.achj", "InvalidAddress", op);

        error.ShouldContain(message);
        error.ShouldContain("not a selector");
    }

    [Fact]
    public async Task AChainWhoseNameHoldsAStar_CanStillBeNamedExactly()
    {
        await Ok("hero.achj", "rename-chain Walk to=Walk*");
        await Ok("hero.achj", "rename-chain Walk* to=Run");

        Names().ShouldBe(["Run", "Idle"]);
    }

    [Fact]
    public async Task SetFrameScale_TakesASelector()
    {
        await Ok("hero.achj", "set-frame-scale Walk/* x=2");

        Frames("hero.achj", "Walk").Select(f => f.ScaleX).ShouldBe([2f, 2f, 2f]);
    }
}
