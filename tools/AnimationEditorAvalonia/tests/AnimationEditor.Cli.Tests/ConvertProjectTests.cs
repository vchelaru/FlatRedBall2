using System.Collections.Concurrent;
using System.Text.Json;
using AnimationEditor.Core.IO;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

// convert --project: the editor's Convert to .achj, with the project's sequences pointed at the new files.
public class ConvertProjectTests : IDisposable
{
    private readonly CliWorkspace _w = new("hero.achx", "sheet.png");

    public ConvertProjectTests() => Directory.CreateDirectory(_w.PathOf("levels"));

    public void Dispose() => _w.Dispose();

    private void WriteSeq(string name, string source)
    {
        var save = new SequenceListSave { Sources = { source } };
        var track = new SequenceTrackSave { Name = "Body", Chains = { new SequenceChainReferenceSave { Source = source, Chain = "Walk" } } };
        save.Sequences.Add(new SequenceSave { Name = "Run", Tracks = { track } });
        save.Save(_w.PathOf(name));
    }

    private string BlockSource(string name) => SequenceListSave.FromFile(_w.PathOf(name)).Sequences[0].Tracks[0].Chains[0].Source;

    private Dictionary<string, byte[]> Everything() =>
        Directory.GetFiles(_w.Dir, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.ReadAllBytes);

    private void ShouldBeUnchangedSince(Dictionary<string, byte[]> before)
    {
        var now = Everything();
        now.Keys.ShouldBe(before.Keys, ignoreOrder: true);
        foreach (var (path, bytes) in before) now[path].ShouldBe(bytes, path);
    }

    [Fact]
    public async Task File_UpdatesTheSequencesThatPlayItAndKeepsTheOriginal()
    {
        WriteSeq("levels/a.seqj", "../hero.achx");
        WriteSeq("other.seqj", "villain.achx");
        var original = _w.Bytes("hero.achx");
        var other = _w.Bytes("other.seqj");

        var r = await _w.RunAsync("convert", _w.PathOf("hero.achx"), "--to", "achj", "--project", _w.Dir, "--json");

        r.Code.ShouldBe(0, r.Out + r.Err);
        BlockSource("levels/a.seqj").ShouldBe("../hero.achj");
        _w.Bytes("hero.achx").ShouldBe(original);
        _w.Bytes("other.seqj").ShouldBe(other);
        using var doc = JsonDocument.Parse(r.Out);
        doc.RootElement.GetProperty("changed").EnumerateArray().Select(c => Path.GetFileName(c.GetString())).ShouldBe(["hero.achj", "a.seqj"]);
        doc.RootElement.GetProperty("notes").EnumerateArray().Select(n => n.GetString()).ShouldBe([
            $"Read 2 .seqj file(s) in {_w.Dir}.",
            "levels/a.seqj now plays hero.achj.",
            "The .achx files are kept. Code that loads one by name is not changed.",
        ]);
    }

    [Fact]
    public async Task Folder_WithRecycle_ConvertsEveryFileAndMovesTheOriginalsAway()
    {
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf("levels/boss.achx"));
        WriteSeq("levels/a.seqj", "boss.achx");

        var r = await _w.RunAsync("convert", _w.Dir, "--to", "achj", "--project", _w.Dir, "--recycle");

