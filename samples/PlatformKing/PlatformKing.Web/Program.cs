using System.Runtime.Versioning;
using System.Threading.Tasks;
using FlatRedBall2.Web;
using MonoGame.Runtime.Browser.WebGL2;

namespace PlatformKing.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        var game = BrowserHost.CreateGame(() => new PlatformKing.Game1());
        await BrowserGame.RunAsync(game);
    }
}
