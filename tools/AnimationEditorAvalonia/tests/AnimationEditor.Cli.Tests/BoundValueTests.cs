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

        // A 48x32 sheet with one sprite at x 18-25, y 18-25, for the ops that read pixels.
        using var art = new SkiaSharp.SKBitmap(48, 32);
        art.Erase(SkiaSharp.SKColors.Transparent);
        for (int i = 0; i < 64; i++) art.SetPixel(18 + i % 8, 18 + i / 8, SkiaSharp.SKColors.Red);
        for (int i = 0; i < 16; i++) art.SetPixel(2 + i % 4, 2 + i / 4, SkiaSharp.SKColors.Red);
        using var png = art.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(PathOf("sheet.png"), png.ToArray());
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
    [InlineData("set-frame-region Walk/0 x=+1", "Walk/0", "LeftCoordinate")]
    [InlineData("fit-region-to-pixels Walk/0 x=20 y=20", "Walk/0", "LeftCoordinate")]
    [InlineData("flip-chain Walk axis=horizontal", "Walk/0", "RelativeX")]
    [InlineData("flip-chain Walk axis=vertical", "Walk/0", "RelativeY")]
    [InlineData("flip-polygon Walk/0/polygon/Zone axis=horizontal", "Walk/0/polygon/Zone", "Points[0].X")]
    [InlineData("set-polygon-point Walk/0/polygon/Zone index=0 x=9", "Walk/0/polygon/Zone", "Points[0].X")]
    public async Task SettingABoundValue_FailsNamingTheToken(string op, string target, string property)
    {
        var message = await Fails("bound.achj", "TokenBound", op);

        message.ShouldContain($"{target} {property} is bound to the token {{Boss:{Name(property)}}}");
        message.ShouldContain("Boss.tokens.json");
    }

    [Theory]
    [InlineData("Walk/0", "RelativeX")]
    [InlineData("Walk/0/rect/Hit", "X")]
    [InlineData("Walk/0/polygon/Zone", "Points[0].X")]
    public async Task DuplicatingFlipped_AChainWithABoundX_FailsNamingTheField(string target, string property)
    {
        var frame = Frames("bound.achj", "Walk")[0];
        frame.TokenReferences.RemoveAll(r => target != "Walk/0" || !r.StartsWith(property));
        var shape = frame.ShapesSave!.Shapes.OfType<ShapeSave>().FirstOrDefault(s => s.Name == target.Split('/')[^1]);
        frame.ShapesSave = new ShapesSave();
        if (shape is not null) frame.ShapesSave.Add(shape);
        WriteBound(frame);

        var message = await Fails("bound.achj", "TokenBound", "duplicate-chain Walk flip=horizontal name=Left");

        message.ShouldContain($"{target} {property} is bound to the token");
        message.ShouldContain($"unbind-token {target} property={property}");
        await Ok("bound.achj", "duplicate-chain Walk flip=vertical name=Down", "duplicate-chain Walk"); // X keeps its value in these
    }

    /// <summary>The first or the second point is 7,0 with its X bound to a token of 7.</summary>
    [Theory]
    [InlineData(0, "add-polygon-point Walk/0/polygon/Zone x=1 y=1 index=0", "Points[1].X")]
    [InlineData(0, "add-polygon-point Walk/0/polygon/Zone x=1 y=1 index=1", "Points[0].X")]
    [InlineData(0, "add-polygon-point Walk/0/polygon/Zone x=1 y=1", "Points[0].X")]
    [InlineData(1, "delete-polygon-point Walk/0/polygon/Zone index=0", "Points[0].X")]
    [InlineData(1, "delete-polygon-point Walk/0/polygon/Zone index=2", "Points[1].X")]
    public async Task APointsBinding_FollowsItsPoint(int bound, string op, string property)
    {
        WriteZone(bound, new() { X = bound == 0 ? 7 : 1 }, new() { X = bound == 0 ? 8 : 7 }, new() { Y = 8 }, new() { X = 3, Y = 9 });

        await Ok("bound.achj", op);
        await Ok("bound.achj", "add-chain Other"); // an open writes the token's value into whatever point the reference names

        Zone.TokenReferences.ShouldBe([$"{property} = {{Boss:Points0X}}"]);
        Zone.Points.ShouldContain(p => p.X == 7 && p.Y == 0);
        Zone.Points.Count(p => p.X == 7).ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletingABoundPoint_DropsItsBinding_AndSaysSo(bool closed)
    {
        Vector2Save[] points = [new() { X = 7 }, new() { X = 8 }, new() { Y = 8 }, new() { X = 3, Y = 9 }, .. closed ? [new Vector2Save { X = 7 }] : Array.Empty<Vector2Save>()];
        WriteZone(0, points);
        if (closed) WriteZone(Zone, "Points[0].X", "Points[4].X");

        var warnings = await Warnings("bound.achj", "delete-polygon-point Walk/0/polygon/Zone index=0");

        warnings.ShouldHaveSingleItem().ShouldContain("Points[0].X");
        warnings[0].ShouldContain("{Boss:Points0X}");
        Zone.TokenReferences.ShouldBeEmpty();
        Zone.Points[0].X.ShouldBe(8);
        Zone.Points[^1].X.ShouldBe(closed ? 8 : 3);
    }

    [Fact]
    public async Task AddingAPointBeforeTheFirst_OfAClosedOutline_KeepsTheBindingOnTheOldFirstPointOnly()
    {
        WriteZone(0, new() { X = 7 }, new() { X = 8 }, new() { Y = 8 }, new() { X = 7 });
        WriteZone(Zone, "Points[0].X", "Points[3].X");

        await Ok("bound.achj", "add-polygon-point Walk/0/polygon/Zone x=1 y=1 index=0");
        await Ok("bound.achj", "add-chain Other");

        Zone.TokenReferences.ShouldBe(["Points[1].X = {Boss:Points0X}"]);
        Zone.Points.Select(p => (p.X, p.Y)).ShouldBe([(1, 1), (7, 0), (8, 0), (0, 8), (1, 1)]);
    }

    [Fact]
    public async Task ABindingOnlyOnTheRepeatedClosingPoint_StaysWithTheFirstPoint_OrIsSaidToBeGone()
    {
        WriteZone(0, new() { X = 7 }, new() { X = 8 }, new() { Y = 8 }, new() { X = 3, Y = 9 }, new() { X = 7 });
        WriteZone(Zone, "Points[4].X");
        var before = Raw("bound.achj");

        (await Warnings("bound.achj", "add-polygon-point Walk/0/polygon/Zone x=1 y=1 index=0")).ShouldBeEmpty();
        Zone.TokenReferences.ShouldBe(["Points[1].X = {Boss:Points0X}"]);
        Zone.Points[1].X.ShouldBe(7);

        Write("bound.achj", before);
        (await Warnings("bound.achj", "delete-polygon-point Walk/0/polygon/Zone index=0")).ShouldHaveSingleItem().ShouldContain("Points[4].X to {Boss:Points0X}");
        Zone.TokenReferences.ShouldBeEmpty();
    }

    private PolygonSave Zone => Frames("bound.achj", "Walk")[0].ShapesSave!.PolygonSaves.Single();

    private void WriteZone(int bound, params Vector2Save[] points)
    {
        var zone = new PolygonSave { Name = "Zone", Points = [.. points] };
        WriteZone(zone, $"Points[{bound}].X");
    }

    private void WriteZone(PolygonSave zone, params string[] bound)
    {
        zone.TokenReferences.Clear();
        zone.TokenReferences.AddRange(bound.Select(p => $"{p} = {{Boss:Points0X}}"));
        var frame = new AnimationFrameSave { TextureName = "sheet.png", FrameLength = 0.1f, RightCoordinate = 16, BottomCoordinate = 16, ShapesSave = new ShapesSave() };
        frame.ShapesSave.Add(zone);
        WriteBound(frame);
    }

    private void WriteBound(AnimationFrameSave frame) => Write("bound.achj", new AnimationChainListSave
    {
        CoordinateType = TextureCoordinateType.Pixel, TimeMeasurementUnit = TimeMeasurementUnit.Second,
        AnimationChains = { new AnimationChainSave { Name = "Walk", Frames = { frame } } }, TokenFiles = { new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" } },
    }.ToJsonString());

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
