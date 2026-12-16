using System.Runtime.Versioning;
using System.Threading.Tasks;
using MonoGame.Runtime.Browser.WebGL2;

namespace GameNamespace.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        var game = BrowserHost.CreateGame(() => new GameNamespace.Game1());
        await BrowserGame.RunAsync(game);
    }
}
