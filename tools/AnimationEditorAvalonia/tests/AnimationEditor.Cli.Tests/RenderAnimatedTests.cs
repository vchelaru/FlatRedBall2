using AnimationEditor.Core.Export;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Utilities;
using AnimationEditor.Views.Export;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

public class RenderAnimatedTests : IDisposable
{
    private readonly CliWorkspace _w = new("hero.achj", "sheet.png");

    public void Dispose() => _w.Dispose();

    // What the editor's Export as GIF/WebP writes for the chain with the same choices.
    private byte[] EditorExport(AnimatedImageFormat format, int scale)
    {
        var list = AnimationFileLoader.Load(_w.PathOf("hero.achj")).List;
        var chain = list.AnimationChains.Single(c => c.Name == "Walk");
        string texture = _w.PathOf("sheet.png");
        var options = new AnimationExportOptions(format.FrameRates[0], Transparent: true, BackgroundArgb: 0, scale);
        return AnimatedImageRenderers.Render(format, [new ExportSourceChain(chain, FrameLengthUnit.Of(list))], _ => texture, 1f, options);
    }

    [Fact]
    public async Task Gif_WritesTheEditorsGifOfTheChain()
    {
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--gif", "--scale", "2", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        var file = _w.PathOf("out/Walk.gif");
        r.Out.Trim().ShouldBe(Path.GetFullPath(file));
        File.ReadAllBytes(file).ShouldBe(EditorExport(AnimatedImageFormat.Gif, 2));
    }

    [Fact]
    public async Task Webp_WritesTheEditorsWebp_AtTheDefaultScale()
    {
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--webp", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        File.ReadAllBytes(_w.PathOf("out/Walk.webp")).ShouldBe(EditorExport(AnimatedImageFormat.Webp, 4));
    }

    [Theory]
    [InlineData("--frame", "0")]
    [InlineData("--at", "0.1")]
    [InlineData("--sheet", null)]
    [InlineData("--shapes", null)]
    [InlineData("--grid", null)]
    [InlineData("--bounds", "0,0,8,8")]
    [InlineData("--webp", null)]
    public async Task Gif_WithAnOptionForStills_IsAUsageError(string option, string? value)
    {
        string[] args = ["render", _w.PathOf("hero.achj"), "--gif", "--out", _w.PathOf("out"), option, .. value is null ? Array.Empty<string>() : [value]];

        var r = await _w.RunAsync(args);

        r.Code.ShouldBe(2);
        Directory.Exists(_w.PathOf("out")).ShouldBeFalse();
    }

    [Fact]
    public async Task Gif_OnASequenceFile_IsAUsageError_NamingChains()
    {
        var seqj = _w.PathOf("hero.seqj");
        (await _w.RunAsync("new", seqj)).Code.ShouldBe(0);

        var r = await _w.RunAsync("render", seqj, "--gif", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(2);
        r.Err.ShouldContain(".achx/.achj chains");
    }
}
