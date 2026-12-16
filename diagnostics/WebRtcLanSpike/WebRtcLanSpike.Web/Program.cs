using System.Runtime.Versioning;
using System.Threading.Tasks;
using FlatRedBall2.Web;
using MonoGame.Runtime.Browser.WebGL2;

namespace WebRtcLanSpike;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        await WebRtcPeer.ImportAsync();
        SpikeSession.NotifyUiReady();
        var game = BrowserHost.CreateGame(() => new Game1());
        await BrowserGame.RunAsync(game);
    }
}
