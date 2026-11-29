using System;
using System.Threading.Tasks;
using FlatRedBall2.BlazorGL;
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
            builder.Services.AddSingleton<Func<Game>>(_ => () => new IGB4.Game1());
            await builder.Build().RunAsync();
        }
    }
}
