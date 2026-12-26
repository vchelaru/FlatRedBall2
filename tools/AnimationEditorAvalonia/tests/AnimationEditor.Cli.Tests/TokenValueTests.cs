using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>Stored numbers that differ from their design tokens, refresh-tokens, and the ops and <c>new</c> of a .tokens.json.</summary>
public class TokenValueTests : InlineBatchTests
{
    private const string Tokens = "Boss.tokens.json";
    private const string TokenText = "{\r\n  \"Eye\": { \"$type\": \"number\", \"Spread\": { \"$value\": 24 }, \"Drop\": { \"$value\": 7.50, \"$description\": \"Down\" } },\r\n  \"Tint\": { \"$type\": \"color\", \"$value\": \"#ff0000\" }\r\n}";

    public TokenValueTests() => Write(Tokens, TokenText);

    private Task Bind(string file = "hero.achj") => Ok(file, $"bind-token Walk/0 property=RelativeX token=Eye.Spread file={Tokens}");

    private void SetByHand(string from, string to) => Write(Tokens, Raw(Tokens).Replace(from, to));

    private async Task MakeStale(string file = "hero.achj")
    {
        await Bind(file);
        SetByHand("24", "30");
    }

    private float Offset(string file) => Frames(file, "Walk")[0].RelativeX;

    private const string Says = "Walk/0 RelativeX is 24, {Boss:Eye.Spread} is 30";

    private const string Sequence =
        """{ "sources": ["hero.achj"], "sequences": [ { "name": "Run", "tracks": [ { "name": "Body", "chains": [ { "source": "hero.achj", "chain": "Walk", "start": 0 } ] } ] } ] }""";

    [Theory]
    [InlineData("hero.achj", "check")]
    [InlineData("hero.achj", "describe")]
    [InlineData("hero.achj", "describe", "--summary")]
    [InlineData("hero.achj", "at", "--chain", "Walk", "--time", "0")]
    [InlineData("hero.achj", "render", "--chain", "Walk", "--out", "out")]
    [InlineData("run.seqj", "check")]
    [InlineData("run.seqj", "describe")]
    [InlineData("run.seqj", "at", "--time", "0")]
    [InlineData("run.seqj", "render", "--at", "0", "--out", "out")]
    public async Task ReadCommands_NameTheFieldsThatDifferFromTheirTokens(string file, params string[] command)
    {
        Write("run.seqj", Sequence);
        string[] args = [command[0], PathOf(file), .. command.Skip(1).Select(a => a == "out" ? PathOf("out") : a)];
        await Bind();
        (await Run([.. args, "--json"])).Out.ShouldNotContain("refresh-tokens");

        SetByHand("24", "30");

        var text = await Run(args);
        text.Code.ShouldBe(0, text.Err);
        (text.Out + text.Err).ShouldContain(Says);
        var json = await Run([.. args, "--json"]);
        json.Code.ShouldBe(0, json.Out);
        json.Out.ShouldContain(Says);
        JsonDocument.Parse(json.Out);
    }

    [Fact]
    public async Task SetToken_OfARectsHalfSize_SaysTheFullSize()
    {
        await Bind();
        await Ok("hero.achj", $"bind-token Walk/2/rect/Hitbox property=ScaleX token=Eye.Spread file={Tokens}");

        var r = await Run("edit", PathOf(Tokens), "--op", "set-token Eye.Spread value=30");

        r.Out.ShouldContain("Updated hero.achj: 2 field(s). Hitbox 48x12 -> 60x12 (stored as half: 24x6 -> 30x6).");
    }

    [Fact]
    public async Task Check_CodesAStaleValueAndABrokenToken()
    {
        await Ok("hero.achj", $"bind-token Walk/1 property=RelativeX token=Eye.Drop file={Tokens}");
        await MakeStale();
        SetByHand("Drop", "Fall");

        var issues = JsonDocument.Parse((await Run("check", PathOf("hero.achj"), "--json")).Out).RootElement.GetProperty("issues").EnumerateArray()
            .ToLookup(i => i.GetProperty("code").GetString(), i => i.GetProperty("message").GetString()!);

        issues["stale-token"].ShouldHaveSingleItem().ShouldContain(Says);
        issues["broken-token"].ShouldHaveSingleItem().ShouldContain("Walk/1 RelativeX");
    }

    [Theory]
    [InlineData("hero.achj")]
    [InlineData("hero.achx")]
    public async Task RefreshTokens_File_WritesOnlyTheTokensValue(string file)
    {
        await MakeStale(file);
        var before = Raw(file);

        var r = await Run("refresh-tokens", PathOf(file));

        r.Code.ShouldBe(0, r.Out + r.Err);
        Offset(file).ShouldBe(30);
        Raw(file).Split('\n').Except(before.Split('\n')).ShouldHaveSingleItem().ShouldContain("30");
        (await Run("check", PathOf(file))).Out.ShouldNotContain("stale-token");
    }

