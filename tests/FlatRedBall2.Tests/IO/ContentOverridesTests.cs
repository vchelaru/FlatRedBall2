using System;
using System.IO;
using System.Text;
using FlatRedBall2.IO;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.IO;

public class ContentOverridesTests : IDisposable
{
    private readonly string _tempDir;

    public ContentOverridesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "frb2-override-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private string WriteTempFile(string name, string text)
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static string ReadAll(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [Fact]
    public void Parse_FlagWithPair_ResolvesContentPathToOverrideFile()
    {
        var overrideFile = WriteTempFile("test.json", "{}");
        var args = new[] { "game.exe", "--frb-content-override", "Content/tuning.json=" + overrideFile };

        var overrides = ContentOverrides.Parse(args);

        overrides.TryResolve("Content/tuning.json", out var resolved).ShouldBeTrue();
        resolved.ShouldBe(Path.GetFullPath(overrideFile));
    }

    [Fact]
    public void Parse_OverrideFileMissing_ThrowsNamingTheFile()
    {
        var missing = Path.Combine(_tempDir, "nope.json");
        var args = new[] { "--frb-content-override", "Content/tuning.json=" + missing };

        var exception = Should.Throw<FileNotFoundException>(() => ContentOverrides.Parse(args));

        exception.Message.ShouldContain(missing);
        exception.Message.ShouldContain("Content/tuning.json");
    }

    [Fact]
    public void Parse_ValueWithoutEquals_ThrowsArgumentException()
    {
        var args = new[] { "--frb-content-override", "Content/tuning.json" };

        Should.Throw<ArgumentException>(() => ContentOverrides.Parse(args));
    }

    [Fact]
    public void OpenStream_OverriddenPath_ReadsOverrideFile()
    {
        var overrideFile = WriteTempFile("test.json", "override");
        var overrides = ContentOverrides.Parse(new[] { "--frb-content-override", "Content/tuning.json=" + overrideFile });

        // Backslashes and a leading "./" name the same content file.
        using var stream = TitleContent.OpenStream(@".\Content\tuning.json", overrides,
            _ => throw new InvalidOperationException("title container should not be read"));

        ReadAll(stream).ShouldBe("override");
    }

    [Fact]
    public void OpenStream_PathNotOverridden_ReadsTitleContainer()
    {
        var overrideFile = WriteTempFile("test.json", "override");
        var overrides = ContentOverrides.Parse(new[] { "--frb-content-override", "Content/tuning.json=" + overrideFile });
        string? requested = null;

        using var stream = TitleContent.OpenStream("Content/other.json", overrides,
            path => { requested = path; return new MemoryStream(Encoding.UTF8.GetBytes("original")); });

        requested.ShouldBe("Content/other.json");
        ReadAll(stream).ShouldBe("original");
    }

    [Fact]
    public void EnableAutomationMode_OverrideWithoutFrbAuto_ActivatesOverride()
    {
        // Overrides ride on EnableAutomationMode's Debug-only call site, but a plain Debug run
        // without --frb-auto still gets them.
        var overrideFile = WriteTempFile("test.json", "{}");
        var engine = new FlatRedBallService();

        engine.EnableAutomationMode(seed: null, new[] { "game.exe", "--frb-content-override", "Content/tuning.json=" + overrideFile });

        engine.ContentOverrides.TryResolve("Content/tuning.json", out _).ShouldBeTrue();
    }

    [Fact]
    public void PlatformerConfigFromJson_OverrideActiveOnDefaultEngine_LoadsReplacement()
    {
        // End to end through an engine read site. The content path is unique to this test, so
        // swapping Default's overrides cannot change what any other test loads.
        var overrideFile = WriteTempFile("platformer.json", "{ \"movement\": {} }");
        var engine = FlatRedBallService.Default;
        var previous = engine.ContentOverrides;
        try
        {
            engine.ContentOverrides = ContentOverrides.Parse(new[]
                { "--frb-content-override", "Content/ContentOverridesTests/missing.json=" + overrideFile });

            var config = FlatRedBall2.Movement.PlatformerConfig.FromJson("Content/ContentOverridesTests/missing.json");

            config.Movement.ShouldNotBeNull();
        }
        finally
        {
            engine.ContentOverrides = previous;
        }
    }
}
