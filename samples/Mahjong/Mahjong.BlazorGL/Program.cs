using System;
using Mahjong.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xna.Framework;

namespace Mahjong.BlazorGL;

internal class Program
{
    // Must match what the build deployed (Mahjong.GumPackage.targets): Gum picks bundle vs. loose from the extension.
#if GUM_BUNDLE
    private const string GumProjectFile = "GumProject/GumProject.gumpkg";
#else
    private const string GumProjectFile = "GumProject/GumProject.gumx";
#endif

    private static async System.Threading.Tasks.Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<FlatRedBall2.BlazorGL.App>("#app");
        builder.Services.AddSingleton<Func<Game>>(services => () =>
        {
            // ?mjdiag prints one "[mahjong-diag] {json}" console line (Console, not Debug:
            // tools/measure-web.ps1 reads the console, and Debug output is stripped from Release).
            var query = new Uri(services.GetRequiredService<NavigationManager>().Uri).Query;
            return PerfScript.IsRequested(query) ? new Mahjong.Game1(Console.WriteLine, query, GumProjectFile) : new Mahjong.Game1(gumProjectFile: GumProjectFile);
        });
        await builder.Build().RunAsync();
    }
}
