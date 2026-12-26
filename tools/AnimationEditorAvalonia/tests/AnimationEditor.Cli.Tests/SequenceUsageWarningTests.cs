using System.Text.Json;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

// Issue #1949: renaming or deleting a chain names the blocks of same-folder .seqj files it left without a chain.
public class SequenceUsageWarningTests : IDisposable
{
    private readonly CliWorkspace _w = new("hero.achx", "hero.achj", "sheet.png");

    public void Dispose() => _w.Dispose();

    private string WriteSeq(string name, params (string Source, string Chain)[] blocks)
    {
        var track = new SequenceTrackSave { Name = "Body" };
        foreach (var (source, chain) in blocks)
            track.Chains.Add(new SequenceChainReferenceSave { Source = source, Chain = chain });
        var save = new SequenceListSave();
        save.Sources.AddRange(blocks.Select(b => b.Source).Distinct());
        save.Sequences.Add(new SequenceSave { Name = "Run", Tracks = { track } });
        var path = _w.PathOf(name);
        save.Save(path);
        return path;
    }

    private async Task<string[]> WarningsOf(params string[] ops)
    {
        string[] inline = [.. ops.SelectMany(op => new[] { "--op", op })];
        var r = await _w.RunAsync(["edit", _w.PathOf("hero.achx"), .. inline, "--json"]);
        r.Code.ShouldBe(0, r.Out);
        using var doc = JsonDocument.Parse(r.Out);
        return doc.RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToArray();
    }

    [Fact]
    public async Task Edit_RenameAndDeleteChain_WarnsOncePerSequenceFileAndWritesNoneOfThem()
    {
        WriteSeq("b.seqj", ("hero.achx", "Idle"));
        WriteSeq("a.seqj", ("hero.achx", "Walk"), ("hero.achj", "Walk"), ("hero.achx", "Idle"));
        Directory.CreateDirectory(_w.PathOf("sub"));
        WriteSeq("sub/c.seqj", ("../hero.achx", "Walk"));
        _w.Write("bad.seqj", "{ not json");
        var before = _w.Bytes("a.seqj");

        var warnings = await WarningsOf("rename-chain Walk to=Stroll", "delete-chain Idle");

        warnings.ShouldBe([
            "a.seqj now has 2 block(s) playing a chain that hero.achx no longer has: Run/Body/0 'Walk', Run/Body/2 'Idle'.",
            "b.seqj now has 1 block(s) playing a chain that hero.achx no longer has: Run/Body/0 'Idle'.",
        ]);
        _w.Bytes("a.seqj").ShouldBe(before);
    }

    [Fact]
    public async Task Edit_Text_PrintsTheWarningAndSucceeds()
    {
        WriteSeq("a.seqj", ("hero.achx", "Walk"));

        var r = await _w.RunAsync("edit", _w.PathOf("hero.achx"), "--op", "rename-chain Walk to=Stroll");

        r.Code.ShouldBe(0);
        r.Out.ShouldContain("warning: a.seqj now has 1 block(s) playing a chain that hero.achx no longer has: Run/Body/0 'Walk'.");
    }

    [Fact]
    public async Task Edit_DeleteChainByGlob_WarnsAboutEveryDeletedName()
    {
        WriteSeq("a.seqj", ("hero.achx", "Walk"), ("hero.achx", "Idle"));

        var warning = (await WarningsOf("delete-chain *")).ShouldHaveSingleItem();

        warning.ShouldEndWith(": Run/Body/0 'Walk', Run/Body/1 'Idle'.");
    }

    [Fact]
    public async Task Edit_ManyBrokenBlocks_ListsTenAndCountsTheRest()
    {
        WriteSeq("a.seqj", [.. Enumerable.Repeat(("hero.achx", "Walk"), 12)]);

        var warning = (await WarningsOf("delete-chain Walk")).ShouldHaveSingleItem();

        warning.ShouldStartWith("a.seqj now has 12 block(s)");
        warning.ShouldEndWith("Run/Body/9 'Walk' and 2 more.");
    }

