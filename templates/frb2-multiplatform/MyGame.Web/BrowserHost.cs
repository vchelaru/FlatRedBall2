using System;
using System.Runtime.InteropServices.JavaScript;
using FlatRedBall2;
using FlatRedBall2.Diagnostics;
using FlatRedBall2.IO;
using Microsoft.Xna.Framework;

// Every type here talks to the page through JS interop.
[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

namespace GameNamespace.Web;

/// <summary>
/// Creates a FlatRedBall2 game for MonoGame's web platform with the browser services installed.
/// A web head's <c>Program.Main</c> is two lines:
/// <code>
/// var game = BrowserHost.CreateGame(() =&gt; new Game1());
/// await BrowserGame.RunAsync(game);
/// </code>
/// </summary>
/// <remarks>
/// <c>BrowserGame</c> (MonoGame.Runtime.Browser.WebGL2) is compiled into the head itself, not into a
/// library, so the head calls it and this class stops at constructing the game.
/// </remarks>
public static partial class BrowserHost
{
    /// <summary>
    /// Installs the browser services on <see cref="FlatRedBallService.Default"/>, then calls
    /// <paramref name="createGame"/>. The services are installed first so they are in place for
    /// the game's constructor and <c>Initialize</c>.
    /// </summary>
    /// <param name="createGame">Constructs the game, e.g. <c>() =&gt; new Game1()</c>.</param>
    public static Game CreateGame(Func<Game> createGame)
    {
        ArgumentNullException.ThrowIfNull(createGame);
        var service = FlatRedBallService.Default;

        // Before the game exists so the diagnostics are on from its first frame.
        var perfProbe = PerfDiagnosticsProbe.TryCreateFromQuery(
            GetLocationSearch(), service, GetBrowserLabel, Console.WriteLine, PublishToJs);
        // localStorage-backed Engine.Storage; Initialize calls this with EngineInitSettings.StorageName.
        service.StorageBackendFactory = name => new BrowserStorageBackend(name, new LocalStorageApi());
        // ApplyWindowSettings(FullscreenBorderless) maps to the browser Fullscreen API.
        service.BrowserFullscreen = new BrowserFullscreenApi();
        // A hidden tab or locked phone raises FocusLost.
        service.BrowserPageVisibility = new BrowserPageVisibilityApi();
        // Trackpad pinches (ctrl+wheel, Safari gestures) reach Cursor.TrackpadPinchScale as a smooth scale.
        service.TrackpadPinchSource = () => (float)TakeTrackpadPinchScaleJs();

        var game = createGame();
        MatchBackBufferToCanvas(game);
        if (perfProbe != null)
            game.Components.Add(new PerfProbeComponent(game, perfProbe));
        return game;
    }

    // Runs the probe once per frame; game components update inside Game.Update.
    private sealed class PerfProbeComponent : GameComponent
    {
        private readonly PerfDiagnosticsProbe _probe;

        public PerfProbeComponent(Game game, PerfDiagnosticsProbe probe) : base(game) => _probe = probe;

        public override void Update(GameTime gameTime) => _probe.OnTick();
    }

    // MonoGame converts pointer input with the back buffer size current when it handles the event.
    // Left at its 800x480 default until the first resize, a click during the engine's first frames
    // (which can block the page for seconds) lands in the wrong place, so the back buffer starts at
    // the canvas size frb-web.js set (window.frbCanvas).
    private static void MatchBackBufferToCanvas(Game game)
    {
        if (game.Services.GetService(typeof(IGraphicsDeviceManager)) is not GraphicsDeviceManager graphics)
            return;
        var canvas = JSHost.GlobalThis.GetPropertyAsJSObject("frbCanvas");
        var width = canvas?.GetPropertyAsInt32("width") ?? 0;
        var height = canvas?.GetPropertyAsInt32("height") ?? 0;
        if (width <= 0 || height <= 0)
            return;
        graphics.PreferredBackBufferWidth = width;
        graphics.PreferredBackBufferHeight = height;
    }

    private static string? GetLocationSearch() =>
        JSHost.GlobalThis.GetPropertyAsJSObject("location")?.GetPropertyAsString("search");

    // frbDiagPlatform / frbDiagPublish live in frb-web.js. A page that does not load it still gets
    // the console line, just without a browser name.
    private static string? GetBrowserLabel()
    {
        try { return DiagPlatformJs(); }
        catch (JSException) { return null; }
    }

    private static void PublishToJs(string json)
    {
        try { DiagPublishJs(json); }
        catch (JSException) { }
    }

    [JSImport("globalThis.frbDiagPlatform")]
    private static partial string? DiagPlatformJs();

    [JSImport("globalThis.frbDiagPublish")]
    private static partial void DiagPublishJs(string json);

    // Defined by frb-web.js's start().
    [JSImport("globalThis.frbTakeTrackpadPinchScale")]
    private static partial double TakeTrackpadPinchScaleJs();
}
