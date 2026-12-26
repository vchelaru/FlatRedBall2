using System.Text.Json;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>diff, render --before and describe --pixels, on a sheet where each 16x32 cell of the fixture's Walk holds one 4x4 block.</summary>
public class DiffCommandTests : InlineBatchTests
{
    /// <summary>Blocks of art.png (48x32): red at 2,4 of the first cell, green at 6,20 of the second, none in the third.</summary>
    public DiffCommandTests()
    {
        WriteArt("sheet.png", (2, 4, SKColors.Red), (22, 20, SKColors.Green));
        File.Copy(PathOf("hero.achj"), PathOf("old.achj"));
    }

    private void WriteArt(string file, params (int X, int Y, SKColor Color)[] blocks)
    {
        using var art = new SKBitmap(48, 32, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        art.Erase(SKColors.Transparent);
        foreach (var (left, top, color) in blocks)
            for (int i = 0; i < 16; i++) art.SetPixel(left + i % 4, top + i / 4, color);
        using var data = art.Encode(SKEncodedImageFormat.Png, 100);
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file))!);
        File.WriteAllBytes(PathOf(file), data.ToArray());
    }

    private async Task<string[]> Diff(params string[] more)
    {
        var r = await Run(["diff", PathOf("old.achj"), PathOf("hero.achj"), .. more]);
        r.Code.ShouldBe(0, r.Out + r.Err);
        return r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    [Fact]
    public async Task TheSameData_HasNoDifferences() => (await Diff()).ShouldBe(["No differences."]);

    [Fact]
    public async Task ChangedFields_AreListed_WithThePixelsThatLookDifferent()
    {
        // Moved by 2, the 4x4 block uncovers 8 pixels and covers 8 others. A length changes nothing drawn.
        await Ok("hero.achj", "set-frame-offset Walk/0 x=2", "set-frame-length Walk/1 length=0.5", "set-chain-loop Idle value=false",
            "set-rect Walk/2/rect/Hitbox x=3", "delete-shape Walk/2/circle/Foot", "add-frame-event Walk/2 name=Step");

        (await Diff()).ShouldBe([
            "Walk/0: offset.x 0 -> 2; 16 pixels changed",
            "Walk/1: length 0.1 -> 0.5; looks the same",
            "Walk/2: rect/Hitbox.x 1 -> 3; circle/Foot x=0 y=-8 radius=3 -> none; event/0 none -> name=Step; looks the same",
            "Idle: loop true -> false",
            "3 frame(s) changed, 1 of them look different; 0 added, 0 removed."]);
    }

    [Fact]
    public async Task AFrameAddedInTheMiddle_DoesNotChangeTheLaterOnes()
    {
        await Ok("hero.achj", "duplicate-frame Walk/0 to=Walk index=1", "set-frame-region Walk/1 x=1", "delete-chain Idle", "add-chain Run", "duplicate-frame Walk/0 to=Run");

        (await Diff()).ShouldBe([
            "Walk/1: frame added",
            "Run: chain added (1 frames)",
            "Idle: chain removed (1 frames)",
            "0 frame(s) changed, 0 of them look different; 2 added, 1 removed."]);
    }

    [Theory]
    [InlineData]
    [InlineData("--chain", "Walk")]
    public async Task AnotherUnit_IsOneChange_AndLengthsAreComparedAsTimes(params string[] chain)
    {
        await Ok("old.achj", "set-frame-length Walk/1 length=0.0333");
        File.Copy(PathOf("old.achj"), PathOf("hero.achj"), true);
        await Ok("hero.achj", "set-unit unit=millisecond");
        (await Diff(chain)).ShouldBe(["unit Second -> Millisecond", "0 frame(s) changed, 0 of them look different; 0 added, 0 removed."]);

        // The new file's unit, so both sides of a change can be compared.
        await Ok("hero.achj", "set-frame-length Walk/0 length=250");
        (await Diff(chain))[1].ShouldBe("Walk/0: length 100 -> 250; looks the same");

        await Ok("hero.achj", "set-frame-length Walk/0 length=100", "duplicate-frame Walk/0 to=Walk index=1", "set-frame-region Walk/1 x=1");
        (await Diff(chain)).ShouldBe(["unit Second -> Millisecond", "Walk/1: frame added", "0 frame(s) changed, 0 of them look different; 1 added, 0 removed."]);
    }

    [Fact]
    public async Task ATokenBinding_IsAChange()
    {
        Write("Boss.tokens.json", """{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }""");
        await Ok("hero.achj", "bind-token Walk/0 property=RelativeX token=Eye.Spread file=Boss.tokens.json",
            "bind-token Walk/2/rect/Hitbox property=ScaleX token=Eye.Spread file=Boss.tokens.json");

        var lines = await Diff("--chain", "Walk");

        lines[0].ShouldBe("tokenFile.Boss none -> Boss.tokens.json");
        lines[1].ShouldStartWith("Walk/0: offset.x 0 -> 24; token.RelativeX none -> {Boss:Eye.Spread}; ");
        lines[2].ShouldContain("rect/Hitbox.token.ScaleX none -> {Boss:Eye.Spread}");
    }

    [Fact]
    public async Task PicturesTooLargeToDraw_AreAWarning_AndTheFieldsAreStillCompared()
    {
        await Ok("hero.achj", "set-frame-offset Walk/0 x=100000");

        var lines = await Diff();

        lines[0].ShouldBe("Walk/0: offset.x 0 -> 100000");
        lines[1].ShouldStartWith("warning: No pixels were compared: ");
        lines[1].ShouldEndWith("Compare fewer frames with --chain.");
        lines[1].ShouldNotContain("scale");
    }

    [Fact]
    public async Task ArtThatChanged_ShowsWhenNoFieldDid()
    {
        Directory.CreateDirectory(PathOf("was"));
        File.Copy(PathOf("hero.achj"), PathOf("was/hero.achj"));
        WriteArt("was/sheet.png", (2, 4, SKColors.Red), (22, 20, SKColors.Blue));

        var r = await Run("diff", PathOf("was/hero.achj"), PathOf("hero.achj"));

        r.Out.ShouldContain("Walk/1: same fields, other art; 16 pixels changed");
        r.Out.ShouldNotContain("Walk/0");
    }

    [Fact]
    public async Task ChainOrder_AndDataDescribeDoesNotShow_AreSaid()
    {
        await Ok("hero.achj", "reorder-chain Idle index=0");
        (await Diff())[0].ShouldBe("chain order Walk, Idle -> Idle, Walk");

        Write("hero.achj", File.ReadAllText(PathOf("old.achj")).Replace("\"z\": 0", "\"z\": 5"));
        (await Diff()).ShouldBe(["Nothing that describe shows differs, but the files do not hold the same data."]);
    }

    [Fact]
    public async Task AMissingTexture_IsAWarning_AndTheFieldsAreStillCompared()
    {
        await Ok("hero.achj", "set-frame-length Walk/1 length=0.5");
        File.Delete(PathOf("sheet.png"));

        var lines = await Diff();

        lines[0].ShouldBe("Walk/1: length 0.1 -> 0.5");
        lines[1].ShouldMatch("^warning: Texture '.*sheet.png' not found, so the pixels of the frames that use it were not compared.$");
    }

    [Fact]
    public async Task Json_HoldsTheSame()
    {
        await Ok("hero.achj", "set-frame-offset Walk/0 x=2");
        using var doc = JsonDocument.Parse(string.Concat(await Diff("--json", "--chain", "W*")));

        doc.RootElement.GetProperty("same").GetBoolean().ShouldBeFalse();
        var frame = doc.RootElement.GetProperty("chains")[0].GetProperty("frames")[0];
        frame.GetProperty("after").GetString().ShouldBe("Walk/0");
        frame.GetProperty("pixels").GetInt32().ShouldBe(16);
        frame.GetProperty("fields")[0].GetRawText().ReplaceLineEndings("").Replace(" ", "").ShouldBe("{\"field\":\"offset.x\",\"before\":\"0\",\"after\":\"2\"}");
    }

    [Theory]
    [InlineData(2, "needs two files", "diff", "old.achj")]
    [InlineData(1, "No chain matches 'Wlk'", "diff", "old.achj", "hero.achj", "--chain", "Wlk")]
    [InlineData(1, "File not found", "diff", "gone.achj", "hero.achj")]
    [InlineData(1, ".achx, .achj", "diff", "old.achj", "tiles.tsx")]
    [InlineData(2, "leave out --at and --frame", "render", "hero.achj", "--before", "old.achj", "--out", "out", "--frame", "0")]
    [InlineData(2, "--summary leaves out", "describe", "hero.achj", "--pixels", "--summary")]
    public async Task Refusals_SayWhy(int code, string says, params string[] args)
    {
        var r = await Run([.. args.Select(a => a.Contains('.') || a == "out" ? PathOf(a) : a)]);

        r.Code.ShouldBe(code, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain(says);
    }

    // ---- render --before ----

    private async Task<(SKBitmap Sheet, CliOutput Output)> Pairs(params string[] more)
    {
        var r = await Run(["render", PathOf("hero.achj"), "--before", PathOf("old.achj"), "--out", PathOf("out"), "--scale", "1", "--background", "black", .. more]);
        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.Trim().ShouldEndWith("hero_before_after.png");
        return (SKBitmap.Decode(r.Out.Trim()), r);
    }

    private static int Count(SKBitmap image, SKColor color) => image.Pixels.Count(p => p == color);

    [Fact]
    public async Task RenderBefore_ShowsOnlyTheFramesThatDiffer_AsPairs()
    {
        await Ok("hero.achj", "set-frame-offset Walk/0 x=2");

        using var sheet = (await Pairs()).Sheet;

        Count(sheet, SKColors.Red).ShouldBe(32); // the first frame's block twice
        Count(sheet, SKColors.Green).ShouldBe(0);
        var reds = Enumerable.Range(0, sheet.Width * sheet.Height).Where(i => sheet.Pixels[i] == SKColors.Red).ToList();
        reds.Select(i => i / sheet.Width).Distinct().Count().ShouldBe(4); // side by side, not one above the other
    }

    [Fact]
    public async Task RenderBefore_WithAChain_ShowsAllItsFrames()
    {
        using var sheet = (await Pairs("--chain", "Walk")).Sheet;

        Count(sheet, SKColors.Red).ShouldBe(32);
        Count(sheet, SKColors.Green).ShouldBe(32);
    }

    [Fact]
    public async Task RenderBefore_AnAddedFrame_HasAnEmptyBefore()
    {
        await Ok("hero.achj", "duplicate-frame Walk/0 to=Idle");

        using var sheet = (await Pairs()).Sheet;

        Count(sheet, SKColors.Red).ShouldBe(16);
    }

    [Fact]
    public async Task RenderBefore_WithNoDifference_DrawsNothing_AndSaysSo()
    {
        var r = await Run("render", PathOf("hero.achj"), "--before", PathOf("old.achj"), "--out", PathOf("out"));

        r.Code.ShouldBe(0);
        r.Err.ShouldContain("no frame differs");
        Directory.Exists(PathOf("out")).ShouldBeFalse();
    }

    [Fact]
    public async Task RenderBefore_SaysWhichPixelsWereNotCompared()
    {
        File.Delete(PathOf("sheet.png"));

        var r = await Run("render", PathOf("hero.achj"), "--before", PathOf("old.achj"), "--out", PathOf("out"));

        r.Err.ShouldContain("sheet.png' not found, so the pixels of the frames that use it were not compared.");
    }

    // ---- describe --pixels ----

    [Fact]
    public async Task DescribePixels_GivesWhereTheArtIsDrawn_WithOffsetFlipAndScale()
    {
        // The first block is at -6 to -2 across and 8 to 12 up, from the middle of its 16x32 cell.
        async Task<string> First() => (await Run("describe", PathOf("hero.achj"), "--pixels")).Out.Split('\n').First(l => l.Contains(" pixels ")).Trim();
        (await First()).ShouldBe("pixels x -6 to -2, y 8 to 12");

        await Ok("hero.achj", "set-frame-flip Walk/0 flipH=true", "set-frame-offset Walk/0 x=10 y=1");
        (await First()).ShouldBe("pixels x 12 to 16, y 9 to 13");

        await Ok("hero.achj", "set-frame-scale Walk/0 y=2");
        (await First()).ShouldBe("pixels x 12 to 16, y 17 to 25");
    }

    [Fact]
    public async Task DescribePixels_SaysWhenThereAreNone_OrTheTextureIsMissing()
    {
        (await Run("describe", PathOf("hero.achj"), "--pixels")).Out.ShouldContain("pixels none visible");
        (await Run("describe", PathOf("hero.achj"))).Out.ShouldNotContain("pixels");

        await Ok("hero.achj", "clear-frame-texture Idle/0");
        File.Delete(PathOf("sheet.png"));
        var json = (await Run("describe", PathOf("hero.achj"), "--pixels", "--json")).Out;
        json.ShouldContain("texture 'sheet.png' not found".Replace("'", "\\u0027"));
    }

    [Fact]
    public async Task AFileInUvCoordinates_ReadsTheSamePixels()
    {
        Write("uv.achj", """
            {"timeMeasurementUnit":"Second","coordinateType":"UV","animationChains":[{"name":"Walk","frames":[
              {"textureName":"sheet.png","frameLength":0.1,"leftCoordinate":0,"rightCoordinate":0.33333334,"topCoordinate":0,"bottomCoordinate":1}]}]}
            """);

        (await Run("describe", PathOf("uv.achj"), "--pixels")).Out.ShouldContain("pixels x -6 to -2, y 8 to 12");
        var diff = (await Run("diff", PathOf("uv.achj"), PathOf("hero.achj"), "--chain", "Walk")).Out;
        diff.ShouldNotContain("region");
        diff.ShouldStartWith("coordinateType UV -> Pixel");
    }

    [Fact]
    public async Task DescribePixels_WorksOnATileset()
    {
        (await Run("describe", PathOf("tiles.tsx"), "--pixels")).Out.ShouldContain("pixels x -6 to -2, y 0 to 4");
    }
}
