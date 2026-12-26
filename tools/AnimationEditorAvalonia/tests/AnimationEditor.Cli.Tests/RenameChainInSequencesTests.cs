using System.Text;
using System.Text.Json;
using AnimationEditor.Editing;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>rename-chain updateSequences=true, which also renames the chain in the .seqj files that play it.</summary>
public class RenameChainInSequencesTests : IDisposable
{
    private readonly CliWorkspace _w = new("hero.achx", "hero.achj", "sheet.png");

    public void Dispose() => _w.Dispose();

    private const string Rename = "rename-chain Walk to=Stroll updateSequences=true";

    // Laid out as no save would write it, with an older track offset and a legacy reference, which a save would drop or rewrite.
    private static string Sequence(string walk = "Walk", string idle = "Idle", string folder = "") => $$"""
        { "sources": ["{{folder}}hero.achx", "{{folder}}hero.achj"], "note": { "chain": "Walk", "chains": [{ "chain": "Walk" }] },
          "sequences": [
            { "name": "Walk", "tracks": [
              { "name": "Lead", "reference": { "sequence": "Run", "chain": "Walk" } },
              { "name": "Body", "x": 4.50, "chains": [
                { "start": 0.0, "chain" : "{{walk}}", "source": "{{folder}}hero.achx" },
                { "chain": "Walk", "source": "{{folder}}hero.achj", "extra": { "chain": "Walk" } },
                { "chain": "{{idle}}", "source": "{{folder}}hero.achx", "start": 1.0000001 } ] } ] },
            { "name": "Run", "tracks": [ { "name": "Body", "chains": [ {"source":"{{folder}}hero.achx","chain":"{{walk}}"} ] } ] } ] }

        """;

    private string Text(string name) => File.ReadAllText(_w.PathOf(name));

    private Task<CliOutput> Edit(string? project, params string[] ops) => _w.RunAsync(
        ["edit", _w.PathOf("hero.achx"), "--json", .. ops.SelectMany(op => new[] { "--op", op }), .. project is null ? Array.Empty<string>() : ["--project", project]]);

    private static string[] Items(CliOutput r, string property)
    {
        using var doc = JsonDocument.Parse(r.Out);
        return doc.RootElement.TryGetProperty(property, out var items) ? items.EnumerateArray().Select(i => i.GetString()!).ToArray() : [];
    }

    private async Task<string[]> Errors(CliOutput r, byte[] animation, params (string Name, string Content)[] sequences)
    {
        r.Code.ShouldBe(1, r.Out);
        _w.Bytes("hero.achx").ShouldBe(animation);
        foreach (var (name, content) in sequences) (await File.ReadAllTextAsync(_w.PathOf(name))).ShouldBe(content);
        Directory.GetFiles(_w.Dir, "*.tmp", SearchOption.AllDirectories).ShouldBeEmpty();
        using var doc = JsonDocument.Parse(r.Out);
        return doc.RootElement.GetProperty("errors").EnumerateArray().Select(e =>
        {
            e.GetProperty("code").GetString().ShouldBe("IoFailed");
            return e.GetProperty("message").GetString()!;
        }).ToArray();
    }

    [Fact]
    public async Task OnlyTheNamesOfTheRenamedChainChange_AndEachBlockIsListed()
    {
        _w.Write("a.seqj", Sequence());
        _w.Write("other.seqj", Sequence("Idle"));
        Directory.CreateDirectory(_w.PathOf("sub"));
        _w.Write("sub/far.seqj", Sequence(folder: "../"));

        var r = await Edit(null, Rename);

        r.Code.ShouldBe(0, r.Out + r.Err);
        Text("a.seqj").ShouldBe(Sequence("Stroll"));
        Text("other.seqj").ShouldBe(Sequence("Idle"));
        Text("sub/far.seqj").ShouldBe(Sequence(folder: "../"));
        Items(r, "changed").ShouldBe(["Stroll", "a.seqj"]);
        Items(r, "warnings").ShouldBeEmpty();
        Items(r, "notes").ShouldBe([
            "Updated a.seqj: Walk/Body/0 'Walk' to 'Stroll', Run/Body/0 'Walk' to 'Stroll'.",
            "Looked for sequences playing hero.achx only in its own folder. Add --project <folder> to look in the whole project."]);
    }

