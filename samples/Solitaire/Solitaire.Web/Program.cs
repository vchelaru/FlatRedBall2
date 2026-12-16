using System.Runtime.Versioning;
using System.Threading.Tasks;
using FlatRedBall2.Web;
using MonoGame.Runtime.Browser.WebGL2;

namespace Solitaire.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        var game = BrowserHost.CreateGame(() => new Solitaire.Game1());
        await BrowserGame.RunAsync(game);
    }
}
