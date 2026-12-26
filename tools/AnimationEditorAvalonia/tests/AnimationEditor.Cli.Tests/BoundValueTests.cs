using System.Globalization;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>A field bound to a design token keeps the token's value, so an op that would change it fails.</summary>
public class BoundValueTests : InlineBatchTests
{
    /// <summary>bound.achj: one frame whose fields, and those of its shapes, are bound to tokens holding their current values.</summary>
    public BoundValueTests()
    {
        var values = new (string Property, double Value)[]
        {
            ("FrameLength", 0.1), ("LeftCoordinate", 0), ("RelativeX", 10), ("RelativeY", 5), ("ScaleX", 1), ("Red", 100),
            ("X", 1), ("Radius", 3), ("Points[0].X", 7),
        };
        Write("Boss.tokens.json", "{" + string.Join(",", values.Select(v =>
            $"\"{Name(v.Property)}\": {{ \"$type\": \"number\", \"$value\": {v.Value.ToString(CultureInfo.InvariantCulture)} }}")) + "}");

        var frame = new AnimationFrameSave { TextureName = "sheet.png", FrameLength = 0.1f, RightCoordinate = 16, BottomCoordinate = 16, RelativeX = 10, RelativeY = 5, Red = 100 };
        Bind(frame.TokenReferences, "FrameLength", "LeftCoordinate", "RelativeX", "RelativeY", "ScaleX", "Red");
        frame.ShapesSave = new ShapesSave();
        var rect = new AARectSave { Name = "Hit", X = 1, ScaleX = 4, ScaleY = 4 };
        Bind(rect.TokenReferences, "X");
        var circle = new CircleSave { Name = "Foot", Radius = 3 };
        Bind(circle.TokenReferences, "Radius");
        var polygon = new PolygonSave { Name = "Zone", Points = { new() { X = 7 }, new() { X = 8 }, new() { Y = 8 } } };
        Bind(polygon.TokenReferences, "Points[0].X");
        foreach (var shape in new ShapeSave[] { rect, circle, polygon }) frame.ShapesSave.Add(shape);

        var save = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel, TimeMeasurementUnit = TimeMeasurementUnit.Second };
        save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
        save.AnimationChains.Add(new AnimationChainSave { Name = "Walk", Frames = { frame } });
        Write("bound.achj", save.ToJsonString());
    }

    private static string Name(string property) => property.Replace("[", "").Replace("]", "").Replace(".", "");

    private static void Bind(List<string> references, params string[] properties) =>
        references.AddRange(properties.Select(p => $"{p} = {{Boss:{Name(p)}}}"));

    [Theory]
    [InlineData("set-frame-length Walk/0 length=0.2", "Walk/0", "FrameLength")]
    [InlineData("set-chain-length Walk length=0.2", "Walk/0", "FrameLength")]
    [InlineData("set-unit millisecond", "Walk/0", "FrameLength")]
    [InlineData("set-frame-region Walk/0 region=8,0,8,8", "Walk/0", "LeftCoordinate")]
    [InlineData("set-frame-offset Walk/0 x=3", "Walk/0", "RelativeX")]
    [InlineData("set-frame-flip Walk/0 flipH=true", "Walk/0", "RelativeX")]
    [InlineData("justify-offsets-bottom Walk", "Walk/0", "RelativeY")]
    [InlineData("set-frame-scale Walk/0 x=2", "Walk/0", "ScaleX")]
    [InlineData("set-frame-color Walk/0 red=5", "Walk/0", "Red")]
    [InlineData("clear-frame-color Walk/0 red=true", "Walk/0", "Red")]
    [InlineData("set-rect Walk/0/rect/Hit x=9", "Walk/0/rect/Hit", "X")]
    [InlineData("set-shape-common Walk/0/rect/Hit x=9", "Walk/0/rect/Hit", "X")]
    [InlineData("match-frame-size Walk/0/rect/Hit", "Walk/0/rect/Hit", "X")]
    [InlineData("fit-rect-to-pixels Walk/0/rect/Hit", "Walk/0/rect/Hit", "X")]
    [InlineData("set-circle Walk/0/circle/Foot radius=9", "Walk/0/circle/Foot", "Radius")]
    [InlineData("set-polygon Walk/0/polygon/Zone points=[[1,1],[8,0],[0,8]]", "Walk/0/polygon/Zone", "Points[0].X")]
    [InlineData("set-polygon Walk/0/polygon/Zone points=[[1,1],[8,0],[8,8],[0,8]]", "Walk/0/polygon/Zone", "Points[0].X")]
    public async Task SettingABoundValue_FailsNamingTheToken(string op, string target, string property)
    {
        var message = await Fails("bound.achj", "TokenBound", op);

        message.ShouldContain($"{target} {property} is bound to the token {{Boss:{Name(property)}}}");
        message.ShouldContain("Boss.tokens.json");
    }

    [Fact]
    public async Task SettingABoundAndAnUnboundValue_FailsWhole()
    {
        await Fails("bound.achj", "TokenBound", "set-frame-scale Walk/0 x=2 y=2");
        await Ok("bound.achj", "set-frame-scale Walk/0 x=1 y=2");
    }

    [Theory]
    [InlineData("import-chain * from=bound.achj")]
    [InlineData("import-frames Walk/0 from=bound.achj to=Run")]
    public async Task ImportThatConvertsABoundLength_Fails(string op)
    {
        WriteEmpty("ms.achj", TimeMeasurementUnit.Millisecond);
        var message = await Fails("ms.achj", "TokenBound", op);
        message.ShouldContain("bound.achj: Walk/0 FrameLength is bound to the token {Boss:FrameLength}");

        WriteEmpty("s.achj", TimeMeasurementUnit.Second);
        await Ok("s.achj", op);
        Raw("s.achj").ShouldContain("{Boss:FrameLength}");
    }

    [Theory]
    [InlineData("import-chain * from=bound.achj")]
    [InlineData("import-frames Walk/0 from=bound.achj to=Run")]
    public async Task ImportWhoseTokenFileIsMissing_WarnsNamingItsPath(string op)
    {
        WriteEmpty("s.achj", TimeMeasurementUnit.Second);
        File.Delete(PathOf("Boss.tokens.json"));

        var (o, e) = (new StringWriter(), new StringWriter());
        (await CliApp.RunAsync(["edit", PathOf("s.achj"), "--op", op], o, e)).ShouldBe(0, e.ToString());

        o.ToString().ShouldContain("'Boss.tokens.json' was not found");
    }

    [Theory]
    [InlineData("import-chain * from=sub/bound.achj")]
    [InlineData("import-frames Walk/0 from=sub/bound.achj to=Run")]
    public async Task ImportWhoseMissingTokenFileSharesAnAlias_IsRefused(string op)
    {
        // The receiving file's own Boss is a different file, which would take over the imported references.
        WriteEmpty("s.achj", TimeMeasurementUnit.Second, new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
        Directory.CreateDirectory(PathOf("sub"));
        File.Copy(PathOf("sheet.png"), PathOf("sub/sheet.png"));
        Write("sub/bound.achj", Raw("bound.achj"));

        var message = await Fails("s.achj", "Refused", op);

        message.ShouldContain("token file 'Boss.tokens.json' was not found");
        message.ShouldContain("alias 'Boss'");
    }

    private void WriteEmpty(string file, TimeMeasurementUnit unit, params TokenFileSave[] tokenFiles) => Write(file, new AnimationChainListSave
    {
        CoordinateType = TextureCoordinateType.Pixel, TimeMeasurementUnit = unit,
        AnimationChains = { new AnimationChainSave { Name = "Run" } }, TokenFiles = [.. tokenFiles],
    }.ToJsonString());

    [Fact]
    public async Task ListedTokenFileMissing_WarnsNamingItsPath()
    {
        var args = new[] { "edit", PathOf("bound.achj"), "--op", "set-frame-scale Walk/0 y=2" };
        var (o, e) = (new StringWriter(), new StringWriter());
        (await CliApp.RunAsync(args, o, e)).ShouldBe(0, e.ToString());
        o.ToString().ShouldNotContain("Boss.tokens.json");

        File.Delete(PathOf("Boss.tokens.json"));
        args[^1] = "set-frame-scale Walk/0 y=3";
        (await CliApp.RunAsync(args, o, e)).ShouldBe(0, e.ToString());

        o.ToString().ShouldContain("'Boss.tokens.json' was not found");
    }
}