    [Fact]
    public async Task Project_UpdatesTheWholeProject()
    {
        Directory.CreateDirectory(_w.PathOf("far/deep"));
        _w.Write("a.seqj", Sequence());
        _w.Write("far/deep/b.seqj", Sequence(folder: "../../"));

        var r = await Edit(_w.Dir, Rename);

        r.Code.ShouldBe(0, r.Out + r.Err);
        Text("a.seqj").ShouldBe(Sequence("Stroll"));
        Text("far/deep/b.seqj").ShouldBe(Sequence("Stroll", folder: "../../"));
        Items(r, "changed").ShouldBe(["Stroll", "a.seqj", "far/deep/b.seqj"]);
        Items(r, "notes").ShouldContain($"Read 2 .seqj file(s) in {_w.Dir}.");
    }

    [Theory]
    [InlineData("Stroll", "Rest", Rename, "rename-chain Idle to=Rest updateSequences=true")]
    [InlineData("Idle", "Walk", "rename-chain Walk to=T updateSequences=true", "rename-chain Idle to=Walk updateSequences=true", "rename-chain T to=Idle updateSequences=true")]
    [InlineData("Run", "Idle", Rename, "rename-chain Stroll to=Run updateSequences=true")]
    [InlineData("Stroll", "Walk", Rename, "rename-chain Idle to=Walk updateSequences=true")]
    [InlineData("Walk", "Idle", Rename, "rename-chain Stroll to=Walk updateSequences=true", "set-frame-offset Walk/0 x=5")]
    public async Task SeveralRenames_EachBlockFollowsItsOwnChain(string walk, string idle, params string[] ops)
    {
        _w.Write("a.seqj", Sequence());

        var r = await Edit(null, ops);

        r.Code.ShouldBe(0, r.Out + r.Err);
        Text("a.seqj").ShouldBe(Sequence(walk, idle));
        Items(r, "warnings").ShouldBeEmpty();
    }

    [Fact]
    public async Task ABlockThatWasBrokenBefore_IsNotPointedAtARenamedChain()
    {
        _w.Write("a.seqj", Sequence("T", "T"));
        await Edit(null, "rename-chain Walk to=T updateSequences=true", "rename-chain T to=Run updateSequences=true");
        Text("a.seqj").ShouldBe(Sequence("T", "T"));
    }

    /// <summary>Walk's name is freed and another chain takes it: a rename of that one leaves the blocks that played Walk alone.</summary>
    [Theory]
    [InlineData("Run", "delete-chain Walk", "rename-chain Idle to=Walk updateSequences=true")]
    [InlineData("Run", "rename-chain Walk to=Old", "rename-chain Idle to=Walk updateSequences=true")]
    [InlineData("Run", "delete-chain Walk", "rename-chain Idle to=Walk")]
    [InlineData("Idle", "delete-chain Walk", "duplicate-chain Idle name=Walk")]
    [InlineData("Idle", "delete-chain Walk", "add-chain Walk")]
    [InlineData("Idle", "delete-chain Walk", "import-chain Walk from=hero.achj")]
    public async Task AFreedNameTakenByAnotherChain_IsNotFollowed(string idle, params string[] ops)
    {
        _w.Write("a.seqj", Sequence());

        var r = await Edit(null, [.. ops, "rename-chain Walk to=Run updateSequences=true"]);

        r.Code.ShouldBe(0, r.Out + r.Err);
        Text("a.seqj").ShouldBe(Sequence("Walk", idle));
        Items(r, "warnings").ShouldContain("a.seqj now has 2 block(s) playing a chain that hero.achx no longer has: Walk/Body/0 'Walk', Run/Body/0 'Walk'.");
    }

    [Fact]
    public async Task ARenameWithoutTheOptionThenOneWithIt_UpdatesFromTheNameOnDisk()
    {
        _w.Write("a.seqj", Sequence());
        await Edit(null, "rename-chain Walk to=T", "rename-chain T to=Run updateSequences=true");
        Text("a.seqj").ShouldBe(Sequence("Run"));
    }

    [Fact]
    public async Task AMinifiedFile_StaysMinified()
    {
        static string Minified(string walk) => JsonSerializer.Serialize(JsonDocument.Parse(Sequence(walk)));
        _w.Write("a.seqj", Minified("Walk"));
        await Edit(null, Rename);
        Text("a.seqj").ShouldBe(Minified("Stroll"));
    }

    [Fact]
    public async Task AnEscapedName_IsFound()
    {
        _w.Write("a.seqj", Sequence("W\\u0061lk"));
        await Edit(null, Rename);
        Text("a.seqj").ShouldBe(Sequence("Stroll"));
    }

