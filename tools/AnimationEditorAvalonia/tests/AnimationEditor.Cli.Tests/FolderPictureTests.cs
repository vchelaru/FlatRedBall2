using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>render of a folder against its old version. The first frame of Walk shows a red 4x4 block, the second a green one, the third nothing.</summary>
public class FolderPictureTests : InlineBatchTests
{
    public FolderPictureTests()
    {
        foreach (var folder in new[] { "was", "is" })
        {
            WriteArt(folder + "/sheet.png", (2, 4, SKColors.Red), (22, 20, SKColors.Green));
            foreach (var file in new[] { "hero.achj", "same.achj", "sub/mage.achj" })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathOf($"{folder}/{file}"))!);
                File.WriteAllText(PathOf($"{folder}/{file}"), Raw("hero.achj").Replace("sheet.png", file.StartsWith("sub/") ? "../sheet.png" : "sheet.png"));
            }
        }
    }

    private Task<CliOutput> Render(params string[] more) =>
        Run(["render", PathOf("is"), "--before", PathOf("was"), "--out", PathOf("out"), "--scale", "1", "--background", "black", .. more]);

    private static (int Red, int Green, int Width, int Height) Look(CliOutput r)
    {
        using var picture = SKBitmap.Decode(r.Out.Trim());
        return (picture.Pixels.Count(p => p == SKColors.Red), picture.Pixels.Count(p => p == SKColors.Green), picture.Width, picture.Height);
    }

    private void WriteSequence(string file, params (string Chain, float Start)[] blocks)
    {
        var track = new SequenceTrackSave { Name = "Body" };
        foreach (var (chain, start) in blocks) track.Chains.Add(new SequenceChainReferenceSave { Source = "hero.achj", Chain = chain, Start = start });
        new SequenceListSave { Sources = { "hero.achj" }, Sequences = { new SequenceSave { Name = "Run", Tracks = { track } } } }.Save(PathOf(file));
    }

    [Fact]
    public async Task EveryFileThatDiffers_IsInOnePicture_WithRenamedChainsBesideTheirOldSelves()
    {
        await Ok("is/hero.achj", "set-frame-offset Walk/0 x=2");
        var one = Look(await Render());
        await Ok("is/sub/mage.achj", "rename-chain Walk to=Run", "set-frame-length Run/1 length=0.5");

        var r = await Render();

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.Trim().ShouldEndWith("is_before_after.png");
        (one.Red, one.Green).ShouldBe((32, 0));
        var both = Look(r);
        (both.Red, both.Green).ShouldBe((32, 32)); // the frame of each file that differs, twice
        both.Height.ShouldBeGreaterThan(one.Height);
    }

    [Fact]
    public async Task ANewFile_ShowsEachFrameOnce()
    {
        File.Copy(PathOf("is/hero.achj"), PathOf("is/new.achj"));

        var look = Look(await Render());

        (look.Red, look.Green).ShouldBe((32, 16)); // Walk/0 and Idle/0, and Walk/1
    }

    [Fact]
    public async Task ASequenceThatChanged_IsShownWhereItLooksDifferent_AndANewOneAtEveryBlock()
    {
        foreach (var folder in new[] { "was", "is" }) await Ok(folder + "/hero.achj", "set-frame-region Idle/0 x=16");
        WriteSequence("was/s.seqj", ("Walk", 0), ("Walk", 1));
        WriteSequence("is/s.seqj", ("Walk", 0), ("Idle", 1));
        var changed = Look(await Render());
        WriteSequence("is/new.seqj", ("Walk", 0), ("Idle", 1));

        var added = Look(await Render());

        (changed.Red, changed.Green).ShouldBe((16, 16));
        (added.Red, added.Green).ShouldBe((32, 32));
    }

    [Fact]
    public async Task ABoxThatChanged_IsDrawn()
    {
        await Ok("is/hero.achj", "set-frame-length Walk/2 length=0.5");
        var without = Look(await Render());

        await Ok("is/hero.achj", "set-rect Walk/2/rect/Hitbox width=100");

        // The 48x48 or smaller tile grows to hold the box.
        using var picture = SKBitmap.Decode((await Render()).Out.Trim());
        picture.Height.ShouldBeGreaterThan(without.Height);
    }

    [Fact]
    public async Task AFileWhoseTextureIsMissing_IsAnError_AndTheOthersAreDrawn()
    {
        await Ok("is/hero.achj", "set-frame-offset Walk/0 x=2");
        Write("is/sub/mage.achj", Raw("is/sub/mage.achj").Replace("../sheet.png", "gone.png"));

        var r = await Render();

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("sub/mage.achj: Texture 'gone.png' not found");
        Look(r).Red.ShouldBe(32);
    }

    [Fact]
    public async Task WithNoDifference_NothingIsDrawn()
    {
        var r = await Render();

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Err.ShouldContain("no file differs, so nothing was drawn.");
        Directory.Exists(PathOf("out")).ShouldBeFalse();
    }

    [Fact]
    public async Task ARenameNoFileHas_IsAnError()
    {
        await Ok("is/hero.achj", "rename-chain Walk to=Run");

        (await Render("--renamed", "Walk=Run")).Code.ShouldBe(0);
        var r = await Render("--renamed", "Walk=Jog");
        var diff = await Run("diff", PathOf("was"), PathOf("is"), "--renamed", "Walk=Jog");

        foreach (var refused in new[] { r, diff })
        {
            refused.Code.ShouldBe(1);
            refused.Err.ShouldContain("No file has a chain 'Walk' only in ");
        }
    }

    [Fact]
    public async Task ASequenceFileThatIsItsOwnSource_DoesNotHang()
    {
        Write("is/loop.seqj", """{ "version": 1, "sources": ["loop.seqj"], "sequences": [] }""");
        await Render();

        // The second picture replaces the first, which looks through the art of every file.
        (await Render()).Err.ShouldContain("replaced is_before_after.png");
    }

    [Theory]
    [InlineData(2, "render <folder> --before <old folder>", "render", "is", "--out", "out")]
    [InlineData(2, "render <folder> --before <old folder>", "render", "was", "is", "--out", "out")]
    [InlineData(2, "--chain is for one file", "render", "is", "--before", "was", "--chain", "Walk", "--out", "out")]
    [InlineData(2, "give two files or two folders", "render", "is", "--before", "hero.achj", "--out", "out")]
    [InlineData(1, "Folder not found: ", "render", "is", "--before", "wsa", "--out", "out")]
    [InlineData(2, "Columns do not pair renamed chains", "render", "is/hero.achj", "is/same.achj", "--before", "was/hero.achj", "--out", "out")]
    public async Task Refusals_SayWhy(int code, string says, params string[] args)
    {
        var r = await Run([.. args.Select((a, i) => i == 0 || a.StartsWith("--") || a == "Walk" ? a : PathOf(a))]);

        r.Code.ShouldBe(code, r.Out + r.Err);
        r.Err.ShouldContain(says);
    }
}
