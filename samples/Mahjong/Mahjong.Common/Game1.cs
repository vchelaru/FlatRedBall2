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
    private ScreenshotScript? _screenshots;

    /// <param name="perfReport">When set, runs <see cref="PerfScript"/> on a fixed deal and hands it the report line.</param>
    /// <param name="perfOptions">The query string or argument that requested the run; see <see cref="PerfScript"/>.</param>
    public Game1(Action<string>? perfReport = null, string? perfOptions = null)
    {
        if (perfReport != null) _perf = new PerfScript(perfReport, perfOptions);
        _graphics = new GraphicsDeviceManager(this);
        // Apos.Shapes needs SM 4.0+, which KNI's FL10_0 profile provides.
        _graphics.GraphicsProfile = GraphicsProfile.FL10_0;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;

        // Portrait 9:16 design; letterboxes on resize (Locked aspect is the default).
        var ds = FlatRedBallService.Default.DisplaySettings;
        ds.ResolutionWidth = 720;
        ds.ResolutionHeight = 1280;
        ds.PreferredWindowWidth = 450;
        ds.PreferredWindowHeight = 800;
        ds.AllowUserResizing = true;
        ds.TextureFilterMode = FlatRedBall2.Rendering.TextureFilterMode.Linear;
        ds.LetterboxColor = new Color(14, 46, 28);
    }

    protected override void Initialize()
    {
        base.Initialize();
        _screenshots = ScreenshotScript.FromArgs(Environment.GetCommandLineArgs());
        var engine = FlatRedBallService.Default;
        engine.EnableAutomationMode();
        // Skip Gum's all-features shape shader warmup on web (seconds at startup there). The first
        // frame then compiles only the shader versions it draws with. Must be set before Initialize.
        if (OperatingSystem.IsBrowser())
            Gum.Renderables.ShapeRenderer.Self.WarmupFeatures = Apos.Shapes.ShapeFeatures.None;
        var settings = new EngineInitSettings
        {
            GumProjectFile = "GumProject/GumProject.gumx",
            // Smooth text when the 720x1280 design is scaled to the window. Every Gum text names the
            // bundled LiberationSans .ttf, so this also works on web (no OS font store there).
            UseFontOversampling = true,
            ProfileStartup = _perf != null,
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
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        _perf?.EndFrame();
        if (_perf?.IsDone == true && !OperatingSystem.IsBrowser()) Exit();
        _screenshots?.AfterDraw(this);
        base.Draw(gameTime);
    }
}
