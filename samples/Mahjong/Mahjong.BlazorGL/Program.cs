using System;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xna.Framework;

namespace Mahjong.BlazorGL;

internal class Program
{
    private static async System.Threading.Tasks.Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<FlatRedBall2.BlazorGL.App>("#app");
        builder.Services.AddSingleton<Func<Game>>(_ => () => new Mahjong.Game1());
        await builder.Build().RunAsync();
    }
}
