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
        r.Err.ShouldContain("replaced Walk_frame0.png, which was there already. To keep both, give another --out.");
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
