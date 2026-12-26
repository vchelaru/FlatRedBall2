using System.Text.Json;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>replace-region moves every frame that shows a box. In the fixture Walk shows x 0, 16 and 32 of sheet.png (48x32) and Idle x 0.</summary>
public class ReplaceRegionTests : InlineBatchTests
{
    private string[] Boxes(string chain, string file = "hero.achj") => Frames(file, chain).Select(f => FormattableString.Invariant(
        $"{f.TextureName} {f.LeftCoordinate},{f.TopCoordinate},{f.RightCoordinate - f.LeftCoordinate},{f.BottomCoordinate - f.TopCoordinate}")).ToArray();

    [Fact]
    public async Task EveryFrameWithTheBox_Moves_AndTheRestStay()
    {
        await Ok("hero.achj", "set-frame-flip Walk/0 flipH=true", "set-frame-offset Walk/0 x=3", "duplicate-frame Walk/0 to=Walk");

        var changed = await Ok("hero.achj", "replace-region 0,0,16,32 to=32,8,16,24");

        changed.ShouldBe(["Walk/0", "Walk/3", "Idle/0"], ignoreOrder: true);
        Boxes("Walk").ShouldBe(["sheet.png 32,8,16,24", "sheet.png 16,0,16,32", "sheet.png 32,0,16,32", "sheet.png 32,8,16,24"]);
        (Frames("hero.achj", "Walk")[0].RelativeX, Frames("hero.achj", "Walk")[0].FlipHorizontal).ShouldBe((3f, true));
    }

    [Fact]
    public async Task TheOutput_SaysHowManyFramesInWhichChains()
    {
        var text = await Run("edit", PathOf("hero.achj"), "--op", "replace-region from=0,0,16,32 to=16,0,16,32");
        text.Out.ShouldContain("2 frame(s) now show 16,0,16,32: Walk (1), Idle (1).");

        var json = await Run("edit", PathOf("hero.achj"), "--op", "replace-region 16,0,16,32 to=0,0,16,32", "--json");
        using var doc = JsonDocument.Parse(json.Out);
        doc.RootElement.GetProperty("notes")[0].GetString().ShouldBe("3 frame(s) now show 0,0,16,32: Walk (2), Idle (1).");
        doc.RootElement.GetProperty("warnings").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task AnotherTexture_IsTakenWithTheBox()
    {
        await Ok("hero.achj", "replace-region 0,0,16,32 to=16,0,8,8 texture=other.png");

        Boxes("Idle").ShouldBe(["other.png 16,0,8,8"]);
        Boxes("Walk")[0].ShouldBe("other.png 16,0,8,8");
    }

    [Fact]
    public async Task TheSameBoxOnTwoTextures_IsRefusedUntilOneIsNamed()
    {
        await Ok("hero.achj", "set-frame-texture Idle/0 texture=other.png");

        var message = await Fails("hero.achj", "Ambiguous", "replace-region 0,0,16,32 to=8,0,16,32");
        message.ShouldContain("sheet.png, other.png");
        message.ShouldContain("Give fromTexture=");

        (await Ok("hero.achj", "replace-region 0,0,16,32 to=8,0,16,32 fromTexture=other.png")).ShouldBe(["Idle/0"]);
        Boxes("Walk")[0].ShouldBe("sheet.png 0,0,16,32");
    }

    [Theory]
    [InlineData("replace-region 1,0,16,32 to=0,0,16,32", "NoMatch", "The boxes shown are 0,0,16,32; 16,0,16,32; 32,0,16,32.")]
    [InlineData("replace-region 0,0,16,32 to=8,0,16,32 fromTexture=other.png", "NoMatch", "No frame shows that texture.")]
    [InlineData("replace-region 0,0,16,32 to=40,0,16,32", "InvalidValue", "x can be 0 to 32")]
    [InlineData("replace-region 0,0,16,32 to=0,0,16", "InvalidValue", "x,y,width,height")]
    [InlineData("replace-region 0,0,16,32 to=0,0,16,32 texture=gone.png", "TextureNotFound", "gone.png")]
    public async Task ARefusal_SaysWhatToType(string op, string code, string says) => (await Fails("hero.achj", code, op)).ShouldContain(says);

    [Fact]
    public async Task ALockedChainWithTheBox_FailsTheOp() =>
        (await Fails("hero.achj", "Locked", "set-chain-locked Idle value=true", "replace-region 0,0,16,32 to=16,0,16,32")).ShouldContain("Idle");

    [Fact]
    public async Task TheSameBox_ChangesNothing() => (await Ok("hero.achj", "replace-region 0,0,16,32 to=0,0,16,32")).ShouldBeEmpty();

    [Fact]
    public async Task ATileset_CanMoveToAnotherTile_ButNotToAnotherImage()
    {
        (await Ok("tiles.tsx", "replace-region 32,0,16,16 to=0,16,16,16")).ShouldBe(["Walk/2"]);
        (await Fails("tiles.tsx", "NotSupportedInTsx", "replace-region 0,0,16,16 to=16,0,16,16 texture=other.png")).ShouldContain("leave out texture");
    }

    // Frames of a tileset's chain share one size, so a new one would reach frames that do not show the box.
    [Fact]
    public async Task ATileset_RefusesAnotherSize()
    {
        var before = File.ReadAllText(PathOf("tiles.tsx"));

        var message = await Fails("tiles.tsx", "NotSupportedInTsx", "replace-region 32,0,16,16 to=0,0,16,32");

        message.ShouldContain("Give to a box of 16x16");
        message.ShouldContain("set-frame-region Walk/2 region=0,0,16,32");
        File.ReadAllText(PathOf("tiles.tsx")).ShouldBe(before);
    }
}
