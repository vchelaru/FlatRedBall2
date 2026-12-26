using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>set-frame-region with x, y, width and height. The fixture's Walk frames are 16x32 at x 0, 16 and 32 of a 48x32 sheet.</summary>
public class RegionPartsTests : InlineBatchTests
{
    private string[] Regions(string chain = "Walk") => Frames("hero.achj", chain).Select(Region).ToArray();

    private static string Region(AnimationFrameSave f) => FormattableString.Invariant(
        $"{f.LeftCoordinate},{f.TopCoordinate},{f.RightCoordinate - f.LeftCoordinate},{f.BottomCoordinate - f.TopCoordinate}");

    [Theory]
    [InlineData("x=+16", "16,0,16,32", "32,0,16,32")]
    [InlineData("x=5", "5,0,16,32", "5,0,16,32")]
    [InlineData("y=8 height=24", "0,8,16,24", "16,8,16,24")]
    [InlineData("width=/2", "0,0,8,32", "16,0,8,32")]
    [InlineData("height=\"- 2\"", "0,0,16,30", "16,0,16,30")]
    public async Task Parts_ChangeOnlyThemselves_EachFrameFromItsOwnValue(string parts, string first, string second)
    {
        (await Ok("hero.achj", $"set-frame-region Walk/0-1 {parts}")).ShouldBe(["Walk/0", "Walk/1"]);

        Regions().ShouldBe([first, second, "32,0,16,32"]);
    }

    [Fact]
    public async Task OnePart_ChangesOnlyItsLinesOfTheFile()
    {
        var before = Raw("hero.achj").Split('\n');

        await Ok("hero.achj", "set-frame-region Walk/1 height=16");

        var after = Raw("hero.achj").Split('\n');
        after.Length.ShouldBe(before.Length);
        after.Except(before).ShouldHaveSingleItem().ShouldContain("\"bottomCoordinate\": 16");
    }

    [Theory]
    [InlineData("Walk/* x=+16", "x can be 0 to 32 and y 0 to 0")]
    [InlineData("Walk/0 width=64", "The width can be 1 to 48 and the height 1 to 32")]
    [InlineData("Walk/0 width=0", "The width can be 1 to 48 and the height 1 to 32")]
    public async Task OutsideTheTexture_FailsSayingWhatFits(string op, string hint) =>
        (await Fails("hero.achj", "InvalidValue", "set-frame-region " + op)).ShouldContain(hint);

    [Theory]
    [InlineData("Walk/0", "needs x, y, width, height")]
    [InlineData("Walk/0 region=0,0,8,8 x=3", "not both")]
    [InlineData("Walk/0 region=+16,0,16,32", "x=+16")]
    public async Task NoPartsOrBothForms_Fail(string op, string hint) =>
        (await Fails("hero.achj", "InvalidValue", "set-frame-region " + op)).ShouldContain(hint);

    [Fact]
    public async Task AWidthOnATsx_ResizesTheWholeChain_AndNamesEveryChangedFrame()
    {
        await Ok("tiles.tsx", "delete-frame Walk/2");

        (await Ok("tiles.tsx", "set-frame-region Walk/0 height=32")).ShouldBe(["Walk/0", "Walk/1"]);
    }
}
