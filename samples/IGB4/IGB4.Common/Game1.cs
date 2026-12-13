using FlatRedBall2;
using IGB4.Diagnostics;
using IGB4.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace IGB4;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly Action<string>? _gumConstructionReport;

    /// <param name="gumConstructionReport">
    /// When set, the game runs <see cref="GumConstructionBenchmark"/> instead of starting a screen, hands
    /// the JSON to this callback, and (on desktop) exits.
    /// </param>
    /// <param name="popFrameReport">When set, runs <see cref="PopFrameProbe"/> and hands it the JSON line.</param>
    /// <param name="frameStatsReport">When set, runs <see cref="FrameStatsProbe"/> and hands it each JSON line.</param>
    public Game1(Action<string>? gumConstructionReport = null, Action<string>? popFrameReport = null,
        Action<string>? frameStatsReport = null)
    {
        _gumConstructionReport = gumConstructionReport;
        if (popFrameReport != null) PopFrameProbe.Active = new PopFrameProbe(popFrameReport);
        if (frameStatsReport != null) FrameStatsProbe.Active = new FrameStatsProbe(frameStatsReport);
        _graphics = new GraphicsDeviceManager(this);
        // Apos.Shapes needs SM 4.0+; the Reach default crashes at startup.
        _graphics.GraphicsProfile = GraphicsProfile.FL10_0;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        base.Initialize();
        var engine = FlatRedBallService.Default;
        // Skip Gum's all-features shape shader warmup on web: ~3 s at startup there. Without it,
        // the first frame compiles only the shaders it draws with. Must be set before Initialize.
        if (OperatingSystem.IsBrowser())
            Gum.Renderables.ShapeRenderer.Self.WarmupFeatures = Apos.Shapes.ShapeFeatures.None;
        engine.Initialize(this, new EngineInitSettings
        {
            // Relative to Content/; Gum roots its file lookups there. The web head ships the
            // project as one .gumpkg (loose .ganj animations can't be listed over HTTP).
            GumProjectFile = OperatingSystem.IsBrowser()
                ? "GumProject/GumProject.gumpkg"
                : "GumProject/GumProject.gumj",
            // Shape-only scene: grouped order saves only two draw calls here, and its overlap checks cost ~5 ms a frame on web.
            GumDrawOrder = GumDrawOrder.Hierarchical,
            // Rebuild fonts at the drawn size so text stays sharp in a window larger than the
            // 540x900 design. Every Text font is the bundled .ttf: a system font name breaks on web.
            UseFontOversampling = true,
        });
        // Inactive unless launched with --frb-auto; stripped from Release builds. Called before the
        // first screen starts so the screen's game seed comes from automation's seeded Random.
        engine.EnableAutomationMode();
        FrameStatsProbe.Active?.Attach(engine);
        // Lets a gamepad or keyboard click the focused overlay button. Once per app: these add to
        // Gum's static device lists, and a second call (say, from a restarted screen) makes Gum
        // throw on the duplicate gamepad.
        engine.Gum.UseGamepadDefaults();
        engine.Gum.UseKeyboardDefaults();
        if (_gumConstructionReport != null)
        {
            _gumConstructionReport(GumConstructionBenchmark.Run());
            return;
        }
        engine.Start<GameScreen>();
    }

    protected override void Update(GameTime gameTime)
    {
        if (_gumConstructionReport != null)
        {
            // No screen to update. The browser has no exit; the page just stays blank.
            if (!OperatingSystem.IsBrowser()) Exit();
            return;
        }
        PopFrameProbe.Active?.BeginFrame();
        FrameStatsProbe.Active?.BeginFrame();
        // Esc is the pause key, so it does not exit here.
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        base.Draw(gameTime);
        PopFrameProbe.Active?.EndFrame((float)gameTime.ElapsedGameTime.TotalSeconds);
        FrameStatsProbe.Active?.EndFrame();
    }
}
