using System.Text.Json;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>edit --out: the result goes to a new file and the original stays as it was.</summary>
public class EditOutTests : InlineBatchTests
{
    private const string Move = "set-frame-offset Walk/0 x=3";

    private Task<CliOutput> EditOut(string file, string to, params string[] more) => Run(["edit", PathOf(file), "--out", PathOf(to), .. more]);

    private void WriteSequence()
    {
        var track = new SequenceTrackSave { Name = "Body", Chains = { new SequenceChainReferenceSave { Source = "hero.achj", Chain = "Walk" } } };
        new SequenceListSave { Sources = { "hero.achj" }, Sequences = { new SequenceSave { Name = "Run", Tracks = { track } } } }.Save(PathOf("a.seqj"));
    }

    [Theory]
    [InlineData("hero.achj")]
    [InlineData("hero.achx")]
    public async Task InTheSameFolder_TheNewFileIsWhatEditingInPlaceGives(string file)
    {
        var before = Raw(file);
        var to = "new" + Path.GetExtension(file);

        var r = await EditOut(file, to, "--op", Move);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain($"saved to {PathOf(to)}. {file} left as it was.");
        r.Out.ShouldNotContain("is now");
        Raw(file).ShouldBe(before);
        await Ok(file, Move);
        Raw(to).ShouldBe(Raw(file));
    }

    [Theory]
    [InlineData("hero.achj", "deep/er/new.achj", "deep/er/new.achj", "../../")]
    [InlineData("hero.achx", "deep", "deep/hero.achx", "../")]
    public async Task InAnotherFolder_TheTexturesAreStillFound(string file, string to, string written, string up)
    {
        Directory.CreateDirectory(PathOf("deep"));
        var before = Raw(file);

        var r = await EditOut(file, to, "--op", Move);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain($"note: Texture sheet.png is now {up}sheet.png.");
        (await Run("check", PathOf(written))).Code.ShouldBe(0);
        Raw(written).ShouldContain(up + "sheet.png");
        Raw(file).ShouldBe(before);
    }

    [Fact]
    public async Task ATileset_StillFindsItsImage()
    {
        var before = Raw("tiles.tsx");
        using var doc = JsonDocument.Parse((await Run("describe", PathOf("tiles.tsx"), "--json")).Out);
        var chain = doc.RootElement.GetProperty("chains")[0].GetProperty("name").GetString();

        var r = await EditOut("tiles.tsx", "deep/new.tsx", "--op", $"set-frame-length \"{chain}/0\" length=0.25");

        r.Code.ShouldBe(0, r.Out + r.Err);
        (await Run("check", PathOf("deep/new.tsx"))).Code.ShouldBe(0);
        Raw("deep/new.tsx").ShouldContain("../sheet.png");
        r.Out.ShouldContain("note: Image sheet.png is now ../sheet.png.");
        Raw("tiles.tsx").ShouldBe(before);
    }

    [Fact]
    public async Task ATokenFile_IsStillFound()
    {
        Write("Boss.tokens.json", """{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }""");

        var r = await EditOut("hero.achj", "deep/new.achj", "--op", "bind-token Walk/0 property=RelativeX token=Eye.Spread file=Boss.tokens.json");

        r.Out.ShouldContain("note: Token file Boss.tokens.json is now ../Boss.tokens.json.");
        (await Run("describe", PathOf("deep/new.achj"))).Out.ShouldContain("24");
    }

    [Fact]
    public async Task ASequenceFile_StillFindsItsSources()
    {
        WriteSequence();
        var before = Raw("a.seqj");

        var r = await EditOut("a.seqj", "deep/b.seqj", "--op", "set-sequence-loop Run value=false");

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain("note: Source hero.achj is now ../hero.achj.");
        (await Run("check", PathOf("deep/b.seqj"))).Code.ShouldBe(0);
        Raw("a.seqj").ShouldBe(before);
    }

    [Theory]
    [InlineData("hero.achj", "set-frame-flip Walk/0 flipH=false")]
    [InlineData("a.seqj", "rename-sequence Run to=Run")]
    public async Task AnEditThatChangesNothing_StillWritesTheNewFile(string file, string op)
    {
        WriteSequence();
        var to = "new" + Path.GetExtension(file);

        var r = await EditOut(file, to, "--op", op);

        r.Code.ShouldBe(0, r.Out + r.Err);
        Raw(to).ShouldBe(Raw(file));
    }

