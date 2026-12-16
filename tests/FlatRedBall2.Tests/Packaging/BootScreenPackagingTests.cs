using System.IO;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Packaging;

public class BootScreenPackagingTests
{
    private static string RepoRoot => TemplatePackageReferenceTests.RepoRootForTests;

    private const string PackageBootScreen = "_content/FlatRedBall2.Web/boot-screen.js";
    private const string PackageFrbWeb = "./_content/FlatRedBall2.Web/frb-web.js";

    [Theory]
    [InlineData("samples/IGB4/IGB4.Web/wwwroot/index.html", PackageBootScreen, PackageFrbWeb)]
    [InlineData("samples/Mahjong/Mahjong.Web/wwwroot/index.html", PackageBootScreen, PackageFrbWeb)]
    [InlineData("samples/PlatformKing/PlatformKing.Web/wwwroot/index.html", PackageBootScreen, PackageFrbWeb)]
    [InlineData("samples/ShmupSpace/ShmupSpace.Web/wwwroot/index.html", PackageBootScreen, PackageFrbWeb)]
    [InlineData("samples/Solitaire/Solitaire.Web/wwwroot/index.html", PackageBootScreen, PackageFrbWeb)]
    [InlineData("templates/frb2-multiplatform/MyGame.Web/wwwroot/index.html", "boot-screen.js", "./frb-web.js")]
    public void IndexHtml_LoadsBootScreenBeforeStartingTheGame(string relativeIndexPath, string bootScreenSrc, string frbWebPath)
    {
        // The script wraps fetch to count the runtime download, so it must be installed before
        // frb-web.js starts MonoGame's host, which starts that download.
        var html = File.ReadAllText(Path.Combine(RepoRoot, relativeIndexPath));

        var bootScreen = html.IndexOf($"<script src=\"{bootScreenSrc}\"></script>");
        var start = html.IndexOf($"import {{ start }} from \"{frbWebPath}\";");

        bootScreen.ShouldBeGreaterThanOrEqualTo(0);
        start.ShouldBeGreaterThan(bootScreen);
    }

    [Theory]
    [InlineData("diagnostics/MusicPitchWebSpike/MusicPitchWebSpike.Web/wwwroot/index.html")]
    [InlineData("diagnostics/PremultiplyBench/PremultiplyBench.Web/wwwroot/index.html")]
    [InlineData("diagnostics/WebRtcLanSpike/WebRtcLanSpike.Web/wwwroot/index.html")]
    [InlineData("samples/IGB4/IGB4.Web/wwwroot/index.html")]
    [InlineData("samples/Mahjong/Mahjong.Web/wwwroot/index.html")]
    [InlineData("samples/PlatformKing/PlatformKing.Web/wwwroot/index.html")]
    [InlineData("samples/ShmupSpace/ShmupSpace.Web/wwwroot/index.html")]
    [InlineData("samples/Solitaire/Solitaire.Web/wwwroot/index.html")]
    [InlineData("templates/frb2-multiplatform/MyGame.Web/wwwroot/index.html")]
    public void IndexHtml_HasTheHostAndCanvasFrbWebLooksUpAndNoBootScreenMarkup(string relativeIndexPath)
    {
        // frb-web.js start() defaults to #monogame-host and #canvas. index.html is the one
        // un-hashed file in the boot path, so the boot screen injects its own DOM instead of
        // carrying markup here.
        var html = File.ReadAllText(Path.Combine(RepoRoot, relativeIndexPath));

        Regex.IsMatch(html, @"<main id=""monogame-host"">\s*<canvas id=""canvas""></canvas>\s*</main>").ShouldBeTrue();
        html.ShouldNotContain("frb-boot-screen");
    }
}
