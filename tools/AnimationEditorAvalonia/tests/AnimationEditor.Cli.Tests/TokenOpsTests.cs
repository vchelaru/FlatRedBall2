using System.Text.Json;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>bind-token, unbind-token, remove-token-file, and how describe shows bindings.</summary>
public class TokenOpsTests : InlineBatchTests
{
    public TokenOpsTests()
    {
        WriteTokens(24);
        Write("Other.tokens.json", """{ "Size": { "$type": "number", "$value": 5 }, "Tint": { "$type": "color", "$value": "#ff0000" } }""");
    }

    private void WriteTokens(int spread) => Write("Boss.tokens.json",
        $$"""{ "Eye": { "Spread": { "$type": "number", "$value": {{spread}} }, "Drop": { "$type": "number", "$value": 7 } } }""");

    private const string BindSpread = "bind-token Walk/0 property=RelativeX token=Eye.Spread file=Boss.tokens.json";

    private async Task<string> Describe(params string[] options)
    {
        var (o, e) = (new StringWriter(), new StringWriter());
        (await CliApp.RunAsync(["describe", PathOf("hero.achj"), .. options], o, e)).ShouldBe(0, e.ToString());
        return o.ToString();
    }

    private async Task<JsonElement> DescribeJson() => JsonDocument.Parse(await Describe("--json")).RootElement;

    [Fact]
    public async Task BindToken_WritesTheReferenceTheFileAndTheValue()
    {
        await Ok("hero.achj", BindSpread);

        var root = await DescribeJson();
        var file = root.GetProperty("tokenFiles").EnumerateArray().ShouldHaveSingleItem();
        file.GetProperty("alias").GetString().ShouldBe("Boss");
        file.GetProperty("path").GetString().ShouldBe("Boss.tokens.json");
        var frame = root.GetProperty("chains")[0].GetProperty("frames")[0];
        frame.GetProperty("offset").GetProperty("x").GetDouble().ShouldBe(24);
        var token = frame.GetProperty("tokens").EnumerateArray().ShouldHaveSingleItem();
        token.GetProperty("property").GetString().ShouldBe("RelativeX");
        token.GetProperty("token").GetString().ShouldBe("{Boss:Eye.Spread}");
        token.GetProperty("value").GetDouble().ShouldBe(24);
    }

    [Fact]
    public async Task BindToken_Selectors_BindEveryTarget()
    {
        await Ok("hero.achj", "bind-token Walk/* property=RelativeY token=Eye.Drop file=Boss.tokens.json",
            "bind-token Walk/*/rect/* property=X token=Boss:Eye.Spread");

        var frames = (await DescribeJson()).GetProperty("chains")[0].GetProperty("frames").EnumerateArray().ToList();
        frames.ShouldAllBe(f => f.GetProperty("offset").GetProperty("y").GetDouble() == 7);
        var rect = frames[2].GetProperty("shapes").EnumerateArray().Single(s => s.GetProperty("type").GetString() == "rect");
        rect.GetProperty("x").GetDouble().ShouldBe(24);
        rect.GetProperty("tokens")[0].GetProperty("token").GetString().ShouldBe("{Boss:Eye.Spread}");
    }

    [Fact]
    public async Task BindToken_SeveralProperties_AllFollowTheToken_OrNoneDoes()
    {
        (await Ok("hero.achj", "bind-token Walk/2/rect/Hitbox property=ScaleY,Y token=Eye.Drop file=Boss.tokens.json")).ShouldBe(["Walk/2/rect/Hitbox"]);

        var rect = Frames("hero.achj", "Walk")[2].ShapesSave!.AARectSaves.Single();
        (rect.ScaleY, rect.Y).ShouldBe((7, 7));
        // Once more changes nothing, also when only the first is new.
        (await Ok("hero.achj", "bind-token Walk/2/rect/Hitbox property=ScaleY,Y token=Boss:Eye.Drop")).ShouldBeEmpty();
        (await Ok("hero.achj", "bind-token Walk/2/rect/Hitbox property=ScaleX,Y token=Boss:Eye.Drop")).ShouldBe(["Walk/2/rect/Hitbox"]);

        (await Fails("hero.achj", "InvalidValue", "bind-token Walk/0 property=RelativeX,Width token=Boss:Eye.Drop")).ShouldContain("'Width' is not a field");
        (await Fails("hero.achj", "InvalidValue", "bind-token Walk/0 property=Width,RelativeX token=Boss:Eye.Drop")).ShouldContain("'Width' is not a field");
    }