    [Fact]
    public async Task RenamingAChain_BreaksNoSequence_SinceTheOriginalKeepsIt()
    {
        WriteSequence();

        var r = await EditOut("hero.achj", "new.achj", "--op", "rename-chain Walk to=Run");

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldNotContain("warning:");
        r.Out.ShouldNotContain("seqj");
    }

    [Theory]
    [InlineData]
    [InlineData("--project", ".")]
    public async Task RenamingInTheSequencesToo_IsRefused_SinceTheyPlayTheOriginal(params string[] project)
    {
        WriteSequence();
        var files = Directory.GetFiles(PathOf(".")).Order().ToArray();
        var (animation, sequence) = (Raw("hero.achj"), Raw("a.seqj"));

        var r = await EditOut("hero.achj", "new.achj", ["--op", "rename-chain Walk to=Run updateSequences=true", .. project]);

        r.Code.ShouldNotBe(0);
        (r.Out + r.Err).ShouldContain(project.Length == 0 ? "Leave out updateSequences to rename only in the new file, or leave out --out" : "leave out --project");
        (Raw("hero.achj"), Raw("a.seqj")).ShouldBe((animation, sequence));
        Directory.GetFiles(PathOf(".")).Order().ToArray().ShouldBe(files);
    }

    [Theory]
    [InlineData(1, "already exists. Delete it or give --out another name", "taken.achj", Move)]
    [InlineData(1, "is already there. Give --out another folder or name", "hero.achj", Move)]
    [InlineData(1, "--out must be an existing folder or a path ending in .achj", "new.achx", Move)]
    [InlineData(1, "No chain", "new.achj", "delete-chain Wlk")]
    [InlineData(2, "leave out --project", "new.achj", Move, "--project", ".")]
    public async Task Refused_SaysWhatToDo_AndWritesNothing(int code, string says, string to, string op, params string[] more)
    {
        Write("taken.achj", "keep me");
        var files = Directory.GetFiles(PathOf(".")).Order().ToArray();
        var before = Raw("hero.achj");

        var r = await EditOut("hero.achj", to, ["--op", op, .. more]);

        r.Code.ShouldBe(code, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain(says);
        Raw("hero.achj").ShouldBe(before);
        Raw("taken.achj").ShouldBe("keep me");
        Directory.GetFiles(PathOf(".")).Order().ToArray().ShouldBe(files);
    }

    // ---- --option=value ----

    [Fact]
    public async Task AValueAfterAnEqualsSign_IsReadLikeOneAfterASpace()
    {
        // --op has a second equals sign in it, and --bounds a value that starts with a minus sign.
        (await Run("edit", PathOf("hero.achj"), $"--op={Move}", $"--out={PathOf("new.achj")}")).Code.ShouldBe(0);
        (await Run("diff", PathOf("hero.achj"), PathOf("new.achj"), "--chain=Walk")).Out.ShouldContain("offset.x 0 -> 3");

        async Task<byte[]> Rendered(params string[] args)
        {
            var r = await Run(["render", PathOf("hero.achj"), .. args]);
            r.Code.ShouldBe(0, r.Out + r.Err);
            return File.ReadAllBytes(r.Out.Trim());
        }
        (await Rendered("--chain=Walk", "--frame=1", "--bounds=-11,-8,20,20", "--scale=2", $"--out={PathOf("a")}"))
            .ShouldBe(await Rendered("--chain", "Walk", "--frame", "1", "--bounds", "-11,-8,20,20", "--scale", "2", "--out", PathOf("b")));
    }

    [Fact]
    public async Task SchemaWithAnEqualsSign_SaysHowToWriteIt()
    {
        var r = await Run("--schema=render");

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("write --schema render.");
    }

    [Theory]
    [InlineData("--sheet takes no value; write --sheet on its own", "--sheet=true")]
    [InlineData("--bounds needs a value", "--bounds=")]
    [InlineData("render does not take --bogus", "--bogus=1")]
    [InlineData("--scale is given twice", "--scale=2", "--scale", "3")]
    public async Task AWrongEqualsSign_SaysWhatToDo(string says, params string[] args)
    {
        var r = await Run(["render", PathOf("hero.achj"), "--chain", "Walk", "--out", PathOf("out"), .. args]);

        r.Code.ShouldBe(2, r.Out + r.Err);
        r.Err.ShouldContain(says);
    }
}
