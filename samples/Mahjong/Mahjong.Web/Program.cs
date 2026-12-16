using System;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using FlatRedBall2.Web;
using Mahjong.Diagnostics;
using MonoGame.Runtime.Browser.WebGL2;

namespace Mahjong.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    // Must match what the build deployed (Mahjong.GumPackage.targets): Gum picks bundle vs. loose from the extension.
#if GUM_BUNDLE
    private const string GumProjectFile = "GumProject/GumProject.gumpkg";
#else
    private const string GumProjectFile = "GumProject/GumProject.gumj";
#endif

    private static async Task Main()
    {
        var game = BrowserHost.CreateGame(() =>
        {
            // ?mjdiag prints one "[mahjong-diag] {json}" console line (Console, not Debug:
            // tools/measure-web.ps1 reads the console, and Debug output is stripped from Release).
            var query = JSHost.GlobalThis.GetPropertyAsJSObject("location")?.GetPropertyAsString("search") ?? "";
            return PerfScript.IsRequested(query) ? new Mahjong.Game1(Console.WriteLine, query, GumProjectFile) : new Mahjong.Game1(gumProjectFile: GumProjectFile);
        });
        await BrowserGame.RunAsync(game);
    }
}
