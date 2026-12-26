using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>render with several files, or --columns: one image with a column per file or chain and a row per frame.</summary>
public class RenderColumnsTests : InlineBatchTests
{
    /// <summary>Each file has its own sheet: one 4x4 block at 2,4 of the first 16x32 cell (Walk/0), in the file's color.</summary>
    public RenderColumnsTests()
    {
        WriteArt("sheet.png", SKColors.Red);
        foreach (var (name, color) in new[] { ("b", SKColors.Lime), ("c", SKColors.Blue) })
        {
            Directory.CreateDirectory(PathOf(name));
            WriteArt($"{name}/sheet.png", color);
            File.Copy(PathOf("hero.achj"), PathOf($"{name}/{name}.achj"));
        }
    }

    private void WriteArt(string file, SKColor color)
    {
        using var art = new SKBitmap(48, 32, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        art.Erase(SKColors.Transparent);
        for (int i = 0; i < 16; i++) art.SetPixel(2 + i % 4, 4 + i / 4, color);
        using var data = art.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(PathOf(file), data.ToArray());
    }

    private async Task<(SKBitmap Image, CliOutput Output)> Render(string[] files, params string[] more)
    {
        var r = await Run(["render", .. files.Select(PathOf), "--out", PathOf("out"), "--background", "black", .. more.Any(m => m.StartsWith("--scale")) ? more : [.. more, "--scale", "1"]]);
        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.Trim().ShouldEndWith("hero_columns.png");
        return (SKBitmap.Decode(r.Out.Trim()), r);
    }

    // The left and top edge of each 4x4 block of the color.
    private static List<(int X, int Y)> Blocks(SKBitmap image, SKColor color) =>
        [.. from y in Enumerable.Range(1, image.Height - 1) from x in Enumerable.Range(1, image.Width - 1)
            where image.GetPixel(x, y) == color && image.GetPixel(x - 1, y) != color && image.GetPixel(x, y - 1) != color select (x, y)];

    [Fact]
    public async Task SeveralFiles_AreAColumnEach_WithTheirOwnTexture_AndARowPerFrame()
    {
        var (image, r) = await Render(["hero.achj", "b/b.achj", "c/c.achj"], "--chain", "Walk");
        using var _ = image;

        r.Err.ShouldBeEmpty();
        var (red, lime, blue) = (Blocks(image, SKColors.Red).ShouldHaveSingleItem(), Blocks(image, SKColors.Lime).ShouldHaveSingleItem(), Blocks(image, SKColors.Blue).ShouldHaveSingleItem());
        new[] { lime.Y, blue.Y }.ShouldAllBe(y => y == red.Y);
        (lime.X - red.X).ShouldBeGreaterThan(0);
        (blue.X - lime.X).ShouldBe(lime.X - red.X);

        // Each frame adds one row of the same height.
        using var one = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--frame", "0")).Image;
        using var two = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--frame", "0-1")).Image;
        two.Height.ShouldBeGreaterThan(one.Height);
        (image.Height - two.Height).ShouldBe(two.Height - one.Height);
    }

    [Fact]
    public async Task AFlippedFrame_IsMirroredAsInTheGame()
    {
        await Ok("b/b.achj", "set-frame-flip Walk/0 flipH=true");

        using var plain = (await Render(["hero.achj", "c/c.achj"], "--chain", "Walk", "--bounds", "-8,-16,16,32")).Image;
        using var flipped = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--bounds", "-8,-16,16,32")).Image;

        // The block starts 2 pixels from the left of its 16 pixel cell, so 10 when mirrored.
        (Blocks(flipped, SKColors.Lime)[0].X - Blocks(plain, SKColors.Blue)[0].X).ShouldBe(8);
    }

    [Fact]
    public async Task OneFile_WithColumns_IsAColumnPerChain()
    {
        await Ok("hero.achj", "duplicate-chain Walk name=Other", "delete-frame Other/2");

        using var image = (await Render(["hero.achj"], "--columns")).Image;

        var reds = Blocks(image, SKColors.Red);
        reds.Count.ShouldBeGreaterThanOrEqualTo(2);
        reds.Select(b => b.Y).Distinct().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task AChainOneFileDoesNotHave_IsSaid_AndItsColumnStaysEmpty()
    {
        await Ok("b/b.achj", "delete-chain Walk");

        var (image, r) = await Render(["hero.achj", "b/b.achj"], "--chain", "Walk");
        using var _ = image;

        r.Err.ShouldContain("b.achj does not have 'Walk', so its column is empty there.");
        Blocks(image, SKColors.Red).Count.ShouldBe(1);
        Blocks(image, SKColors.Lime).ShouldBeEmpty();
    }

    [Fact]
    public async Task AFrameOnlyOneFileHas_IsDrawn_InItsOwnRow()
    {
        // Red has its block in frames 0 and 3, lime in 0 only.
        await Ok("hero.achj", "duplicate-frame Walk/0 to=Walk");
        (string, int)[] Rows(SKBitmap image) => [.. Blocks(image, SKColors.Red).Select(b => ("red", b.Y)), .. Blocks(image, SKColors.Lime).Select(b => ("lime", b.Y))];

        using var both = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--frame", "3,0", "--bounds=-8,-16,16,32")).Image;
        var rows = Rows(both);
        rows.Length.ShouldBe(3);
        rows[2].ShouldBe(("lime", rows[1].Item2)); // frame 0 is the second row
        rows[0].Item2.ShouldBeLessThan(rows[1].Item2);

        using var one = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--frame", "3")).Image;
        Rows(one).ShouldHaveSingleItem().Item1.ShouldBe("red");
        // "none" is written in the other column.
        Enumerable.Range(one.Width * 2 / 3, one.Width / 3).SelectMany(x => Enumerable.Range(28, one.Height - 28).Select(y => one.GetPixel(x, y))).ShouldContain(SKColors.White);
    }

    [Fact]
    public async Task AFrameOnlyOneChainHas_IsDrawn_WithColumns()
    {
        await Ok("hero.achj", "duplicate-chain Walk name=Other", "duplicate-frame Walk/0 to=Walk");

        using var image = (await Render(["hero.achj"], "--columns", "--frame", "3")).Image;

        Blocks(image, SKColors.Red).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ManyRows_ContinueInABlockAtTheRight()
    {
        await Ok("hero.achj", [.. Enumerable.Range(0, 60).Select(_ => "duplicate-frame Walk/0 to=Walk")]);

        using var image = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--bounds", "-8,-16,16,32")).Image;

        image.Height.ShouldBeLessThan(1050);
        var reds = Blocks(image, SKColors.Red);
        reds.Count.ShouldBe(61);
        // The blocks start on the same row, and each has its own titles above it.
        var tops = reds.Where(b => b.Y == reds[0].Y).ToList();
        tops.Count.ShouldBeGreaterThan(1);
        foreach (var top in tops)
            Enumerable.Range(top.X, 20).SelectMany(x => Enumerable.Range(8, 14).Select(y => image.GetPixel(x, y))).ShouldContain(SKColors.White);
    }

    [Theory]
    [InlineData]
    [InlineData("--grid")]
    public async Task WhatIsEmptyInEveryFrame_IsCutOff(params string[] grid)
    {
        using var auto = (await Render(["hero.achj", "b/b.achj"], ["--chain", "Walk", "--scale=2", .. grid])).Image;
        using var whole = (await Render(["hero.achj", "b/b.achj"], ["--chain", "Walk", "--scale=2", "--bounds=-8,-16,16,32", .. grid])).Image;

        // The 4x4 block at 2x with 2 pixels around it is 12 high, less than a label's 20.
        auto.Height.ShouldBe(8 + 20 + 3 * (20 + 8));
        whole.Height.ShouldBe(8 + 20 + 3 * (64 + 8));
        auto.Pixels.Count(p => p == SKColors.Red).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Times_AreRowsToo()
    {
        using var image = (await Render(["hero.achj", "b/b.achj"], "--chain", "Walk", "--at", "0,0.05")).Image;

        Blocks(image, SKColors.Red).Select(b => b.Y).Distinct().Count().ShouldBe(2);
    }

    [Theory]
    [InlineData("empty.achj", "--columns", "--frame", "0")]
    [InlineData("empty.achj", "--columns", "--at", "0")]
    [InlineData("empty.achj", "empty2.achj", "--frame", "0")]
    [InlineData("noframes.achj", "--columns", "--frame", "0")]
    [InlineData("noframes.achj", "empty.achj")]
    public async Task NoFramesAnywhere_IsNothingToDraw(params string[] args)
    {
        await Ok("hero.achj", "delete-chain *");
        foreach (var file in new[] { "empty.achj", "empty2.achj", "noframes.achj" }) File.Copy(PathOf("hero.achj"), PathOf(file));
        await Ok("noframes.achj", "add-chain Walk");

        var r = await Run(["render", .. args.Select(a => a.Contains('.') ? PathOf(a) : a), "--out", PathOf("out")]);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("Nothing to draw: the chains have no frames.");
    }

    [Theory]
    [InlineData(2, "give the old one as another file", "hero.achj", "b/b.achj", "--before", "c/c.achj")]
    [InlineData(2, "--gif is for one file without --columns", "hero.achj", "--columns", "--gif")]
    [InlineData(2, "a.seqj is a sequence file", "hero.achj", "a.seqj")]
    [InlineData(1, "No chain matches 'Wlk'", "hero.achj", "b/b.achj", "--chain", "Wlk")]
    [InlineData(1, "File not found", "hero.achj", "gone.achj")]
    [InlineData(1, "hero.achj: ", "hero.achj", "b/b.achj", "--chain", "Walk", "--frame", "9")]
    public async Task Refusals_SayWhy(int code, string says, params string[] args)
    {
        var r = await Run(["render", .. args.Select(a => a.Contains('.') ? PathOf(a) : a), "--out", PathOf("out")]);

        r.Code.ShouldBe(code, r.Out + r.Err);
        r.Err.ShouldContain(says);
        Directory.Exists(PathOf("out")).ShouldBeFalse();
    }
}
