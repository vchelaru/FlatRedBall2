using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>A file of a kind the command does not take is told the kinds that one takes, no more and no less.</summary>
public class UnsupportedFileTests : InlineBatchTests
{
    private const string All = ".achx, .achj, .tsx, .seqj and .tokens.json files ";

    public UnsupportedFileTests()
    {
        Write("notes.txt", "");
        Write("Boss.tokens.json", "{}");
        Write("run.seqj", """{ "version": 1, "sources": [], "sequences": [] }""");
    }

    [Theory]
    [InlineData("notes.txt", "Only " + All + "are supported: ", "describe", "notes.txt")]
    [InlineData("notes.txt", "Only " + All + "are supported: ", "check", "notes.txt")]
    [InlineData("notes.txt", "Only " + All + "can be edited: ", "edit", "notes.txt", "--op", "sort-chains")]
    [InlineData("notes.txt", "diff takes .achx, .achj, .seqj and .tokens.json files: ", "diff", "hero.achj", "notes.txt")]
    [InlineData("tiles.tsx", "diff takes .achx, .achj, .seqj and .tokens.json files: ", "diff", "tiles.tsx", "tiles.tsx")]
    [InlineData("Boss.tokens.json", "render takes .achx, .achj and .seqj files: ", "render", "Boss.tokens.json", "--out", "out")]
    [InlineData("tiles.tsx", "render takes .achx, .achj and .seqj files: ", "render", "tiles.tsx", "--out", "out")]
    [InlineData("tiles.tsx", "render takes .achx, .achj and .seqj files: ", "render", "tiles.tsx", "--gif", "--out", "out")]
    [InlineData("Boss.tokens.json", "render with columns takes .achx and .achj files: ", "render", "hero.achj", "Boss.tokens.json", "--out", "out")]
    [InlineData("run.seqj", "render --before takes .achx and .achj files: ", "render", "hero.achj", "--before", "run.seqj", "--out", "out")]
    public async Task IsToldTheKindsTheCommandTakes(string refused, string says, params string[] args)
    {
        var r = await Run([.. args.Select(a => a == "out" || a.Contains('.') ? PathOf(a) : a)]);

        r.Code.ShouldBe(1, r.Out + r.Err);
        (r.Out + r.Err).ShouldContain(says + PathOf(refused));
    }
}
