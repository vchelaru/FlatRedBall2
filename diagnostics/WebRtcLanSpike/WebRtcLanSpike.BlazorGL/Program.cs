using System.Runtime.Versioning;
using FlatRedBall2.BlazorGL;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xna.Framework;

namespace WebRtcLanSpike;

[SupportedOSPlatform("browser")]
internal static class Program
{
    static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.Services.AddSingleton<Func<Game>>(_ => () => new Game1());

        await WebRtcPeer.ImportAsync();
        SpikeSession.NotifyUiReady();
        await builder.Build().RunAsync();
    }
}
