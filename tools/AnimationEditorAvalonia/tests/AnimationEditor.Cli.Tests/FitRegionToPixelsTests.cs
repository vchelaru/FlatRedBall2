using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>fit-region-to-pixels finds a sprite's region as the Magic Wand does.</summary>
public class FitRegionToPixelsTests : InlineBatchTests
{
    /// <summary>
    /// art.png, 48x16, in 16x16 cells: a body at x 2-5, y 4-11 with a loose pixel at 8,1; a body at x 20-34, y 6-9 that crosses into
    /// the third cell; and a piece in the third cell at x 40-43, y 2-3.
    /// </summary>
    public FitRegionToPixelsTests()
    {
        using var art = new SKBitmap(48, 16, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        art.Erase(SKColors.Transparent);
        void Fill(int left, int top, int right, int bottom)
        {
            for (int x = left; x <= right; x++)
                for (int y = top; y <= bottom; y++) art.SetPixel(x, y, SKColors.Red);
        }
        Fill(2, 4, 5, 11);
        Fill(8, 1, 8, 1);
        Fill(20, 6, 34, 9);
        Fill(40, 2, 43, 3);
        using var data = art.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(PathOf("art.png"), data.ToArray());
    }

    private static readonly string[] Cells = ["add-chain Art", "add-frames-grid Art texture=art.png cellWidth=16 cellHeight=16 columns=3 rows=1"];

    private string[] Regions() => Frames("hero.achj", "Art").Select(f => FormattableString.Invariant(
        $"{f.LeftCoordinate},{f.TopCoordinate},{f.RightCoordinate - f.LeftCoordinate},{f.BottomCoordinate - f.TopCoordinate}")).ToArray();

    [Fact]
    public async Task ManyFrames_EachGetsTheSpriteAtItsMiddle_AndSurprisesAreSaid()
    {
        await Ok("hero.achj", Cells);

        var warnings = await Warnings("hero.achj", "fit-region-to-pixels Art/0-1");

        Regions().ShouldBe(["2,4,4,8", "20,6,15,4", "32,0,16,16"]);
        warnings.Length.ShouldBe(2);
        warnings[0].ShouldStartWith("Art/0: the old region 0,0,16,16 also has visible pixels outside the new one, 2,4,4,8.");
        warnings[1].ShouldStartWith("Art/1: the art goes on outside the old region 16,0,16,16, so the new one is 20,6,15,4.");
    }

    [Fact]
    public async Task APoint_ChoosesTheSprite_WithNothingToWarnAbout()
    {
        (await Warnings("hero.achj", [.. Cells, "fit-region-to-pixels Art/2 x=41 y=2"])).ShouldBeEmpty();

        Regions()[2].ShouldBe("40,2,4,2");
    }

    [Theory]
    [InlineData("Art/2 x=39 y=2", "the nearest visible one is x=40 y=2")]
    [InlineData("Art/2 x=48 y=0", "not in the 48x16 texture")]
    [InlineData("Art/2 x=3", "Give both x and y")]
    [InlineData("Art/0", "has no visible pixels in its region 10,10,4,4; give the x and y")]
    public async Task NothingToStartFrom_FailsSayingWhatToGive(string op, string message) =>
        (await Fails("hero.achj", "InvalidValue", [.. Cells, "set-frame-region Art/0 region=10,10,4,4", "fit-region-to-pixels " + op])).ShouldContain(message);

    [Fact]
    public async Task ALockedChainOrATilesetIsRefused()
    {
        await Fails("hero.achj", "Locked", [.. Cells, "set-chain-locked Art value=true", "fit-region-to-pixels Art/0"]);
        (await Fails("tiles.tsx", "NotSupportedInTsx", "fit-region-to-pixels Walk/0")).ShouldContain("set-frame-region");
    }

    [Fact]
    public async Task ATextureThatIsGoneOrUnreadable_Fails()
    {
        await Ok("hero.achj", Cells);
        File.WriteAllBytes(PathOf("art.png"), File.ReadAllBytes(PathOf("art.png"))[..33]);
        (await Fails("hero.achj", "TextureUndecodable", "fit-region-to-pixels Art/0")).ShouldContain("art.png");
        File.Delete(PathOf("art.png"));
        (await Fails("hero.achj", "TextureNotFound", "fit-region-to-pixels Art/0")).ShouldContain("art.png");
    }
}