    [Theory]
    [InlineData("rename-chain Walk to=Stroll", "rename-chain Stroll to=Walk", "set-frame-offset Walk/0 x=5")]
    [InlineData("delete-chain Walk", "duplicate-chain Idle name=Walk")]
    [InlineData("add-chain Gone", "delete-chain Gone", "set-frame-offset Walk/0 x=5")]
    [InlineData("rename-chain Walk to=Temp", "rename-chain Idle to=Walk", "rename-chain Temp to=Idle")]
    public async Task Edit_NoNameTheFileHadIsMissingAfterwards_SaysNothing(params string[] ops)
    {
        WriteSeq("a.seqj", ("hero.achx", "Walk"), ("hero.achx", "Idle"), ("hero.achx", "Gone"));

        (await WarningsOf(ops)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Edit_BatchThatFails_DoesNotWarn()
    {
        WriteSeq("a.seqj", ("hero.achx", "Walk"));

        var r = await _w.RunAsync("edit", _w.PathOf("hero.achx"), "--op", "delete-chain Walk", "--op", "delete-chain Nope");

        r.Code.ShouldBe(1);
        r.Out.ShouldNotContain("a.seqj");
    }

    // The whole project is searched, except build output, .git and other checkouts.
    [Fact]
    public async Task Edit_Project_WarnsAboutEverySequenceOfTheProjectAndSaysHowManyWereRead()
    {
        foreach (var folder in new[] { "far/deep", "bin", "far/obj", ".git", "worktree", "clone/.git", "clone/in" }) Directory.CreateDirectory(_w.PathOf(folder));
        _w.Write("worktree/.git", "gitdir: elsewhere");
        foreach (var file in new[] { "bin/x.seqj", "far/obj/x.seqj", ".git/x.seqj", "worktree/x.seqj", "clone/in/x.seqj" })
            WriteSeq(file, (string.Concat(Enumerable.Repeat("../", file.Count(c => c == '/'))) + "hero.achx", "Walk"));
        WriteSeq("a.seqj", ("hero.achx", "Walk"));
        WriteSeq("far/deep/b.seqj", ("../../hero.achx", "Walk"));
        WriteSeq("far/other.seqj", ("../hero.achx", "Idle"));
        _w.Write("far/bad.seqj", "{ not json");

        var r = await _w.RunAsync("edit", _w.PathOf("hero.achx"), "--op", "rename-chain Walk to=Stroll", "--project", _w.Dir, "--json");

        r.Code.ShouldBe(0, r.Out + r.Err);
        using var doc = JsonDocument.Parse(r.Out);
        doc.RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()).ShouldBe([
            "a.seqj now has 1 block(s) playing a chain that hero.achx no longer has: Run/Body/0 'Walk'.",
            "far/deep/b.seqj now has 1 block(s) playing a chain that hero.achx no longer has: Run/Body/0 'Walk'.",
        ]);
        doc.RootElement.GetProperty("notes")[0].GetString().ShouldBe(
            $"Read 3 .seqj file(s) in {_w.Dir}; 1 more could not be read, run check on them; 2 other checkout(s) inside were left out.");
    }

    [Theory]
    [InlineData("game/art", true)]
    [InlineData("game/bin", false)]
    [InlineData("shared", false)]
    public async Task Edit_FileTheProjectSearchDoesNotReach_StillWarnsAboutTheSequencesAroundIt(string folder, bool isCheckout)
    {
        Directory.CreateDirectory(_w.PathOf("game"));
        Directory.CreateDirectory(_w.PathOf(folder));
        if (isCheckout) _w.Write(folder + "/.git", "gitdir: elsewhere");
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf(folder + "/hero.achx"));
        WriteSeq(folder + "/a.seqj", ("hero.achx", "Walk"));

        var r = await _w.RunAsync("edit", _w.PathOf(folder + "/hero.achx"), "--op", "rename-chain Walk to=Run", "--project", _w.PathOf("game"));

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain("a.seqj now has 1 block(s) playing a chain that hero.achx no longer has");
        r.Out.ShouldNotContain("left out");
    }

    [Fact]
    public async Task Edit_NoProject_SaysOnlyTheFilesFolderWasLookedIn()
    {
        var r = await _w.RunAsync("edit", _w.PathOf("hero.achx"), "--op", "delete-chain Walk");

        r.Out.ShouldContain("note: Looked for sequences playing hero.achx only in its own folder. Add --project <folder> to look in the whole project.");
    }

    [Fact]
    public async Task Edit_BadProject_IsAUsageErrorAndWritesNothing()
    {
        WriteSeq("a.seqj", ("hero.achx", "Walk"));
        var before = _w.Bytes("hero.achx");

        var missing = await _w.RunAsync("edit", _w.PathOf("hero.achx"), "--op", "delete-chain Walk", "--project", _w.PathOf("nope"));
        var sequence = await _w.RunAsync("edit", _w.PathOf("a.seqj"), "--op", "add-sequence", "--project", _w.Dir);

        (missing.Code, sequence.Code).ShouldBe((2, 2));
        missing.Err.ShouldContain("--project needs an existing folder");
        sequence.Err.ShouldContain("leave it out");
        _w.Bytes("hero.achx").ShouldBe(before);
    }
}