    [Fact]
    public async Task ARenameWithoutTheOption_OnlyWarns()
    {
        _w.Write("a.seqj", Sequence());

        var r = await Edit(null, Rename, "rename-chain Idle to=Rest");

        Text("a.seqj").ShouldBe(Sequence("Stroll"));
        Items(r, "warnings").ShouldHaveSingleItem().ShouldEndWith(": Walk/Body/2 'Idle'.");
    }

    [Fact]
    public async Task AChainRenamedAndThenDeleted_WarnsAboutItsNewName()
    {
        _w.Write("a.seqj", Sequence());
        Items(await Edit(null, Rename, "delete-chain Stroll"), "warnings").ShouldHaveSingleItem().ShouldContain("Walk/Body/0 'Stroll'");
    }

    [Fact]
    public async Task ByteOrderMarkLineEndingsAndSpecialCharacters_AreKept()
    {
        var before = Sequence().ReplaceLineEndings("\r\n").Replace("\"Lead\"", "\"Lé\"");
        File.WriteAllText(_w.PathOf("a.seqj"), before, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var r = await Edit(null, "rename-chain Walk to=\"Go 'é\" updateSequences=true");

        r.Code.ShouldBe(0, r.Out + r.Err);
        var name = JsonEncodedText.Encode("Go 'é").ToString();
        _w.Bytes("a.seqj").ShouldBe([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(Sequence(name).ReplaceLineEndings("\r\n").Replace("\"Lead\"", "\"Lé\""))]);
        (await _w.RunAsync("check", _w.PathOf("a.seqj"))).Out.ShouldNotContain("Go");
    }

    [Fact]
    public async Task AFileThatCannotBeRead_StopsTheRenameAndIsNamed()
    {
        var animation = _w.Bytes("hero.achx");
        _w.Write("a.seqj", Sequence());
        _w.Write("bad.seqj", "{ not json");

        var errors = await Errors(await Edit(_w.Dir, Rename), animation, ("a.seqj", Sequence()), ("bad.seqj", "{ not json"));

        errors.ShouldHaveSingleItem().ShouldStartWith("bad.seqj cannot be read");
    }

    [Fact]
    public async Task AReadOnlyFile_StopsTheRenameOnlyWhenItPlaysTheChain()
    {
        var animation = _w.Bytes("hero.achx");
        _w.Write("a.seqj", Sequence());
        _w.Write("b.seqj", Sequence());
        _w.Write("c.seqj", Sequence("Idle"));
        foreach (var file in new[] { "b.seqj", "c.seqj" }) File.SetAttributes(_w.PathOf(file), FileAttributes.ReadOnly);
        try
        {
            var errors = await Errors(await Edit(null, Rename), animation, ("a.seqj", Sequence()), ("b.seqj", Sequence()));

            errors.ShouldHaveSingleItem().ShouldStartWith("b.seqj plays a renamed chain and cannot be updated: The file is read-only.");
        }
        finally
        {
            foreach (var file in new[] { "b.seqj", "c.seqj" }) File.SetAttributes(_w.PathOf(file), FileAttributes.Normal);
        }
    }

    [Theory]
    [InlineData("b.seqj", "Could not update b.seqj")]
    [InlineData("hero.achx", "Could not save hero.achx")]
    public async Task AWriteThatFailsPartWay_PutsEveryFileBack(string locked, string error)
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere an open file can be replaced
        var animation = _w.Bytes("hero.achx");
        _w.Write("a.seqj", Sequence());
        _w.Write("b.seqj", Sequence());
        CliOutput r;
        using (File.Open(_w.PathOf(locked), FileMode.Open, FileAccess.Read, FileShare.Read)) r = await Edit(null, Rename);

        (await Errors(r, animation, ("a.seqj", Sequence()), ("b.seqj", Sequence()))).ShouldHaveSingleItem().ShouldStartWith(error);
    }

    [Fact]
    public async Task ABatchThatFails_ChangesNoSequence()
    {
        _w.Write("a.seqj", Sequence());
        (await Edit(null, Rename, "delete-chain Nope")).Code.ShouldBe(1);
        Text("a.seqj").ShouldBe(Sequence());
    }

    [Fact]
    public async Task ATsx_IsRefused()
    {
        _w.Copy("tiles.tsx");
        var chain = AnimationFileReader.Read(_w.PathOf("tiles.tsx")).Document!.AnimationChains[0].Name;
        var r = await _w.RunAsync("edit", _w.PathOf("tiles.tsx"), "--op", $"rename-chain \"{chain}\" to=Stroll updateSequences=true");
        r.Code.ShouldBe(1);
        r.Out.ShouldContain("leave out updateSequences");
    }
}
