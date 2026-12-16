using System.Runtime.Versioning;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

namespace WebFrameworkBenchmark;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<BenchHost>("#app");
        await builder.Build().RunAsync();
    }
}

/// <summary>
/// KNI's standard BlazorGL loop (as in KNI's template and FlatRedBall2.BlazorGL): JS requestAnimationFrame
/// calls TickDotNet, which calls Game.Tick once.
/// </summary>
[SupportedOSPlatform("browser")]
public class BenchHost : ComponentBase
{
    [Inject] public IJSRuntime Js { get; set; }
    private BenchGame _game;

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender) Js.InvokeAsync<object>("initRenderJS", DotNetObjectReference.Create(this));
    }

    [JSInvokable]
    public void TickDotNet()
    {
        if (_game == null)
        {
            _game = new BenchGame();
            _game.Run();
        }
        _game.Tick();
    }
}
