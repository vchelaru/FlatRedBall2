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
        engine.Initialize(this, new EngineInitSettings
        {
            // Relative to Content/; Gum roots its file lookups there.
            GumProjectFile = "GumProject/GumProject.gumj",
        });
        // Inactive unless launched with --frb-auto; stripped from Release builds. Called before the
        // first screen starts so the screen's game seed comes from automation's seeded Random.
        engine.EnableAutomationMode();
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