    [Fact]
    public async Task BindToken_AgainToTheSameToken_LeavesTheFileAlone()
    {
        await Ok("hero.achj", BindSpread, "bind-token Walk/0 property=RelativeY token=Boss:Eye.Drop");
        var before = Raw("hero.achj");

        await Ok("hero.achj", BindSpread);

        Raw("hero.achj").ShouldBe(before);
    }

    [Theory]
    [InlineData("property=RelativeZ token=Eye.Spread file=Boss.tokens.json", "InvalidValue", "RelativeX")]
    [InlineData("property=RelativeX token=Eye.Spred file=Boss.tokens.json", "NotFound", "Eye.Spread")]
    [InlineData("property=RelativeX token=Tint file=Other.tokens.json", "InvalidValue", "number")]
    [InlineData("property=RelativeX token=Eye.Spread file=Missing.tokens.json", "NotFound", "Missing.tokens.json")]
    [InlineData("property=RelativeX token=Eye.Spread file=hero.achx", "UnsupportedFile", ".tokens.json")]
    [InlineData("property=RelativeX token=Eye.Spread", "InvalidValue", "file=")]
    [InlineData("property=RelativeX token={Eye.Spread} file=Boss.tokens.json", "InvalidValue", "token=Token.Path")]
    [InlineData("property=RelativeX token={Boss:Eye.Spread} file=Boss.tokens.json", "InvalidValue", "leave out file")]
    [InlineData("property=RelativeX token=\"\" file=Boss.tokens.json", "InvalidValue", "token=Token.Path")]
    [InlineData("property=RelativeX token=Eye.Spread} file=Boss.tokens.json", "InvalidValue", "token=Token.Path")]
    [InlineData("property=RelativeX token=Boss:", "InvalidValue", "token=Alias:Token.Path")]
    [InlineData("property=RelativeX token=Boss:Eye.Spread", "NotFound", "No token file has the alias 'Boss'")]
    public async Task BindToken_ThatCannotResolve_Fails(string fields, string code, string says) =>
        (await Fails("hero.achj", code, "bind-token Walk/0 " + fields)).ShouldContain(says);

    /// <summary>Two leading slashes name a server only on Windows; elsewhere this is a local path that does not exist.</summary>
    [Fact]
    public async Task BindToken_FileOnANetworkPath_Fails()
    {
        var (code, says) = OperatingSystem.IsWindows() ? ("UnsupportedFile", "network") : ("NotFound", "Token file not found: /server/share/Boss.tokens.json");
        (await Fails("hero.achj", code, "bind-token Walk/0 property=RelativeX token=Eye.Spread file=//server/share/Boss.tokens.json")).ShouldContain(says);
    }

    [Fact]
    public async Task BindToken_TakesTheFormDescribePrints()
    {
        await Ok("hero.achj", BindSpread);
        await Ok("hero.achj", "bind-token Walk/1 property=RelativeX token={Boss:Eye.Spread}");
        Frames("hero.achj", "Walk")[1].RelativeX.ShouldBe(24);
    }

    [Fact]
    public async Task BindToken_FileOutsideTheAnimationsFolder_IsListedByItsRelativePath()
    {
        Directory.CreateDirectory(PathOf("sub"));
        foreach (var png in new[] { "sheet.png", "other.png" }) File.Copy(PathOf(png), PathOf("sub/" + png));
        Write("sub/hero.achj", Raw("hero.achj"));

        await Ok("sub/hero.achj", "bind-token Walk/0 property=RelativeX token=Eye.Spread file=../Boss.tokens.json");

        Raw("sub/hero.achj").ShouldContain("\"../Boss.tokens.json\"");
        Frames("sub/hero.achj", "Walk")[0].RelativeX.ShouldBe(24);
        WriteTokens(30);
        await Ok("sub/hero.achj", "bind-token Walk/0 property=RelativeX token=Boss:Eye.Spread");
        Frames("sub/hero.achj", "Walk")[0].RelativeX.ShouldBe(30);
    }

    [Fact]
    public async Task BindToken_FrameLengthInAMillisecondFile_IsInMilliseconds()
    {
        await Ok("hero.achj", "set-unit millisecond", "bind-token Walk/0 property=FrameLength token=Eye.Spread file=Boss.tokens.json");
        Frames("hero.achj", "Walk")[0].FrameLength.ShouldBe(24);
    }

    private const string Zone = "Walk/0/polygon/Zone";

