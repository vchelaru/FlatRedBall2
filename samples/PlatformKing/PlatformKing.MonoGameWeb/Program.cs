using System.Runtime.Versioning;
using MonoGame.Runtime.Browser.WebGL2;

namespace PlatformKing.MonoGameWeb;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        await BrowserGame.RunAsync(new PlatformKing.Game1());
    }
}
