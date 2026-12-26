using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>fit-rect-to-pixels puts a rect around what the frame draws.</summary>
public class FitRectToPixelsTests : InlineBatchTests
{
    /// <summary>art.png: a 32x16 sheet whose first 16x16 cell has visible pixels at x 2-4, y 1-7 and whose second is empty.</summary>
    public FitRectToPixelsTests()
    {
        using var art = new SKBitmap(32, 16, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        art.Erase(SKColors.Transparent);
        for (int x = 2; x <= 4; x++)
            for (int y = 1; y <= 7; y++)
                art.SetPixel(x, y, SKColors.Red);
        using var data = art.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(PathOf("art.png"), data.ToArray());
    }

    private const string Frame = "add-frame Idle texture=art.png region=0,0,16,16";
    private static readonly string[] Fit = ["add-shape Idle/1 type=rect name=Body", "fit-rect-to-pixels Idle/1/rect/Body"];

    private AARectSave Body => Frames("hero.achj", "Idle")[1].ShapesSave!.AARectSaves.Single();

    [Fact]
    public async Task Fit_PlacesTheRectAroundTheVisiblePixels()
    {
        await Ok("hero.achj", [Frame, .. Fit]);

        // Pixels 2 to 5 and 1 to 8 of 16: centers 3.5 and 4.5, seen from the middle (8) with Y up.
        (Body.X, Body.Y, Body.ScaleX, Body.ScaleY).ShouldBe((-4.5f, 3.5f, 1.5f, 3.5f));
    }

    [Theory]
    [InlineData("set-frame-flip Idle/1 flipH=true")]
    [InlineData("set-frame-flip Idle/1 flipV=true")]
    [InlineData("set-frame-flip Idle/1 flipDiagonal=true")]
    [InlineData("set-frame-flip Idle/1 flipH=true flipDiagonal=true")]
    [InlineData("set-frame-offset Idle/1 x=3 y=-2")]
    [InlineData("set-frame-scale Idle/1 x=2 y=3")]
    public async Task Fit_MatchesWhatRenderDraws(string change)
    {
        await Ok("hero.achj", [Frame, change, .. Fit]);
        var r = await CliRender("--chain", "Idle", "--frame", "1", "--scale", "1", "--bounds", "-40,-40,80,80", "--background", "transparent");
        r.Code.ShouldBe(0, r.Err);

        using var drawn = SKBitmap.Decode(PathOf("out/Idle_frame1.png"));
        var opaque = (from x in Enumerable.Range(0, 80) from y in Enumerable.Range(0, 80) where drawn.GetPixel(x, y).Alpha > 0 select (x, y)).ToList();
        (Body.X - Body.ScaleX, Body.X + Body.ScaleX).ShouldBe((opaque.Min(p => p.x) - 40f, opaque.Max(p => p.x) + 1 - 40f));
        (Body.Y + Body.ScaleY, Body.Y - Body.ScaleY).ShouldBe((40f - opaque.Min(p => p.y), 40f - (opaque.Max(p => p.y) + 1)));
    }

    [Fact]
    public async Task Fit_WithNoVisiblePixels_Fails() =>
        (await Fails("hero.achj", "InvalidValue", [Frame, "set-frame-region Idle/1 region=16,0,16,16", .. Fit])).ShouldContain("no visible pixels");

    [Fact]
    public async Task Fit_WithAnUnreadableTexture_Fails()
    {
        await Ok("hero.achj", Frame, Fit[0]);
        // Still a PNG by its header, so its size is known but its pixels are not.
        File.WriteAllBytes(PathOf("art.png"), File.ReadAllBytes(PathOf("art.png"))[..33]);

        (await Fails("hero.achj", "TextureUndecodable", Fit[1])).ShouldContain("art.png");
    }

    private async Task<CliOutput> CliRender(params string[] options)
    {
        var (o, e) = (new StringWriter(), new StringWriter());
        var code = await CliApp.RunAsync(["render", PathOf("hero.achj"), "--out", PathOf("out"), .. options], o, e);
        return new CliOutput(code, o.ToString(), e.ToString());
    }

    [Fact]
    public async Task Fit_WithTheTextureGone_FailsNamingIt()
    {
        await Ok("hero.achj", Frame, Fit[0]);
        File.Delete(PathOf("art.png"));

        (await Fails("hero.achj", "TextureNotFound", Fit[1])).ShouldEndWith($"Could not load image: {PathOf("art.png")}");
    }
}