    private Task AddZone(string points) => Ok("hero.achj", "add-shape Walk/0 type=polygon name=Zone", $"set-polygon {Zone} points={points}");

    private List<(float X, float Y)> ZonePoints => Frames("hero.achj", "Walk")[0].ShapesSave!.PolygonSaves.Single().Points.Select(p => (p.X, p.Y)).ToList();

    /// <summary>The repeated closing point is the first point, so a token on either keeps the outline closed.</summary>
    [Theory]
    [InlineData("Points[0].X")]
    [InlineData("Points[4].X")]
    public async Task BindToken_FirstPointOfAClosedOutline_KeepsItClosed(string property)
    {
        await AddZone("[[1,0],[8,0],[8,8],[0,8],[1,0]]");

        await Ok("hero.achj", $"bind-token {Zone} property={property} token=Eye.Drop file=Boss.tokens.json");
        ZonePoints.ShouldBe([(7, 0), (8, 0), (8, 8), (0, 8), (7, 0)]);

        await Ok("hero.achj", $"add-polygon-point {Zone} x=2 y=1 index=0");
        ZonePoints.ShouldBe([(2, 1), (7, 0), (8, 0), (8, 8), (0, 8), (2, 1)]);
        await Fails("hero.achj", "TokenBound", $"set-polygon-point {Zone} index=1 x=3");

        await Ok("hero.achj", $"unbind-token {Zone} property=Points[1].X", $"set-polygon-point {Zone} index=1 x=3");
        ZonePoints[1].ShouldBe((3, 0));
    }

    [Theory]
    [InlineData("Points[0].X")]
    [InlineData("Points[4].X")]
    public async Task UnbindToken_FirstPointOfAClosedOutline_FreesTheClosingPointToo(string property)
    {
        await AddZone("[[1,0],[8,0],[8,8],[0,8],[1,0]]");
        await Ok("hero.achj", $"bind-token {Zone} property=Points[0].X token=Eye.Drop file=Boss.tokens.json");

        await Ok("hero.achj", $"unbind-token {Zone} property={property}", $"set-polygon-point {Zone} index=0 x=3");

        ZonePoints.ShouldBe([(3, 0), (8, 0), (8, 8), (0, 8), (3, 0)]);
        Raw("hero.achj").ShouldNotContain("Boss");
    }

    /// <summary>One batch: the bindings the point ops moved are the ones the token ops find.</summary>
    [Fact]
    public async Task TokenOps_AfterPointOps_FindTheMovedBinding()
    {
        await AddZone("[[0,0],[8,0],[8,8],[0,8]]");

        var changed = await Ok("hero.achj", $"bind-token {Zone} property=Points[2].Y token=Eye.Drop file=Boss.tokens.json",
            $"add-polygon-point {Zone} x=4 y=-2 index=1", $"delete-polygon-point {Zone} index=0", $"add-polygon-point {Zone} x=0 y=0 index=0", "remove-token-file Boss",
            $"set-polygon-point {Zone} index=3 y=9");

        changed.ShouldContain($"{Zone} Points[3].Y");
        ZonePoints.ShouldBe([(0, 0), (4, -2), (8, 0), (8, 9), (0, 8)]);
        Raw("hero.achj").ShouldNotContain("Boss");
    }

    [Fact]
    public async Task DuplicatingFlippedABoundValue_NamesTheOpThatUnbindsIt()
    {
        await Ok("hero.achj", BindSpread);

        (await Fails("hero.achj", "TokenBound", "duplicate-chain Walk flip=horizontal name=Left")).ShouldContain("unbind-token Walk/0 property=RelativeX");

        await Ok("hero.achj", "unbind-token Walk/0 property=RelativeX", "duplicate-chain Walk flip=horizontal name=Left");
        Frames("hero.achj", "Left")[0].RelativeX.ShouldBe(-24);
    }

    [Fact]
    public async Task Describe_TokenFileOnANetworkPath_ShowsTheRestAndSaysWhy()
    {
        await Ok("hero.achj", BindSpread);
        Write("hero.achj", Raw("hero.achj").Replace("\"Boss.tokens.json\"", "\"//server/share/Boss.tokens.json\""));

        var text = await Describe();

        text.ShouldContain("tokens RelativeX={Boss:Eye.Spread} (error: ");
        text.ShouldContain("network");
        text.ShouldContain("Walk/2/rect/Hitbox");
    }

