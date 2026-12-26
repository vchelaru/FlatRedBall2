using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>Where render writes: a folder, or one picture; and what it says about a picture that was there.</summary>
public class RenderOutputTests : InlineBatchTests
{
    private Task<CliOutput> Render(string to, params string[] more) => Run(["render", PathOf("hero.achj"), "--chain", "Walk", "--out", PathOf(to), .. more]);

    [Fact]
    public async Task APictureThatWasThere_IsReplaced_AndNamed()
    {
        (await Render("out", "--frame", "0")).Err.ShouldBeEmpty();

        var r = await Render("out", "--frame", "0-1");

        r.Code.ShouldBe(0);
        r.Err.ShouldContain("replaced Walk_frame0.png (already there). To keep both, give another --out.");
        r.Out.ShouldNotContain("replaced");
    }

    [Theory]
    [InlineData("deep/review.png", "--sheet")]
    [InlineData("review.png", "--frame", "1")]
    [InlineData("review.png", "--before", "hero.achx")]
    [InlineData("Review.GIF", "--gif")]
    public async Task OnePicture_CanBeNamed(string to, params string[] more)
    {
        var r = await Render(to, [.. more.Select(m => m.EndsWith(".achx") ? PathOf(m) : m)]);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.Trim().ShouldBe(Path.GetFullPath(PathOf(to)));
        File.Exists(PathOf(to)).ShouldBeTrue();
        Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(PathOf(to)))!).ShouldNotContain(f => f.EndsWith("Walk_sheet.png"));
    }

    [Theory]
    [InlineData("is one picture, and this draws 3; add --sheet", "review.png", "--frame", "*")]
    [InlineData("is a .png, and this draws a .gif", "review.png", "--gif")]
    [InlineData("is a .jpg, and this draws a .png", "review.jpg", "--sheet")]
    public async Task APictureThatDoesNotFit_IsRefused(string says, string to, params string[] more)
    {
        var r = await Render(to, more);

        r.Code.ShouldBe(2, r.Out + r.Err);
        r.Err.ShouldContain(says);
        Path.Exists(PathOf(to)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("sheet.png", "--chain", "Idle", "--sheet")] // Idle's own frames do not use it
    [InlineData("sheet.png", "--chain", "Walk", "--frame", "0")]
    [InlineData("sheet.png", "--before", "hero.achx")]
    [InlineData("sheet.png", "--columns")]
    [InlineData(".", "--chain", "Walk", "--frame", "1")]
    public async Task TheArtOfTheFile_IsNeverReplaced(string to, params string[] more)
    {
        File.Copy(PathOf("sheet.png"), PathOf("Walk_frame1.png"));
        await Ok("hero.achj", "set-frame-texture Idle/* texture=Walk_frame1.png");
        var art = new[] { "sheet.png", "Walk_frame1.png" };
        var before = art.Select(a => File.ReadAllBytes(PathOf(a))).ToArray();

        var r = await Run(["render", PathOf("hero.achj"), .. more.Select(m => m.EndsWith(".achx") ? PathOf(m) : m), "--out", PathOf(to)]);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("is art of the file being drawn, so it was not replaced. Give --out another name or folder.");
        art.Select(a => File.ReadAllBytes(PathOf(a))).ShouldBe(before);
    }

    [Fact]
    public async Task ASequence_DoesNotReplaceTheArtItPlaysEither()
    {
        await Ok("hero.achj", "rename-chain Walk to=Walk2");
        Write("a.seqj", """{ "version": 1, "sources": ["hero.achj"], "sequences": [{ "name": "Run", "loop": true, "tracks": [{ "name": "Body", "chains": [{ "source": "hero.achj", "chain": "Walk2", "start": 0 }] }] }] }""");
        var before = File.ReadAllBytes(PathOf("sheet.png"));

        var r = await Run("render", PathOf("a.seqj"), "--at", "0", "--out", PathOf("sheet.png"));

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("is art of the file being drawn");
        File.ReadAllBytes(PathOf("sheet.png")).ShouldBe(before);
    }

    [Fact]
    public async Task AfterTile_WithOnlyABoxChanged_DoesNotSayItLooksTheSame()
    {
        // A label's width shows what it says: the same picture with a longer label is wider.
        File.Copy(PathOf("hero.achj"), PathOf("old.achj"));
        async Task<int> Width()
        {
            var r = await Run("render", PathOf("hero.achj"), "--before", PathOf("old.achj"), "--chain", "Walk", "--scale", "1", "--out", PathOf("out"));
            using var image = SkiaSharp.SKBitmap.Decode(r.Out.Trim());
            return image.Width;
        }
        var same = await Width();

        await Ok("hero.achj", "set-frame-length Walk/2 length=0.5", "set-rect Walk/2/rect/Hitbox x=3", "set-circle Walk/2/circle/Foot radius=5");

        (await Width()).ShouldBeGreaterThan(same);
    }
}
