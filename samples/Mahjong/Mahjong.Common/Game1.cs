using FlatRedBall2;
using Mahjong.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Mahjong;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private ScreenshotScript? _screenshots;

    public Game1()
    {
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
        FlatRedBallService.Default.EnableAutomationMode();
        FlatRedBallService.Default.Initialize<TitleScreen>(this, new EngineInitSettings
        {
            GumProjectFile = "GumProject/GumProject.gumx",
            // Smooth text when the 720x1280 design is scaled to the window. Every Gum text names the
            // bundled LiberationSans .ttf, so this also works on web (no OS font store there).
            UseFontOversampling = true,
        });
    }

    protected override void Update(GameTime gameTime)
    {
        if (!OperatingSystem.IsBrowser() && Keyboard.GetState().IsKeyDown(Keys.Escape)) Exit();
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        _screenshots?.AfterDraw(this);
        base.Draw(gameTime);
    }
}