    [Fact]
    public async Task TokenOps_LockedChain_Fail()
    {
        await Ok("hero.achj", BindSpread, "set-chain-locked Walk value=true");

        await Fails("hero.achj", "Locked", "bind-token Walk/0 property=RelativeY token=Boss:Eye.Drop");
        await Fails("hero.achj", "Locked", "unbind-token Walk/0");
        await Fails("hero.achj", "Locked", "remove-token-file Boss");
    }

    [Fact]
    public async Task UnbindToken_KeepsTheValueAndMakesItEditable()
    {
        await Ok("hero.achj", BindSpread, "bind-token Walk/0 property=RelativeY token=Boss:Eye.Drop");

        await Ok("hero.achj", "unbind-token Walk/0 property=RelativeX");

        var frame = (await DescribeJson()).GetProperty("chains")[0].GetProperty("frames")[0];
        frame.GetProperty("offset").GetProperty("x").GetDouble().ShouldBe(24);
        frame.GetProperty("tokens").EnumerateArray().ShouldHaveSingleItem().GetProperty("property").GetString().ShouldBe("RelativeY");
        await Ok("hero.achj", "set-frame-offset Walk/0 x=3");
    }

    [Fact]
    public async Task UnbindToken_WithoutAProperty_UnbindsAllAndDropsTheFile()
    {
        await Ok("hero.achj", BindSpread, "bind-token Walk/1 property=RelativeY token=Boss:Eye.Drop");

        await Ok("hero.achj", "unbind-token Walk/*");

        Raw("hero.achj").ShouldNotContain("token", Case.Insensitive);
    }

    [Fact]
    public async Task UnbindToken_UnknownProperty_Fails() =>
        (await Fails("hero.achj", "InvalidValue", "unbind-token Walk/0 property=x")).ShouldContain("RelativeX");

    [Fact]
    public async Task RemoveTokenFile_UnbindsOnlyItsFields()
    {
        await Ok("hero.achj", BindSpread, "bind-token Walk/2/rect/Hitbox property=X token=Boss:Eye.Drop",
            "bind-token Walk/0 property=RelativeY token=Size file=Other.tokens.json");

        (await Ok("hero.achj", "remove-token-file Boss")).ShouldBe(["token file Boss", "Walk/0 RelativeX", "Walk/2/rect/Hitbox X"]);

        Raw("hero.achj").ShouldNotContain("Boss");
        (await Describe()).ShouldContain("tokens RelativeY={Other:Size} 5");
    }

    [Fact]
    public async Task RemoveTokenFile_ThatNothingUses_RemovesIt()
    {
        await Ok("hero.achj", BindSpread);
        var bound = Raw("hero.achj");
        var reference = bound.Split('\n').Single(l => l.Contains("{Boss:Eye.Spread}"));
        Write("unused.achj", bound.Replace(reference, reference.Replace("\"RelativeX = {Boss:Eye.Spread}\"", "")));

        await Ok("unused.achj", "remove-token-file Boss");

        Raw("unused.achj").ShouldNotContain("Boss");
    }

    [Fact]
    public async Task RemoveTokenFile_UnknownAlias_FailsListingTheAliases()
    {
        await Ok("hero.achj", BindSpread);
        (await Fails("hero.achj", "NotFound", "remove-token-file Bos")).ShouldContain("Boss");
    }

    [Fact]
    public async Task Edit_AfterATokenChanged_AppliesItEvenWhenTheOpChangesNothing()
    {
        await Ok("hero.achj", BindSpread);
        WriteTokens(30);

        (await Ok("hero.achj", BindSpread)).ShouldBe(["Walk/0"]);

        Frames("hero.achj", "Walk")[0].RelativeX.ShouldBe(30);
    }

    [Fact]
    public async Task Describe_ShowsTheTokensCurrentValueAndWhatIsBroken()
    {
        await Ok("hero.achj", BindSpread, "bind-token Walk/2/rect/Hitbox property=X token=Boss:Eye.Drop");

        WriteTokens(30);
        var text = await Describe();
        text.ShouldContain("token files Boss=Boss.tokens.json");
        text.ShouldContain("tokens RelativeX={Boss:Eye.Spread} 30");
        text.ShouldContain("tokens X={Boss:Eye.Drop} 7");

        File.Delete(PathOf("Boss.tokens.json"));
        (await Describe()).ShouldContain("tokens RelativeX={Boss:Eye.Spread} (error: ");
        (await DescribeJson()).GetProperty("chains")[0].GetProperty("frames")[0].GetProperty("tokens")[0].TryGetProperty("error", out _).ShouldBeTrue();
    }
}
