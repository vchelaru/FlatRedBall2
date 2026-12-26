using System.Buffers.Binary;
using System.Text.Json;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

public class RenderCommandTests : IDisposable
{
    private readonly CliWorkspace _w = new("hero.achj", "sheet.png");

    public void Dispose() => _w.Dispose();

    // A 48x32 frame of the same sheet, so a sequence that shows it is wider than one that shows a hero frame (16x32).
    private const string WideChain = """
        {"fileRelativeTextures":true,"timeMeasurementUnit":"Second","coordinateType":"Pixel","animationChains":[
          {"name":"Big","frames":[{"textureName":"sheet.png","frameLength":0.5,
            "leftCoordinate":0,"rightCoordinate":48,"topCoordinate":0,"bottomCoordinate":32}]}]}
        """;

    // Walk (16x32) plays 0 to 0.4 on one track and is hidden after; Big (48x32) shows from 1 on the other.
    private string WriteSequence()
    {
        _w.Write("wide.achj", WideChain);
        var save = new SequenceListSave();
        save.Sources.Add("hero.achj");
        save.Sources.Add("wide.achj");
        var seq = new SequenceSave { Name = "Run" };
        seq.Tracks.Add(new SequenceTrackSave { Name = "Body", Chains = { new SequenceChainReferenceSave { Source = "hero.achj", Chain = "Walk", Start = 0 } } });
        seq.Tracks.Add(new SequenceTrackSave { Name = "Wide", Chains = { new SequenceChainReferenceSave { Source = "wide.achj", Chain = "Big", Start = 1 } } });
        save.Sequences.Add(seq);
        var path = _w.PathOf("hero.seqj");
        save.Save(path);
        return path;
    }

