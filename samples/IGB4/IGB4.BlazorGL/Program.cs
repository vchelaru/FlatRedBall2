using System;
using System.Threading.Tasks;
using FlatRedBall2.BlazorGL;
using IGB4.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xna.Framework;

namespace IGB4.BlazorGL
{
    internal class Program
    {
        private static async Task Main(string[] args)
        {
            var builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<App>("#app");
            builder.Services.AddSingleton<Func<Game>>(services => () =>
            {
                // ?diag=gumctor prints one "[igb4-gumctor] {json}" console line (Console, not Debug:
                // tools/measure-web.ps1 reads the console, and Debug output is stripped from Release).
                var query = new Uri(services.GetRequiredService<NavigationManager>().Uri).Query;
                if (GumConstructionBenchmark.IsRequested(query))
                    return new IGB4.Game1(json => Console.WriteLine(GumConstructionBenchmark.LinePrefix + json));
                // ?diag=framestats auto-plays and prints a "[igb4-framestats] {json}" line every 300 frames.
                if (FrameStatsProbe.IsRequested(query))
                    return new IGB4.Game1(frameStatsReport: Console.WriteLine);
                // ?diag=popframe auto-plays and prints one "[igb4-popframe] {json}" line.
                return PopFrameProbe.IsRequested(query)
                    ? new IGB4.Game1(popFrameReport: Console.WriteLine)
                    : new IGB4.Game1();
            });
            await builder.Build().RunAsync();
        }
    }
}
