using System;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using FlatRedBall2.Web;
using IGB4.Diagnostics;
using MonoGame.Runtime.Browser.WebGL2;

namespace IGB4.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        var game = BrowserHost.CreateGame(CreateGame);
        await BrowserGame.RunAsync(game);
    }

    private static Microsoft.Xna.Framework.Game CreateGame()
    {
        var query = JSHost.GlobalThis.GetPropertyAsJSObject("location")?.GetPropertyAsString("search") ?? "";
        // ?diag=gumctor prints one "[igb4-gumctor] {json}" console line (Console, not Debug:
        // tools/measure-web.ps1 reads the console, and Debug output is stripped from Release).
        if (GumConstructionBenchmark.IsRequested(query))
            return new IGB4.Game1(json => Console.WriteLine(GumConstructionBenchmark.LinePrefix + json));
        // ?diag=framestats auto-plays and prints a "[igb4-framestats] {json}" line every 300 frames.
        if (FrameStatsProbe.IsRequested(query))
            return new IGB4.Game1(frameStatsReport: Console.WriteLine);
        // ?diag=popframe auto-plays and prints one "[igb4-popframe] {json}" line.
        return PopFrameProbe.IsRequested(query)
            ? new IGB4.Game1(popFrameReport: Console.WriteLine)
            : new IGB4.Game1();
    }
}