        r.Code.ShouldBe(0, r.Out + r.Err);
        Directory.GetFiles(_w.Dir, "*.ach?", SearchOption.AllDirectories).Select(Path.GetFileName).ShouldBe(["hero.achj", "boss.achj"], ignoreOrder: true);
        BlockSource("levels/a.seqj").ShouldBe("boss.achj");
        r.Out.ShouldContain("2 .achx file(s) moved to the Recycle Bin");
    }

    // art is another checkout in the project (a submodule), shared is beside the project; both hold sequences of their own.
    [Theory]
    [InlineData("game/art")]
    [InlineData("shared")]
    public async Task FileInAnotherCheckout_StillUpdatesTheSequencesOfThatCheckout(string folder)
    {
        Directory.CreateDirectory(_w.PathOf("game"));
        Directory.CreateDirectory(_w.PathOf(folder + "/sub"));
        _w.Write(folder + "/.git", "gitdir: elsewhere");
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf(folder + "/hero.achx"));
        WriteSeq(folder + "/a.seqj", "hero.achx");
        WriteSeq(folder + "/sub/b.seqj", "../hero.achx");
        WriteSeq("game/c.seqj", folder == "shared" ? "../shared/hero.achx" : "art/hero.achx");

        var r = await _w.RunAsync("convert", _w.PathOf(folder + "/hero.achx"), "--to", "achj", "--project", _w.PathOf("game"), "--recycle");

        r.Code.ShouldBe(0, r.Out + r.Err);
        BlockSource(folder + "/a.seqj").ShouldBe("hero.achj");
        BlockSource(folder + "/sub/b.seqj").ShouldBe("../hero.achj");
        BlockSource("game/c.seqj").ShouldEndWith("hero.achj");
        r.Out.ShouldContain($"Read 3 .seqj file(s) in {_w.PathOf("game")} and {Path.GetFullPath(_w.PathOf(folder))}.");
    }

    // Nothing bounds a folder that is in no checkout (it can be a drive's root), so its subfolders are not searched.
    [Fact]
    public async Task FileOutsideTheProjectInNoCheckout_UpdatesTheSequencesBesideItAndSaysSubfoldersWereNotSearched()
    {
        foreach (var folder in new[] { "game", "shared/sub" }) Directory.CreateDirectory(_w.PathOf(folder));
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf("shared/hero.achx"));
        WriteSeq("shared/a.seqj", "hero.achx");
        WriteSeq("shared/sub/b.seqj", "../hero.achx");
        var listed = new ConcurrentBag<string>();
        // Tests of other classes run at the same time; only this one's folders count.
        void List(string folder) { if (Path.GetFullPath(folder).StartsWith(Path.GetFullPath(_w.Dir), StringComparison.OrdinalIgnoreCase)) listed.Add(Path.GetFileName(folder)); }

        FolderWalk.FolderListed += List;
        CliOutput r;
        try { r = await _w.RunAsync("convert", _w.PathOf("shared/hero.achx"), "--to", "achj", "--project", _w.PathOf("game")); }
        finally { FolderWalk.FolderListed -= List; }

        r.Code.ShouldBe(0, r.Out + r.Err);
        BlockSource("shared/a.seqj").ShouldBe("hero.achj");
        BlockSource("shared/sub/b.seqj").ShouldBe("../hero.achx");
        listed.ShouldBe(["game", "shared"], ignoreOrder: true); // each once
        r.Out.ShouldContain($"Read 1 .seqj file(s) in {_w.PathOf("game")} and {Path.GetFullPath(_w.PathOf("shared"))} (not its subfolders).");
    }

    // A file deeper in a checkout is played from anywhere in that checkout.
    [Fact]
    public async Task FileInASubfolderOfACheckout_UpdatesTheWholeCheckout()
    {
        foreach (var folder in new[] { "game/lib/anim", "game/lib/seq" }) Directory.CreateDirectory(_w.PathOf(folder));
        _w.Write("game/lib/.git", "gitdir: elsewhere");
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf("game/lib/anim/hero.achx"));
        WriteSeq("game/lib/seq/a.seqj", "../anim/hero.achx");

        var r = await _w.RunAsync("convert", _w.PathOf("game/lib/anim"), "--to", "achj", "--project", _w.PathOf("game"), "--recycle");

        r.Code.ShouldBe(0, r.Out + r.Err);
        BlockSource("game/lib/seq/a.seqj").ShouldBe("../anim/hero.achj");
    }

    [Fact]
    public async Task Folder_FileWithAnAchjAlready_IsLeftAloneWithAWarning()
    {
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf("levels/boss.achx"));
        _w.Write("levels/boss.achj", "keep me");

        var r = await _w.RunAsync("convert", _w.Dir, "--to", "achj", "--project", _w.Dir);

        r.Code.ShouldBe(0, r.Out + r.Err);
        File.ReadAllText(_w.PathOf("levels/boss.achj")).ShouldBe("keep me");
        r.Out.ShouldContain("warning: levels/boss.achx is left as it is: boss.achj exists. Delete it to convert again");
    }

    // The second file sticks after the first one and the sequence are already gone.
    [Fact]
    public async Task RecycleFailsPartWay_PutsEveryFileBack()
    {
        File.Copy(_w.PathOf("hero.achx"), _w.PathOf("levels/boss.achx"));
        WriteSeq("levels/a.seqj", "boss.achx");
        var before = Everything();
        int animations = 0;
        _w.Recycle = path =>
        {
            if (path.EndsWith(".achx") && ++animations == 2) return "in use";
            File.Delete(path);
            return null;
        };

        var r = await _w.RunAsync("convert", _w.Dir, "--to", "achj", "--project", _w.Dir, "--recycle");

        r.Code.ShouldBe(1, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain("Every file was put back as it was.");
        animations.ShouldBe(2);
        ShouldBeUnchangedSince(before);
    }

    [Fact]
    public async Task SequenceThatCannotBeWritten_IsRefusedBeforeAnythingIsWritten()
    {
        WriteSeq("levels/a.seqj", "../hero.achx");
        var before = Everything();
        File.SetAttributes(_w.PathOf("levels/a.seqj"), FileAttributes.ReadOnly);

        var r = await _w.RunAsync("convert", _w.PathOf("hero.achx"), "--to", "achj", "--project", _w.Dir);

        File.SetAttributes(_w.PathOf("levels/a.seqj"), FileAttributes.Normal);
        r.Code.ShouldBe(1, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain("Make it writable and convert again. Nothing was written.");
        ShouldBeUnchangedSince(before);
    }

    [Theory]
    [InlineData("--recycle needs --project", "hero.achx", "--to", "achj", "--recycle")]
    [InlineData("converting a folder needs --project", "", "--to", "achj")]
    [InlineData("work with --to achj only", "hero.achx", "--to", "achx", "--recycle")]
    public async Task OptionsThatDoNotFit_AreAUsageErrorSayingWhatToType(string message, string file, params string[] options)
    {
        var r = await _w.RunAsync(["convert", _w.PathOf(file), .. options]);

        r.Code.ShouldBe(2);
        r.Err.ShouldContain(message);
    }

    [Fact]
    public async Task NoProject_SaysTheSequencesWereNotUpdated()
    {
        var r = await _w.RunAsync("convert", _w.PathOf("hero.achx"), "--to", "achj");

        r.Out.ShouldContain("note: A sequence that plays hero.achx still does.");
    }
}
