using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace WebFrameworkBenchmark;

// The bench* functions are defined inline in each head's wwwroot/index.html (identical copies).
[SupportedOSPlatform("browser")]
internal static partial class BrowserInterop
{
    [JSImport("globalThis.benchQuery")] public static partial string Query();
    [JSImport("globalThis.benchNow")] public static partial double Now();
    [JSImport("globalThis.benchRenderer")] public static partial string Renderer();
    [JSImport("globalThis.benchUserAgent")] public static partial string UserAgent();
}
