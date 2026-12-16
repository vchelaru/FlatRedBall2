using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Packaging;

public class TemplateHostWiringTests
{
    private static string RepoRoot => TemplatePackageReferenceTests.RepoRootForTests;

    private static string WebDir => Path.Combine(RepoRoot, "templates", "frb2-multiplatform", "MyGame.Web");

    [Fact]
    public void Template_WebProgram_CreatesTheGameThroughBrowserHost()
    {
        // BrowserHost installs Engine.Storage, fullscreen, page visibility and the ?diag=perf probe;
        // a Program that constructs the game directly silently loses all four.
        var program = File.ReadAllText(Path.Combine(WebDir, "Program.cs"));

        program.ShouldContain("BrowserHost.CreateGame(() => new GameNamespace.Game1())");
        program.ShouldContain("await BrowserGame.RunAsync(game);");
    }

    [Theory]
    [InlineData("frb2-desktop")]
    [InlineData("frb2-multiplatform")]
    public void Template_DesktopProgram_AppliesWaylandFallbackBeforeConstructingGame(string template)
    {
        // SDL picks its video driver inside the Game constructor, so the call must come first.
        var program = File.ReadAllText(Path.Combine(RepoRoot, "templates", template, "MyGame.Desktop", "Program.cs"));

        var fallback = program.IndexOf("LinuxVideoDriver.ApplyWaylandFallback();");
        var construct = program.IndexOf("new GameNamespace.Game1()");

        fallback.ShouldBeGreaterThanOrEqualTo(0);
        construct.ShouldBeGreaterThan(fallback);
    }

    // FlatRedBall2.Web is not a NuGet package, so the template vendors its host; these keep the
    // copies from drifting. Only the namespace (C#) or the MonoGame host import path (JS) differ.
    [Theory]
    [InlineData("BrowserHost.cs")]
    [InlineData("LocalStorageApi.cs")]
    [InlineData("BrowserFullscreenApi.cs")]
    [InlineData("BrowserPageVisibilityApi.cs")]
    public void Template_VendoredHostSource_MatchesPackageCopy(string file)
    {
        var packageCopy = File.ReadAllText(Path.Combine(RepoRoot, "src", "FlatRedBall2.Web", file));
        var templateCopy = File.ReadAllText(Path.Combine(WebDir, file));

        templateCopy.Replace("namespace GameNamespace.Web;", "namespace FlatRedBall2.Web;")
            .ReplaceLineEndings().ShouldBe(packageCopy.ReplaceLineEndings());
    }

    [Theory]
    [InlineData("boot-screen.js")]
    [InlineData("pointer-refresh.js")]
    [InlineData("frb-web.js")]
    public void Template_VendoredPageScript_MatchesPackageCopy(string file)
    {
        // The package serves its scripts from _content/FlatRedBall2.Web/, two folders below the
        // page; the template serves them from the wwwroot root, beside _monogame/.
        var packageCopy = File.ReadAllText(Path.Combine(RepoRoot, "src", "FlatRedBall2.Web", "wwwroot", file));
        var templateCopy = File.ReadAllText(Path.Combine(WebDir, "wwwroot", file));

        templateCopy.Replace("\"./_monogame/monogame-web-host.js\"", "\"../../_monogame/monogame-web-host.js\"")
            .ReplaceLineEndings().ShouldBe(packageCopy.ReplaceLineEndings());
    }

    [Fact]
    public void Template_WebProject_AllowsUnsafeBlocksForJsImportGenerator()
    {
        var csproj = File.ReadAllText(Path.Combine(WebDir, "MyGame.Web.csproj"));

        csproj.ShouldContain("<AllowUnsafeBlocks>true</AllowUnsafeBlocks>");
    }

    [Fact]
    public void Template_WebProject_RootsTheSameAssembliesForTheTrimmerAsTheEngineTargets()
    {
        // Without the root, a published template game fails to load any TMX (TileMap's XmlSerializer
        // loses its constructors to trimming).
        static string[] Roots(string relativePath) =>
            XDocument.Load(Path.Combine(RepoRoot, relativePath)).Descendants("TrimmerRootAssembly")
                .Select(e => (string)e.Attribute("Include")!).Order().ToArray();

        Roots("templates/frb2-multiplatform/MyGame.Web/MyGame.Web.csproj")
            .ShouldBe(Roots("src/FlatRedBall2.Web/build/FlatRedBall2.Web.targets"));
    }

    [Fact]
    public void Template_RegisterCopiedWwwrootContent_MatchesEngineTarget()
    {
        // The template vendors the engine's FrbRegisterGeneratedWwwrootContent target (#2227).
        // Names and DependsOnTargets legitimately differ; when it runs and what it globs must not.
        const string templateFile = "templates/frb2-multiplatform/MyGame.Web/MyGame.Web.csproj";
        const string engineFile = "src/FlatRedBall2.Web/build/FlatRedBall2.Web.targets";
        var template = DescribeTarget(templateFile, "RegisterCopiedWwwrootContent");
        var engine = DescribeTarget(engineFile, "FrbRegisterGeneratedWwwrootContent");

        template.ShouldBe(engine,
            $"{templateFile} target RegisterCopiedWwwrootContent drifted from FrbRegisterGeneratedWwwrootContent " +
            $"in {engineFile}. Update the template copy to match the engine target.");
    }

    private static XElement LoadTarget(string relativePath, string targetName) =>
        XDocument.Load(Path.Combine(RepoRoot, relativePath))
            .Descendants("Target")
            .Single(element => (string?)element.Attribute("Name") == targetName);

    // Reduces a target to what it does: BeforeTargets (order-free), Condition, and its Content items.
    private static string DescribeTarget(string relativePath, string targetName)
    {
        var target = LoadTarget(relativePath, targetName);

        var beforeTargets = ((string?)target.Attribute("BeforeTargets") ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Order();
        var items = target.Descendants("Content")
            .Select(item => string.Join(" | ", item.Attributes().Select(attribute => $"{attribute.Name}={attribute.Value}")));

        return string.Join(Environment.NewLine, new[]
        {
            $"BeforeTargets={string.Join(';', beforeTargets)}",
            $"Condition={(string?)target.Attribute("Condition")}",
        }.Concat(items));
    }
}