    [Fact]
    public async Task RefreshTokens_Folder_UpdatesEveryFileThatNeedsIt()
    {
        Directory.CreateDirectory(PathOf("sub"));
        await MakeStale();
        Write("sub/hero.achj", Raw("hero.achj").Replace(Tokens, "../" + Tokens));
        var unbound = Raw("hero.achx");

        var r = await Run("refresh-tokens", PathOf("."), "--json");

        r.Code.ShouldBe(0, r.Out);
        JsonDocument.Parse(r.Out).RootElement.GetProperty("changed").EnumerateArray().Select(c => c.GetString()).ShouldBe(["hero.achj", "sub/hero.achj"], ignoreOrder: true);
        Offset("hero.achj").ShouldBe(30);
        Offset("sub/hero.achj").ShouldBe(30);
        Raw("hero.achx").ShouldBe(unbound);
    }

    [Fact]
    public async Task RefreshTokens_NothingDiffers_LeavesTheFileAlone()
    {
        await Bind();
        var before = Raw("hero.achj");
        (await Run("refresh-tokens", PathOf("hero.achj"))).Out.ShouldContain("No changes");
        Raw("hero.achj").ShouldBe(before);
    }

    [Theory]
    [InlineData("missing.achj", "NotFound")]
    [InlineData("tiles.tsx", "UnsupportedFile")]
    [InlineData("bad.achj", "IoFailed")]
    public async Task RefreshTokens_FileThatHasNone_Fails(string file, string code)
    {
        Write("bad.achj", "{");
        var r = await Run("refresh-tokens", PathOf(file), "--json");
        r.Code.ShouldBe(1);
        r.Out.ShouldContain($"\"{code}\"");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetToken_ChangesOnlyItsNumberAndTheBoundFields(bool withBom)
    {
        await Bind();
        await Bind("hero.achx");
        if (withBom) File.WriteAllText(PathOf(Tokens), TokenText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var before = File.ReadAllBytes(PathOf(Tokens));

        (await Ok(Tokens, "set-token Eye.Spread value=30.5")).ShouldBe(["Eye.Spread", "hero.achj", "hero.achx"], ignoreOrder: true);

        Encoding.UTF8.GetString(File.ReadAllBytes(PathOf(Tokens))).ShouldBe(Encoding.UTF8.GetString(before).Replace("24", "30.5"));
        Offset("hero.achj").ShouldBe(30.5f);
        Offset("hero.achx").ShouldBe(30.5f);
    }

    [Fact]
    public async Task SetToken_UpdatesFieldsBoundToATokenThatFollowsIt()
    {
        SetByHand("7.50", "\"{Eye.Spread}\"");
        await Ok("hero.achj", $"bind-token Walk/1 property=RelativeX token=Eye.Drop file={Tokens}");

        await Ok(Tokens, "set-token Eye.Spread value=30");

        Frames("hero.achj", "Walk")[1].RelativeX.ShouldBe(30);
    }

    [Fact]
    public async Task SetToken_ToTheNumberItHas_StillUpdatesAStaleFile()
    {
        await MakeStale();
        var tokens = Raw(Tokens);

        await Ok(Tokens, "set-token Eye.Spread value=30");

        Raw(Tokens).ShouldBe(tokens);
        Offset("hero.achj").ShouldBe(30);
    }

    [Fact]
    public async Task SetToken_LeavesFilesBoundOnlyToAnotherTokenFile()
    {
        Write("Other.tokens.json", """{ "Size": { "$type": "number", "$value": 5 } }""");
        await Ok("hero.achx", "bind-token Walk/0 property=RelativeX token=Size file=Other.tokens.json");
        Write("Other.tokens.json", Raw("Other.tokens.json").Replace("5", "6"));

        (await Ok(Tokens, "set-token Eye.Spread value=30")).ShouldBe(["Eye.Spread"]);

        Offset("hero.achx").ShouldBe(5);
    }

    [Fact]
    public async Task SetToken_Project_UpdatesFilesOutsideTheTokenFilesFolder()
    {
        Directory.CreateDirectory(PathOf("shared"));
        Write("shared/" + Tokens, TokenText);
        await Ok("hero.achj", $"bind-token Walk/0 property=RelativeX token=Eye.Spread file=shared/{Tokens}");

        (await Ok("shared/" + Tokens, "set-token Eye.Spread value=30")).ShouldBe(["Eye.Spread"]);
        Offset("hero.achj").ShouldBe(24);
        (await Run("edit", PathOf("shared/" + Tokens), "--op", "set-token Eye.Spread value=31", "--project", PathOf("."))).Code.ShouldBe(0);
        Offset("hero.achj").ShouldBe(31);
    }

    [Fact]
    public async Task SetToken_AFileThatCannotBeRead_IsNamed()
    {
        Write("bad.achj", "{");
        (await Warnings(Tokens, "set-token Eye.Spread value=30")).ShouldHaveSingleItem().ShouldContain("bad.achj");
    }

    [Fact]
    public async Task SetToken_ABoundFileIsReadOnly_LeavesEveryFileAsItWas()
    {
        await Bind();
        await Bind("hero.achx");
        var achj = Raw("hero.achj");
        File.SetAttributes(PathOf("hero.achx"), FileAttributes.ReadOnly);
        try
        {
            (await Fails(Tokens, "IoFailed", "set-token Eye.Spread value=30")).ShouldContain("hero.achx cannot be updated: The file is read-only.");
        }
        finally { File.SetAttributes(PathOf("hero.achx"), FileAttributes.Normal); }
        Raw("hero.achj").ShouldBe(achj);
    }

    [Fact]
    public async Task SetToken_ALaterFileCannotBeSaved_PutsTheWrittenOnesBack()
    {
        await Bind();
        await Bind("hero.achx");
        Write("z.achx", Raw("hero.achx").Replace("<CoordinateType>Pixel", "<CoordinateType>UV"));
        var (achj, achx) = (Raw("hero.achj"), Raw("hero.achx"));

        (await Fails(Tokens, "UnsupportedFile", "set-token Eye.Spread value=30")).ShouldContain("z.achx");

        Raw("hero.achj").ShouldBe(achj);
        Raw("hero.achx").ShouldBe(achx);
    }

    [Theory]
    [InlineData("Walk/2/rect/*", "ScaleX", "0")]
    [InlineData("Walk/2/rect/*", "ScaleY", "-3")]
    [InlineData("Walk/2/circle/Ring", "Radius", "0")]
    [InlineData("Walk/0", "Alpha", "300")]
    [InlineData("Walk/0", "Red", "-256")]
    [InlineData("Walk/0", "FrameLength", "-1")]
    [InlineData("Walk/0", "RelativeX", "1e300")]
    public async Task SetToken_ToANumberABoundFieldCannotHold_IsRefusedBeforeAnythingIsWritten(string address, string property, string value)
    {
        await Ok("hero.achj", "add-shape Walk/2 type=circle name=Ring");
        await Ok("hero.achj", $"bind-token {address} property={property} token=Eye.Drop file={Tokens}");
        var before = Raw("hero.achj");
        CliOutput r;
        // On Windows no write can get through while this is open, so one that comes before the check fails with IoFailed.
        using (File.Open(PathOf(Tokens), FileMode.Open, FileAccess.Read, FileShare.Read))
            r = await Run("edit", PathOf(Tokens), "--json", "--op", $"set-token Eye.Drop value={value}");

        r.Code.ShouldNotBe(0);
        r.Out.ShouldContain(value == "1e300" ? "value" : property);
        r.Out.ShouldNotContain("IoFailed");
        Raw(Tokens).ShouldBe(TokenText);
        Raw("hero.achj").ShouldBe(before);
    }

    [Fact]
    public async Task SetToken_FrameLengthOfAMillisecondFile_IsCheckedInMilliseconds()
    {
        await Ok("hero.achj", "set-unit millisecond", $"bind-token Walk/0 property=FrameLength token=Eye.Spread file={Tokens}");

        await Ok(Tokens, "set-token Eye.Spread value=500");

        Frames("hero.achj", "Walk")[0].FrameLength.ShouldBe(500);
        (await Fails(Tokens, "InvalidValue", "set-token Eye.Spread value=0.1")).ShouldContain("milliseconds");
    }

    [Fact]
    public async Task RefreshTokens_Folder_ALaterFileFails_PutsTheWrittenOnesBack()
    {
        await Bind();
        await Bind("hero.achx");
        Write("z.achx", Raw("hero.achx").Replace("<CoordinateType>Pixel", "<CoordinateType>UV"));
        SetByHand("24", "30");
        var (achj, achx) = (Raw("hero.achj"), Raw("hero.achx"));

        var r = await Run("refresh-tokens", PathOf("."), "--json");

        r.Code.ShouldBe(1);
        r.Out.ShouldContain("z.achx");
        Raw("hero.achj").ShouldBe(achj);
        Raw("hero.achx").ShouldBe(achx);
    }

    [Theory]
    [InlineData("Boss.tokens.json", "not a token file")]
    [InlineData("bad.achj", "{")]
    public async Task RefreshTokens_WithAWarningAndNothingToUpdate_DoesNotSayAllIsWell(string broken, string text)
    {
        await Bind();
        Write(broken, text);

        var r = await Run("refresh-tokens", PathOf("."));

        r.Out.ShouldContain("warning:");
        r.Out.ShouldContain("Nothing was updated; see the warnings.");
        r.Out.ShouldNotContain("No changes");
    }

    [Fact]
    public async Task SetToken_WithOut_IsRefused()
    {
        await Bind();
        var before = Raw("hero.achj");

        var r = await Run("edit", PathOf(Tokens), "--op", "set-token Eye.Spread value=30", "--out", PathOf("Copy.tokens.json"));

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("stay bound to the original");
        Raw(Tokens).ShouldBe(TokenText);
        Raw("hero.achj").ShouldBe(before);
        File.Exists(PathOf("Copy.tokens.json")).ShouldBeFalse();
    }

    [Fact]
    public async Task Render_TwoFiles_WarnsAboutTheSecondOne()
    {
        await MakeStale("hero.achx");

        var r = await Run("render", PathOf("hero.achj"), PathOf("hero.achx"), "--chain", "Walk", "--out", PathOf("out"));

        r.Code.ShouldBe(0, r.Err);
        r.Err.ShouldContain(Says);
    }

    [Fact]
    public async Task SetToken_Description_ChangesIt()
    {
        await Ok(Tokens, "set-token Eye.Drop value=8 description=\"Lower lid\"");
        Raw(Tokens).ShouldBe(TokenText.Replace("7.50", "8").Replace("Down", "Lower lid"));
    }

    [Theory]
    [InlineData("set-token Eye.Spred value=1", "NotFound", "Eye.Spread")]
    [InlineData("set-token Eye.Spread value=1e300", "InvalidValue", "out of range")]
    [InlineData("add-token Eye.Size value=-1e300", "InvalidValue", "out of range")]
    [InlineData("set-token Tint value=1", "InvalidValue", "number")]
    [InlineData("add-token Eye.Spread value=1", "AlreadyExists", "set-token")]
    public async Task TokenOps_ThatCannotApply_LeaveEveryFileAsItWas(string op, string code, string says) =>
        (await Fails(Tokens, code, "set-token Eye.Drop value=1", op)).ShouldContain(says);

    [Fact]
    public async Task New_MakesATokenFileThatTokensCanBeAddedToAndBound()
    {
        (await Run("new", PathOf("New.tokens.json"))).Code.ShouldBe(0);
        await Ok("New.tokens.json", "add-token Body.Half value=8 description=\"Half a body\"");
        await Ok("hero.achj", "bind-token Walk/0 property=RelativeX token=Body.Half file=New.tokens.json");
        Offset("hero.achj").ShouldBe(8);
        var token = JsonDocument.Parse(Raw("New.tokens.json")).RootElement.GetProperty("Body").GetProperty("Half");
        token.GetProperty("$type").GetString().ShouldBe("number");
        token.GetProperty("$description").GetString().ShouldBe("Half a body");
    }

    [Fact]
    public async Task AddToken_InAGroupOfNumbers_WritesNoTypeOfItsOwn()
    {
        await Ok(Tokens, "add-token Eye.Size value=3");
        var token = JsonDocument.Parse(Raw(Tokens)).RootElement.GetProperty("Eye").GetProperty("Size");
        token.TryGetProperty("$type", out _).ShouldBeFalse();
        token.GetProperty("$value").GetDouble().ShouldBe(3);
    }

    [Theory]
    [InlineData("hero.json")]
    [InlineData("hero.txt")]
    [InlineData("hero")]
    public async Task New_NameItCannotWrite_IsRefused(string name)
    {
        var r = await Run("new", PathOf(name), "--json");
        r.Code.ShouldBe(1);
        r.Out.ShouldContain("UnsupportedFile");
        File.Exists(PathOf(name)).ShouldBeFalse();
    }

    [Fact]
    public async Task New_ExistingTokenFile_IsNotOverwritten()
    {
        (await Run("new", PathOf(Tokens))).Code.ShouldBe(1);
        Raw(Tokens).ShouldBe(TokenText);
    }

    [Theory]
    [InlineData("tokens")]
    [InlineData("Boss.tokens.json")]
    public async Task Schema_ListsTheTokenOps(string topic)
    {
        foreach (string[] args in new string[][] { ["schema", topic], ["schema", topic, "--json"], ["schema"], ["edit", "--help"] })
        {
            var r = await Run(args);
            r.Code.ShouldBe(0, r.Err);
            r.Out.ShouldContain("set-token");
            r.Out.ShouldContain("add-token");
        }
        (await Run("schema", topic)).Out.ShouldNotContain("set-frame-offset");
    }
}
