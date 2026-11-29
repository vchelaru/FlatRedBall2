using FlatRedBall2;
using IGB4.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace IGB4;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;

    public Game1()
    {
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
        });
        // Inactive unless launched with --frb-auto; stripped from Release builds. Called before the
        // first screen starts so the screen's game seed comes from automation's seeded Random.
        engine.EnableAutomationMode();
        // Lets a gamepad or keyboard click the focused overlay button. Once per app: these add to
        // Gum's static device lists, and a second call (say, from a restarted screen) makes Gum
        // throw on the duplicate gamepad.
        engine.Gum.UseGamepadDefaults();
        engine.Gum.UseKeyboardDefaults();
        engine.Start<GameScreen>();
    }

    protected override void Update(GameTime gameTime)
    {
        // Esc is the pause key, so it does not exit here.
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        base.Draw(gameTime);
    }
}
