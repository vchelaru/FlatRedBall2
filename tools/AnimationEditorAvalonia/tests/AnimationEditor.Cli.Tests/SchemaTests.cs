using System.Text.Json;
using AnimationEditor.Editing;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

public class SchemaTests
{
    [Fact]
    public async Task Text_ListsEveryOpWithItsFields()
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("--schema");

        r.Code.ShouldBe(0);
        foreach (var token in new[] { "rename-chain", "rename-shape", "set-frame-texture", "chain", "shape", "frame", "texture", "copy", "to" })
            r.Out.ShouldContain(token);
    }

    [Fact]
    public async Task Text_StartsWithAValidOneLineOpsFileExample()
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("--schema");

        var first = r.Out.Split('\n')[0].TrimEnd('\r');
        first.ShouldStartWith("Example ops file: ");
        var example = first["Example ops file: ".Length..];
        EditOps.Parse(example).Error.ShouldBeNull();
    }

    [Fact]
    public void BareArray_ErrorShowsTheRequiredShape()
    {
        var error = EditOps.Parse("[{\"op\":\"rename-chain\"}]").Error;

        error.ShouldNotBeNull();
        error.ShouldContain(EditOps.ExampleFile);
    }

    [Fact]
    public async Task Json_DescribesFieldTypesAndRequiredness()
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("--schema", "--json");

        r.Code.ShouldBe(0);
        using var doc = JsonDocument.Parse(r.Out);
        var ops = doc.RootElement.GetProperty("ops").EnumerateArray().ToDictionary(o => o.GetProperty("op").GetString()!);
        ops.Keys.ShouldBe(["add-frames-grid", "set-chain-owner-tile", "add-frame-event", "duplicate-frame-event", "delete-frame-event", "set-frame-event", "set-frame-keyframe", "set-frame-keyframe-curve", "set-shape-keyframe", "set-shape-keyframe-curve", "reorder-shape", "clear-frame-color", "add-chain", "add-frame", "add-shape", "delete-chain", "delete-frame", "delete-shape", "duplicate-chain", "duplicate-frame", "duplicate-shape", "import-chain", "import-frames", "rename-chain", "rename-shape", "reorder-chain", "reorder-frame", "set-chain-length", "invert-frame-order", "justify-offsets-bottom", "match-frame-size", "fit-rect-to-pixels", "set-chain-locked", "set-chain-loop", "set-chain-pingpong", "set-chain-reverse", "set-circle", "set-frame-color", "set-frame-flip", "set-frame-length", "set-frame-offset", "set-frame-scale", "set-frame-region", "set-frame-texture", "set-polygon", "set-rect", "set-shape-common", "set-unit", "bind-token", "unbind-token", "remove-token-file", "convert-uv-to-pixels", "fit-region-to-pixels", "clear-frame-texture", "replace-region", "flip-chain", "flip-polygon", "sort-chains", "add-polygon-point", "set-polygon-point", "delete-polygon-point"], ignoreOrder: true);
        var rename = ops["rename-chain"].GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        rename["chain"].GetProperty("type").GetString().ShouldBe("string");
        rename["chain"].GetProperty("required").GetBoolean().ShouldBeTrue();
        rename["to"].GetProperty("required").GetBoolean().ShouldBeTrue();
        var tex = ops["set-frame-texture"].GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        tex["copy"].GetProperty("required").GetBoolean().ShouldBeFalse();
        tex["copy"].GetProperty("values").EnumerateArray().Select(v => v.GetString()).ShouldBe(["keep", "copy", "overwrite"]);
    }

    [Fact]
    public async Task UnknownCommand_IsUsageError()
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("frobnicate");

        r.Code.ShouldBe(2);
    }

    private static readonly string[] AllOps = [.. EditOps.Specs.Concat(SequenceOps.Specs).Select(s => s.Name).Distinct()];

    [Theory]
    [InlineData("set-rect", "set-rect")]
    [InlineData("set-frame-l*,add-block", "set-frame-length add-block")]
    public async Task OpTopic_ShowsOnlyThoseOps(string topic, string expected)
    {
        using var w = new CliWorkspace();

        var json = await w.RunAsync("schema", topic, "--json");
        var text = await w.RunAsync("--schema", topic);

        json.Code.ShouldBe(0, json.Err);
        using var doc = JsonDocument.Parse(json.Out);
        doc.RootElement.GetProperty("ops").EnumerateArray().Concat(doc.RootElement.GetProperty("sequenceOps").EnumerateArray())
            .Select(o => o.GetProperty("op").GetString()).ShouldBe(expected.Split(' '));
        foreach (var op in AllOps) text.Out.Contains($"\n{op}: ").ShouldBe(expected.Split(' ').Contains(op), op);
    }

    [Theory]
    [InlineData("seqj", "add-block", "set-rect")]
    [InlineData(".achj", "set-rect", "add-block")]
    [InlineData("hero.achx", "set-rect", "set-chain-owner-tile")]
    [InlineData("tsx", "set-chain-owner-tile", "import-frames")]
    public async Task FileTypeTopic_ShowsTheOpsOfThatFile(string topic, string shown, string hidden)
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("schema", topic);

        r.Code.ShouldBe(0, r.Err);
        r.Out.ShouldContain($"\n{shown}: ");
        r.Out.ShouldNotContain($"\n{hidden}: ");
    }

    [Theory]
    [InlineData("keyframes", "*keyframe*")]
    [InlineData("polygon,set-rect", "*polygon*,set-rect")]
    public async Task ASubject_FindsTheOpsWithItInTheirName(string topic, string glob)
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("schema", topic);

        r.Code.ShouldBe(0, r.Err);
        r.Out.ShouldStartWith($"No op is named '{topic.Split(',')[0]}', so these are the ones that match {glob.Split(',')[0]}.");
        r.Out[r.Out.IndexOf('\n')..].ShouldBe((await w.RunAsync("schema", glob)).Out.Insert(0, "\n"));
        (await w.RunAsync("schema", topic, "--json")).Out.ShouldContain("\"note\":");
    }

    [Theory]
    [InlineData]
    [InlineData("--json")]
    public async Task TheSyntax_IsATopicOfItsOwn_AndTheOthersPointToIt(params string[] json)
    {
        using var w = new CliWorkspace();

        var one = (await w.RunAsync(["schema", "set-frame-offset", .. json])).Out;
        var syntax = (await w.RunAsync(["schema", "syntax", .. json])).Out;

        one.ShouldContain("aecli schema syntax");
        one.ShouldNotContain("Bulk selectors");
        syntax.ShouldContain("Bulk selectors");
        syntax.ShouldContain("Relative values");
        syntax.ShouldContain("Token files (.tokens.json)");
        syntax.ShouldNotContain("set-frame-offset: ");
    }

    [Fact]
    public async Task TheOpsOfTokenFiles_AreFoundAndHintedToo()
    {
        using var w = new CliWorkspace();

        var found = (await w.RunAsync("schema", "add-tok")).Out;
        found.ShouldStartWith("No op is named 'add-tok'");
        found.ShouldContain("add-token: ");
        (await w.RunAsync("schema", "set-tokne")).Err.ShouldContain("set-token");
    }

    [Theory]
    [InlineData("at", "aecli at --help")]
    [InlineData("set-rct", "Did you mean 'set-rect'?")]
    [InlineData("render", "aecli render --help")]
    public async Task UnknownTopic_IsAUsageErrorSayingWhatToType(string topic, string hint)
    {
        using var w = new CliWorkspace();

        var r = await w.RunAsync("schema", topic);

        r.Code.ShouldBe(2);
        r.Err.ShouldContain(hint);
    }
}
