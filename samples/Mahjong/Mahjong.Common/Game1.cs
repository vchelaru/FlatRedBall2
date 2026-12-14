using FlatRedBall2;
using Mahjong.Diagnostics;
using Mahjong.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Mahjong;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly PerfScript? _perf;
    private readonly string _gumProjectFile;
    private ScreenshotScript? _screenshots;
    private readonly StartupProbe? _startup = OperatingSystem.IsBrowser() ? null : StartupProbe.FromArgs(Environment.GetCommandLineArgs());

    /// <param name="perfReport">When set, runs <see cref="PerfScript"/> on a fixed deal and hands it the report line.</param>
    /// <param name="perfOptions">The query string or argument that requested the run; see <see cref="PerfScript"/>.</param>
    /// <param name="gumProjectFile">The Gum project under Content/: <c>.gumj</c> for loose files, <c>.gumpkg</c> for the web bundle.</param>
    public Game1(Action<string>? perfReport = null, string? perfOptions = null, string gumProjectFile = "GumProject/GumProject.gumj")
    {
        _gumProjectFile = gumProjectFile;
        _startup?.Mark("Game1 constructor");
        if (perfReport != null) _perf = new PerfScript(perfReport, perfOptions);
        _graphics = new GraphicsDeviceManager(this);
        // Apos.Shapes needs SM 4.0+, which KNI's FL10_0 profile provides.
        _graphics.GraphicsProfile = GraphicsProfile.FL10_0;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;

        // Any window shape: the camera fills the window and the short side is always 720 world units, so the
        // HUD keeps its size. Portrait pins the width (Width axis), landscape the height; see UpdateDominantAxis.
        var ds = FlatRedBallService.Default.DisplaySettings;
        ds.ResolutionWidth = 720;
        ds.ResolutionHeight = 720;
        ds.AspectPolicy = FlatRedBall2.Rendering.AspectPolicy.Free;
        ds.DominantAxis = FlatRedBall2.Rendering.DominantAxis.Width;
        ds.PreferredWindowWidth = 450;
        ds.PreferredWindowHeight = 800;
        ds.AllowUserResizing = true;
        // Diagnostic: --window 800x450 opens at that size (screenshots of each layout).
        if (ScreenshotScript.WindowSize(Environment.GetCommandLineArgs()) is { } size)
            (ds.PreferredWindowWidth, ds.PreferredWindowHeight) = size;
        ds.TextureFilterMode = FlatRedBall2.Rendering.TextureFilterMode.Linear;
    }

    protected override void Initialize()
    {
        _startup?.Mark("Initialize start");
        base.Initialize();
        _screenshots = ScreenshotScript.FromArgs(Environment.GetCommandLineArgs());
        var engine = FlatRedBallService.Default;
        // The first screen sizes its fonts and atlas from the camera; fit it to this window shape now, or it
        // builds them for the constructor's portrait axis and rebuilds them on the first frame.
        UpdateDominantAxis();
        engine.EnableAutomationMode();
        // Skip Gum's all-features shape shader warmup on web (seconds at startup there). The first
        // frame then compiles only the shader versions it draws with. Must be set before Initialize.
        if (OperatingSystem.IsBrowser())
            Gum.Renderables.ShapeRenderer.Self.WarmupFeatures = Apos.Shapes.ShapeFeatures.None;
        var settings = new EngineInitSettings
        {
            GumProjectFile = _gumProjectFile,
            // Smooth text when the 720x1280 design is scaled to the window. Every Gum text names the
            // bundled LiberationSans .ttf, so this also works on web (no OS font store there).
            UseFontOversampling = true,
            ProfileStartup = _perf != null || _startup != null,
            // Saved level progress: files under LocalApplicationData/mahjong on desktop, localStorage on web.
            StorageName = "mahjong",
        };
        if (_perf != null)
        {
            // Straight into a fixed deal, so the startup report covers the board's load.
            engine.Initialize(this, settings);
            engine.Start<GameScreen>(_perf.Configure);
        }
        else
        {
            engine.Initialize<TitleScreen>(this, settings);
        }
    }

    protected override void Update(GameTime gameTime)
    {
        if (!OperatingSystem.IsBrowser() && Keyboard.GetState().IsKeyDown(Keys.Escape)) Exit();
        _perf?.BeginFrame();
        _startup?.BeginFrame();
        UpdateDominantAxis();
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    /// <summary>Resizes the window, as a player dragging its border would. Used by <see cref="ScreenshotScript"/>.</summary>
    public void ResizeWindow(int width, int height)
    {
        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        _graphics.ApplyChanges();
    }

    // The engine re-reads DisplaySettings every frame, so a resize or rotation re-fits the camera the same frame.
    private void UpdateDominantAxis()
    {
        var pp = GraphicsDevice.PresentationParameters;
        FlatRedBallService.Default.DisplaySettings.DominantAxis = Rendering.ScreenLayout.IsLandscape(pp.BackBufferWidth, pp.BackBufferHeight)
            ? FlatRedBall2.Rendering.DominantAxis.Height
            : FlatRedBall2.Rendering.DominantAxis.Width;
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        _perf?.EndFrame();
        _startup?.EndFrame();
        if (_startup?.IsDone == true) Exit();
        if (_perf?.IsDone == true && !OperatingSystem.IsBrowser()) Exit();
        _screenshots?.AfterDraw(this);
        base.Draw(gameTime);
    }
}