    private (int Width, int Height) PngSize(string path)
    {
        var bytes = File.ReadAllBytes(path);
        bytes.AsSpan(0, 8).ToArray().ShouldBe(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        return (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }

    [Fact]
    public async Task Chain_Frame_WritesPngAtScale()
    {
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--frame", "0", "--scale", "3", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        var file = _w.PathOf("out/Walk_frame0.png");
        r.Out.Trim().ShouldBe(Path.GetFullPath(file));
        PngSize(file).ShouldBe((16 * 3, 32 * 3));
    }

    [Fact]
    public async Task Sequence_AutoBounds_AreIdenticalAcrossTimes_AndFilesAreNamedByTime()
    {
        var r = await _w.RunAsync("render", WriteSequence(), "--sequence", "Run", "--at", "0,1.2", "--out", _w.PathOf("out"), "--json");

        r.Code.ShouldBe(0, r.Err);
        using var doc = JsonDocument.Parse(r.Out);
        doc.RootElement.GetProperty("success").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("files").EnumerateArray().Select(f => Path.GetFileName(f.GetString())).ShouldBe(["Run_0.png", "Run_1.2.png"]);
        // Time 0 shows only the 16 px frame, but the canvas is fitted to the 48 px frame of the later time.
        PngSize(_w.PathOf("out/Run_0.png")).ShouldBe((48 * 4, 32 * 4));
        PngSize(_w.PathOf("out/Run_1.2.png")).ShouldBe((48 * 4, 32 * 4));
    }

    [Fact]
    public async Task Sequence_PassArgument_NamesFilesByPass_AndIsRejectedForChains()
    {
        var r = await _w.RunAsync("render", WriteSequence(), "--sequence", "Run", "--at", "0", "--pass", "2", "--out", _w.PathOf("out"), "--json");

        r.Code.ShouldBe(0, r.Err);
        File.Exists(_w.PathOf("out/Run_0_pass2.png")).ShouldBeTrue();
        (await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--pass", "1", "--out", _w.PathOf("out2"))).Code.ShouldNotBe(0);
    }

    [Fact]
    public async Task ExplicitBounds_SetTheCanvasSize()
    {
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--bounds", "-5,-10,10,20", "--scale", "2", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        PngSize(_w.PathOf("out/Walk_frame0.png")).ShouldBe((20, 40));
    }

    [Fact]
    public async Task SequenceInAnotherCase_IsUsedOnlyWhenOneSequenceMatches()
    {
        var file = WriteSequence();
        var single = await _w.RunAsync("render", file, "--sequence", "RUN", "--out", _w.PathOf("out"));
        var save = SequenceListSave.FromFile(file);
        save.Sequences.Add(new SequenceSave { Name = "run" });
        save.Save(file);
        var ambiguous = await _w.RunAsync("render", file, "--sequence", "RUN", "--out", _w.PathOf("out"));

        single.Code.ShouldBe(0, single.Err);
        ambiguous.Code.ShouldBe(1);
        ambiguous.Err.ShouldContain("No sequence named 'RUN'");
    }

    [Fact]
    public async Task UnknownSequence_FailsWithDidYouMean_InTextAndJson()
    {
        var file = WriteSequence();

        var text = await _w.RunAsync("render", file, "--sequence", "Rn", "--out", _w.PathOf("out"));
        var json = await _w.RunAsync("render", file, "--sequence", "Rn", "--out", _w.PathOf("out"), "--json");

        text.Code.ShouldBe(1);
        text.Err.ShouldContain("Did you mean 'Run'?");
        json.Code.ShouldBe(1);
        using var doc = JsonDocument.Parse(json.Out);
        doc.RootElement.GetProperty("success").GetBoolean().ShouldBeFalse();
        doc.RootElement.GetProperty("errors")[0].GetProperty("code").GetString().ShouldBe("NotFound");
        Directory.Exists(_w.PathOf("out")).ShouldBeFalse();
    }

    [Fact]
    public async Task MissingOut_IsAUsageError()
    {
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk");

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("--out");
    }

    [Fact]
    public async Task Shapes_AreDrawnOverTheFrame()
    {
        var plain = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--frame", "2", "--scale", "2", "--out", _w.PathOf("plain"));
        var shaped = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--frame", "2", "--scale", "2", "--shapes", "--out", _w.PathOf("shaped"));

        plain.Code.ShouldBe(0, plain.Err);
        shaped.Code.ShouldBe(0, shaped.Err);
        _w.Bytes("shaped/Walk_frame2.png").ShouldNotBe(_w.Bytes("plain/Walk_frame2.png"));
    }

    [Fact]
    public async Task Sheet_WritesOnePngWithATilePerTime()
    {
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--frame", "0,1", "--scale", "1", "--sheet", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        r.Out.Trim().ShouldBe(Path.GetFullPath(_w.PathOf("out/Walk_sheet.png")));
        Directory.GetFiles(_w.PathOf("out")).Length.ShouldBe(1);
        // Two tiles side by side, as wide as their labels: 8 px gaps, a 20 px caption strip under each 32 px image.
        var (width, height) = PngSize(_w.PathOf("out/Walk_sheet.png"));
        width.ShouldBeGreaterThan(8 + 2 * (16 + 8));
        height.ShouldBe(8 + 32 + 20 + 8);
    }

    [Fact]
    public async Task Sheet_TooLarge_FailsAndSuggestsLowerScale()
    {
        var frames = string.Join(",", Enumerable.Repeat("0", 16));
        var r = await _w.RunAsync("render", _w.PathOf("hero.achj"), "--chain", "Walk", "--frame", frames, "--bounds", "0,0,100,100", "--scale", "16", "--sheet", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(1);
        r.Err.ShouldContain("contact sheet");
        r.Err.ShouldContain("--scale");
        Directory.Exists(_w.PathOf("out")).ShouldBeFalse();
    }

    private async Task<string[]> Rendered(params string[] options)
    {
        var r = await _w.RunAsync(["render", _w.PathOf("hero.achj"), "--out", _w.PathOf("out"), .. options]);
        r.Code.ShouldBe(0, r.Err);
        return r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(f => Path.GetFileName(f)!).ToArray();
    }

    [Theory]
    [InlineData("*", "0 1 2")]
    [InlineData("1-2", "1 2")]
    [InlineData("2,0-1", "2 0 1")]
    public async Task Frame_TakesRangesAndAll(string frames, string expected) =>
        (await Rendered("--chain", "Walk", "--frame", frames)).ShouldBe(expected.Split(' ').Select(i => $"Walk_frame{i}.png"));

    [Fact]
    public async Task Sheet_OfAChainWithoutFrames_DrawsEveryFrame()
    {
        await Rendered("--chain", "Walk", "--sheet", "--scale", "1");
        var all = File.ReadAllBytes(_w.PathOf("out/Walk_sheet.png"));
        await Rendered("--chain", "Walk", "--sheet", "--scale", "1", "--frame", "0-2");

        File.ReadAllBytes(_w.PathOf("out/Walk_sheet.png")).ShouldBe(all);
        await Rendered("--chain", "Walk", "--sheet", "--scale", "1", "--frame", "0");
        File.ReadAllBytes(_w.PathOf("out/Walk_sheet.png")).ShouldNotBe(all);
    }

    [Fact]
    public async Task ChainGlob_DrawsEveryMatch_AndNamesTheSheetAfterTheFile()
    {
        (await Rendered("--chain", "*", "--frame", "0")).ShouldBe(["Walk_frame0.png", "Idle_frame0.png"]);
        (await Rendered("--chain", "*", "--sheet")).ShouldBe(["hero_sheet.png"]);
        (await Rendered("--chain", "W*", "--sheet")).ShouldBe(["Walk_sheet.png"]);
    }

    [Theory]
    [InlineData("render --chain * --gif --out out", "'Walk', 'Idle'")]
    [InlineData("at --chain * --time 0", "'Walk', 'Idle'")]
    [InlineData("render --chain Walk --frame 1- --out out", "1-")]
    public async Task SelectorThatCannotBeUsed_IsAUsageError(string line, string hint)
    {
        var args = line.Split(' ');
        var r = await _w.RunAsync([args[0], _w.PathOf("hero.achj"), .. args[1..].Select(a => a == "out" ? _w.PathOf("out") : a)]);

        r.Code.ShouldBe(2, r.Out);
        r.Err.ShouldContain(hint);
    }

    [Fact]
    public async Task Sheet_OfASequenceWithoutTimes_WarnsItShowsOnlyTheStart()
    {
        var r = await _w.RunAsync("render", WriteSequence(), "--sequence", "Run", "--sheet", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        r.Err.ShouldContain("--at");
    }

    [Fact]
    public async Task Shapes_InsideTheSprite_AddOnlyTheRoomTheirNamesNeed()
    {
        // Walk/2 is 16x32 with both shapes inside it; only the names are past the sprite, in a column whose width the scale does not change.
        await Rendered("--chain", "Walk", "--frame", "2", "--shapes", "--scale", "8");

        var (width, height) = PngSize(_w.PathOf("out/Walk_frame2.png"));
        width.ShouldBeInRange(16 * 8 + 20, 16 * 8 + 80);
        height.ShouldBe(32 * 8);
    }

    [Fact]
    public async Task ShapeNames_ThatNeedMoreRoomThanTheSprite_MakeThePictureTaller()
    {
        // Four names of 14 pixels each, beside a sprite that is 32 high at this scale.
        string[] add = [.. "ABCD".SelectMany(name => new[] { "--op", $"add-shape Walk/0 type=rect name={name}", "--op", $"set-rect Walk/0/rect/{name} scaleX=2 scaleY=2" })];
        (await _w.RunAsync(["edit", _w.PathOf("hero.achj"), .. add])).Code.ShouldBe(0);

        await Rendered("--chain", "Walk", "--frame", "0", "--shapes", "--scale", "1");

        PngSize(_w.PathOf("out/Walk_frame0.png")).Height.ShouldBe(4 * 14);
    }

    [Fact]
    public async Task ShapeNames_CoverNothingOfTheArt()
    {
        // The same boxes with other names: only what is past the 16 pixels of the sprite can differ.
        async Task<SkiaSharp.SKBitmap> Drawn()
        {
            await Rendered("--chain", "Walk", "--frame", "2", "--shapes", "--scale", "4");
            return SkiaSharp.SKBitmap.Decode(_w.PathOf("out/Walk_frame2.png"));
        }
        using var before = await Drawn();
        (await _w.RunAsync("edit", _w.PathOf("hero.achj"), "--op", "rename-shape Walk/2/rect/Hitbox to=Wwwwww")).Code.ShouldBe(0);
        using var after = await Drawn();

        before.Bytes.ShouldNotBe(after.Bytes);
        // The boxes reach to at most x 9 of the sprite's 8, and a line leads on from there.
        for (int y = 0; y < 32 * 4; y++)
            for (int x = 0; x < 16 * 4; x++)
                after.GetPixel(x, y).ShouldBe(before.GetPixel(x, y), $"{x},{y}");
    }

    [Fact]
    public async Task Background_OfAStill_IsOpaqueUnlessAsked()
    {
        await Rendered("--chain", "Walk", "--frame", "0", "--bounds", "-20,-20,40,40", "--scale", "1");
        using (var still = SkiaSharp.SKBitmap.Decode(_w.PathOf("out/Walk_frame0.png"))) still.GetPixel(0, 0).ShouldBe(new SkiaSharp.SKColor(0x80, 0x94, 0xC0));

        await Rendered("--chain", "Walk", "--frame", "0", "--bounds", "-20,-20,40,40", "--scale", "1", "--background", "transparent");
        using var clear = SkiaSharp.SKBitmap.Decode(_w.PathOf("out/Walk_frame0.png"));
        clear.GetPixel(0, 0).Alpha.ShouldBe((byte)0);
    }

    [Fact]
    public async Task ChainGlob_ChainsThatShareAFileName_AreRefusedUnlessOnASheet()
    {
        var file = _w.PathOf("hero.achj");
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"Idle\"", "\"walk\""));

        var r = await _w.RunAsync("render", file, "--chain", "*", "--frame", "0", "--out", _w.PathOf("out"));

        r.Code.ShouldBe(1, r.Out);
        r.Err.ShouldContain("Walk_frame0.png");
        r.Err.ShouldContain("--sheet");
        Directory.Exists(_w.PathOf("out")).ShouldBeFalse();
        (await Rendered("--chain", "*", "--sheet")).ShouldBe(["hero_sheet.png"]);
    }
}
