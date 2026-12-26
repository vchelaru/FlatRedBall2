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

    [Theory]
    [InlineData("Art/2", "'fit-region-to-pixels' needs the field 'x'")]
    [InlineData("Art/2 x=41", "'fit-region-to-pixels' needs the field 'y'")]
    public async Task WithoutAPoint_ItIsRefused(string op, string message)
    {
        await Ok("hero.achj", Cells);

        (await UsageError("hero.achj", "fit-region-to-pixels " + op)).ShouldContain(message);
    }

    [Fact]
    public async Task APoint_ChoosesTheSprite_WithNothingToWarnAbout()
    {
        (await Warnings("hero.achj", [.. Cells, "fit-region-to-pixels Art/2 x=41 y=2"])).ShouldBeEmpty();

        Regions()[2].ShouldBe("40,2,4,2");
    }

    [Fact]
    public async Task SeveralFrames_AllGetTheSpriteAtThePoint()
    {
        await Ok("hero.achj", [.. Cells, "fit-region-to-pixels Art/0-1 x=3 y=5"]);

        Regions().ShouldBe(["2,4,4,8", "2,4,4,8", "32,0,16,16"]);
    }

    [Theory]
    [InlineData("Art/2 x=39 y=2", "the nearest visible one is x=40 y=2")]
    [InlineData("Art/2 x=48 y=0", "not in the 48x16 texture")]
    public async Task APointWithNoVisiblePixel_FailsSayingWhy(string op, string message) =>
        (await Fails("hero.achj", "InvalidValue", [.. Cells, "fit-region-to-pixels " + op])).ShouldContain(message);

    [Fact]
    public async Task ALockedChainOrATilesetIsRefused()
    {
        await Fails("hero.achj", "Locked", [.. Cells, "set-chain-locked Art value=true", "fit-region-to-pixels Art/0 x=3 y=5"]);
        (await Fails("tiles.tsx", "NotSupportedInTsx", "fit-region-to-pixels Walk/0 x=3 y=5")).ShouldContain("set-frame-region");
    }

    [Fact]
    public async Task ATextureThatIsGoneOrUnreadable_Fails()
    {
        await Ok("hero.achj", Cells);
        File.WriteAllBytes(PathOf("art.png"), File.ReadAllBytes(PathOf("art.png"))[..33]);
        (await Fails("hero.achj", "TextureUndecodable", "fit-region-to-pixels Art/0 x=3 y=5")).ShouldContain("art.png");
        File.Delete(PathOf("art.png"));
        (await Fails("hero.achj", "TextureNotFound", "fit-region-to-pixels Art/0 x=3 y=5")).ShouldContain("art.png");
    }
}
