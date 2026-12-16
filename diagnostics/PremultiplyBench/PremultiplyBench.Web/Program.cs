using System.Runtime.InteropServices.JavaScript;
using FlatRedBall2.Web;
using MonoGame.Runtime.Browser.WebGL2;
using PremultiplyBench;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

#if WASM_AOT
BenchGame.PlatformName = "Web-AOT";
#else
BenchGame.PlatformName = "Web-Interp";
#endif
BenchGame.ExitWhenDone = false;
BenchGame.ExtraInfo = () =>
{
    try { return "Browser: " + JSHost.GlobalThis.GetPropertyAsJSObject("navigator")!.GetPropertyAsString("userAgent"); }
    catch (Exception e) { return "Browser: n/a " + e.GetType().Name; }
};
// No filesystem: emit every line to the console, which tools/measure-web.ps1 captures.
BenchGame.WriteResult = (name, text) =>
{
    foreach (var line in text.Split('\n')) Console.WriteLine($"[pmb] {name}: {line}");
    if (name.EndsWith(".done")) Console.WriteLine("[pmb-done]");
};

var game = BrowserHost.CreateGame(() => new BenchGame());
await BrowserGame.RunAsync(game);
