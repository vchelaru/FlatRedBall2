using System.Text.Json;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>describe and check of a token file, and relative values in set-token.</summary>
public class TokenFileReportTests : InlineBatchTests
{
    private const string Tokens = "Boss.tokens.json";

    public TokenFileReportTests() => Write(Tokens, """
        { "Eye": { "$type": "number", "Spread": { "$value": 24, "$description": "Between the eyes" }, "Same": { "$value": "{Eye.Spread}" } },
          "Tint": { "$type": "color", "$value": "#ff0000" } }
        """);

    private Task Bind() => Ok("hero.achj", $"bind-token Walk/* property=RelativeX token=Eye.Spread file={Tokens}");

    [Fact]
    public async Task Describe_ListsTheTokens_AndTheFilesBoundToThem()
    {
        (await Run("describe", PathOf(Tokens))).Out.ShouldContain("bound: none");
        await Bind();

        var lines = (await Run("describe", PathOf(Tokens))).Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        lines[0].ShouldBe("Boss.tokens.json  tokens=3");
        lines[1].ShouldBe("Eye.Spread  24  Between the eyes");
        lines[2].ShouldBe("Eye.Same  {Eye.Spread} = 24");
        lines[3].ShouldBe("Tint  color \"#ff0000\"");
        lines[4].ShouldBe("bound: hero.achj  3 field(s)");

        using var json = JsonDocument.Parse((await Run("describe", PathOf(Tokens), "--json")).Out);
        var token = json.RootElement.GetProperty("tokens")[0];
        (token.GetProperty("path").GetString(), token.GetProperty("value").GetDouble(), token.GetProperty("description").GetString()).ShouldBe(("Eye.Spread", 24, "Between the eyes"));
        json.RootElement.GetProperty("boundFiles")[0].GetProperty("file").GetString().ShouldBe("hero.achj");
    }

    [Fact]
    public async Task Check_FindsABrokenToken_AndFilesThatAreOutOfDate()
    {
        await Bind();
        var ok = await Run("check", PathOf(Tokens));
        (ok.Code, ok.Out.Trim()).ShouldBe((0, "ok: Boss.tokens.json has no errors (0 warning(s))."));

        Write(Tokens, Raw(Tokens).Replace("24", "30"));
        var stale = await Run("check", PathOf(Tokens));
        stale.Code.ShouldBe(0);
        stale.Out.ShouldContain("warning[stale-token]: hero.achj: 3 field(s) differ");
        (await Run("describe", PathOf(Tokens))).Out.ShouldContain("warning: hero.achj: 3 field(s) differ");

        Write(Tokens, Raw(Tokens).Replace("{Eye.Spread}", "{Eye.Gone}"));
        var broken = await Run("check", PathOf(Tokens));
        broken.Code.ShouldBe(1);
        broken.Out.ShouldContain("error[invalid-token]: Eye.Same: ");
    }

    [Theory]
    [InlineData("describe")]
    [InlineData("check")]
    public async Task AFileThatIsNotJson_OrNotThere_Fails(string command)
    {
        Write("bad.tokens.json", "{ nope");

        var bad = await Run(command, PathOf("bad.tokens.json"));
        var gone = await Run(command, PathOf("gone.tokens.json"), "--json");

        (bad.Code, gone.Code).ShouldBe((1, 1));
        bad.Err.ShouldContain("Could not read bad.tokens.json: ");
        gone.Out.ShouldContain("\"code\":\"NotFound\"");
    }

    [Theory]
    [InlineData("--chain", "Walk")]
    [InlineData("--summary")]
    [InlineData("--pixels")]
    public async Task Describe_AnOptionForAnimations_IsAUsageError(params string[] option)
    {
        var r = await Run(["describe", PathOf(Tokens), .. option]);

        r.Code.ShouldBe(2);
        r.Err.ShouldContain($"{option[0]} is not for a .tokens.json");
    }

    [Fact]
    public async Task SetToken_TakesRelativeValues()
    {
        await Bind();

        await Ok(Tokens, "set-token Eye.Spread value='- 1'", "set-token Eye.Spread value=*2");
        Frames("hero.achj", "Walk")[0].RelativeX.ShouldBe(46);
        // An alias changes from the number of its target.
        await Ok(Tokens, "set-token Eye.Same value=+0.5");
        Raw(Tokens).ShouldContain("46.5");

        (await Fails(Tokens, "NotFound", "set-token Eye.Spred value=+1")).ShouldContain("Eye.Spread");
        (await Fails(Tokens, "InvalidValue", "set-token Tint value=+1")).ShouldContain("'Tint' has no number");
        (await Fails(Tokens, "InvalidValue", "set-token Eye.Spread value=*1000000")).ShouldContain("out of range");
    }

    [Fact]
    public async Task ARelativeValueWithoutItsQuotes_IsShownWithThem()
    {
        (await UsageError(Tokens, "set-token Eye.Spread value=- 1")).ShouldContain("needs quotes: value='- 1'");
        (await UsageError("hero.achj", "set-frame-offset Walk/0 x=- 1 y=2")).ShouldContain("needs quotes: x='- 1'");
    }
}
