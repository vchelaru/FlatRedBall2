using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

public class CopySequenceFileTests : IDisposable
{
    private readonly CliWorkspace _w = new("hero.achj", "sheet.png");

    public CopySequenceFileTests()
    {
        var track = new SequenceTrackSave { Name = "Body", Chains = { new SequenceChainReferenceSave { Source = "hero.achj", Chain = "Walk" } } };
        new SequenceListSave { Sources = { "hero.achj" }, Sequences = { new SequenceSave { Name = "Run", Tracks = { track } } } }.Save(_w.PathOf("a.seqj"));
        Directory.CreateDirectory(_w.PathOf("levels"));
    }

    public void Dispose() => _w.Dispose();

    [Theory]
    [InlineData("copy", "levels", "levels/a.seqj", "\n")]
    [InlineData("move", "levels/deep/b.seqj", "levels/deep/b.seqj", "\r\n")]
    public async Task CopyOrMove_KeepsTheSourcesWorkingAndTheLineEndings(string command, string to, string expected, string lineEnding)
    {
        _w.Write("a.seqj", File.ReadAllText(_w.PathOf("a.seqj")).ReplaceLineEndings(lineEnding));
        var original = _w.Bytes("a.seqj");

        var r = await _w.RunAsync(command, _w.PathOf("a.seqj"), "--to", _w.PathOf(to));

        r.Code.ShouldBe(0, r.Out + r.Err);
        (await _w.RunAsync("check", _w.PathOf(expected))).Code.ShouldBe(0);
        var up = string.Concat(Enumerable.Repeat("../", expected.Count(c => c == '/')));
        File.ReadAllText(_w.PathOf(expected)).ShouldBe(System.Text.Encoding.UTF8.GetString(original).Replace("hero.achj", up + "hero.achj"));
        File.Exists(_w.PathOf("a.seqj")).ShouldBe(command == "copy");
        if (command == "copy") _w.Bytes("a.seqj").ShouldBe(original);
        r.Out.ShouldContain($"note: Source hero.achj is now {up}hero.achj.");
    }

    [Fact]
    public async Task Move_OriginalCannotBeDeleted_LeavesNoCopy()
    {
        var before = _w.Bytes("a.seqj");
        CliOutput r;
        using (File.Open(_w.PathOf("a.seqj"), FileMode.Open, FileAccess.Read, FileShare.Read))
            r = await _w.RunAsync("move", _w.PathOf("a.seqj"), "--to", _w.PathOf("levels"));

        // Only Windows keeps an open file from being deleted.
        if (!OperatingSystem.IsWindows()) return;
        r.Code.ShouldBe(1, r.Out + r.Err);
        File.Exists(_w.PathOf("levels/a.seqj")).ShouldBeFalse();
        _w.Bytes("a.seqj").ShouldBe(before);
    }

    // Two sequences of one name can only be written by hand. A copy is still the same file elsewhere.
    [Fact]
    public async Task Copy_SequencesWithTheSameName_KeepTheirNames()
    {
        new SequenceListSave { Sequences = { new SequenceSave { Name = "Run" }, new SequenceSave { Name = "Run" } } }.Save(_w.PathOf("a.seqj"));

        var r = await _w.RunAsync("copy", _w.PathOf("a.seqj"), "--to", _w.PathOf("levels"));

        r.Code.ShouldBe(0, r.Out + r.Err);
        _w.Bytes("levels/a.seqj").ShouldBe(_w.Bytes("a.seqj"));
    }

    [Fact]
    public async Task Copy_ToADriveTheSourcesAreNotOn_IsRefusedAndMakesNoFolder()
    {
        // Only Windows has drives; one that does not exist cannot be written to either way.
        if (!OperatingSystem.IsWindows()) return;
        var drive = Enumerable.Range('D', 23).Select(c => $"{(char)c}:\\").First(d => !Directory.Exists(d));

        var r = await _w.RunAsync("copy", _w.PathOf("a.seqj"), "--to", drive + "new\\b.seqj");

        r.Code.ShouldBe(1, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain("Pick a folder on the same drive");
    }

    [Theory]
    [InlineData("a.seqj", "levels/taken.seqj", "already exists")]
    [InlineData("a.seqj", "a.seqj", "is already there. Give --to another folder or name")]
    [InlineData("a.seqj", "nowhere", "must be an existing folder or a path ending in .seqj")]
    [InlineData("hero.achj", "levels", "import-chain")]
    public async Task Refused_SaysWhatToDoAndWritesNothing(string file, string to, string message)
    {
        _w.Write("levels/taken.seqj", "keep me");

        var r = await _w.RunAsync("copy", _w.PathOf(file), "--to", _w.PathOf(to));

        r.Code.ShouldBe(1, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain(message);
        Directory.GetFiles(_w.PathOf("levels")).Select(Path.GetFileName).ShouldBe(["taken.seqj"]);
        File.ReadAllText(_w.PathOf("levels/taken.seqj")).ShouldBe("keep me");
    }
}
