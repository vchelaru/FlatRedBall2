using AnimationEditor.Core.Export;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Utilities;
using AnimationEditor.Views.Export;
using FlatRedBall2.AnimationEditorCommon;
using System.Text.Json;
using Shouldly;
using SkiaSharp;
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

    // A 48x32 frame of the same sheet, shown on a second track from 0.2 s, behind Walk.
    private const string WideChain = """
        {"fileRelativeTextures":true,"timeMeasurementUnit":"Second","coordinateType":"Pixel","animationChains":[
          {"name":"Big","frames":[{"textureName":"sheet.png","frameLength":0.3,
            "leftCoordinate":0,"rightCoordinate":48,"topCoordinate":0,"bottomCoordinate":32}]}]}
        """;

    // Walk (0.4 s) glides its offset from x 0 to 8 over its first frame; Big joins on another track at 0.2 and plays to 0.5.
    private async Task<string> WriteSequence()
    {
        (await _w.RunAsync("edit", _w.PathOf("hero.achj"), "--op", "set-frame-offset Walk/1 x=8", "--op", "set-frame-keyframe-curve Walk/0 group=offset curve=linear")).Code.ShouldBe(0);
        _w.Write("wide.achj", WideChain);
        var save = new SequenceListSave();
        save.Sources.Add("hero.achj");
        save.Sources.Add("wide.achj");
        var seq = new SequenceSave { Name = "Run" };
        seq.Tracks.Add(new SequenceTrackSave { Name = "Body", Chains = { new SequenceChainReferenceSave { Source = "hero.achj", Chain = "Walk", Start = 0 } } });
        seq.Tracks.Add(new SequenceTrackSave { Name = "Wide", Chains = { new SequenceChainReferenceSave { Source = "wide.achj", Chain = "Big", Start = 0.2 } } });
        save.Sequences.Add(seq);
        var path = _w.PathOf("hero.seqj");
        save.Save(path);
        return path;
    }

    // Each frame of an animated image, composited, as RGBA, with the time it starts at in seconds.
    private static List<(double Start, byte[] Rgba)> DecodeFrames(byte[] image)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(image));
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap(info);
        var frames = new List<(double, byte[])>();
        int startMs = 0;
        for (int i = 0; i < codec.FrameCount; i++)
        {
            var frameInfo = codec.FrameInfo[i];
            codec.GetPixels(info, bitmap.GetPixels(), new SKCodecOptions(i, frameInfo.RequiredFrame < 0 ? -1 : i - 1)).ShouldBe(SKCodecResult.Success);
            frames.Add((startMs / 1000.0, bitmap.Bytes));
            startMs += frameInfo.Duration;
        }
        return frames;
    }

    private static byte[] DecodePng(string path)
    {
        using var decoded = SKBitmap.Decode(path);
        using var rgba = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        decoded.CopyTo(rgba, SKColorType.Rgba8888).ShouldBeTrue();
        return rgba.Bytes;
    }

    [Theory]
    [InlineData("--gif", "gif")]
    [InlineData("--webp", "webp")]
    public async Task Sequence_EachFrame_IsTheStillAtItsTime(string option, string extension)
    {
        var seqj = await WriteSequence();

        var r = await _w.RunAsync("render", seqj, "--sequence", "Run", option, "--scale", "1", "--background", "black", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        var file = _w.PathOf($"out/Run.{extension}");
        r.Out.Trim().ShouldBe(Path.GetFullPath(file));
        var frames = DecodeFrames(File.ReadAllBytes(file));
        frames.Count.ShouldBeGreaterThan(3, "the glide and the second track each add frames");
        var times = string.Join(",", frames.Select(f => f.Start.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var stills = await _w.RunAsync("render", seqj, "--sequence", "Run", "--at", times, "--scale", "1", "--background", "black", "--out", _w.PathOf("stills"), "--json");
        stills.Code.ShouldBe(0, stills.Err);
        var pngs = JsonDocument.Parse(stills.Out).RootElement.GetProperty("files").EnumerateArray().Select(f => f.GetString()!).ToList();
        for (int i = 0; i < frames.Count; i++)
            frames[i].Rgba.ShouldBe(DecodePng(pngs[i]), $"frame {i} at {frames[i].Start}s");
    }

    [Fact]
    public async Task Sequence_LastFrame_EndsAtTheSequenceLength()
    {
        var seqj = await WriteSequence();

        (await _w.RunAsync("render", seqj, "--webp", "--out", _w.PathOf("out"))).Code.ShouldBe(0);

        using var codec = SKCodec.Create(_w.PathOf("out/Run.webp"));
        codec.FrameInfo.Sum(f => f.Duration).ShouldBe(500);
    }

    [Fact]
    public async Task Gif_OfASequence_WithPass_IsAUsageError()
    {
        var r = await _w.RunAsync("render", await WriteSequence(), "--gif", "--pass", "1", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("--pass is for PNGs");
    }
}
