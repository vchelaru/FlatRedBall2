using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using FlatRedBall2;
using FlatRedBall2.Rendering;
using ShmupSpace.Screens;

namespace ShmupSpace;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        // Apos.Shapes (used transitively by FlatRedBall2 shape rendering) needs SM 4.0+.
        // KNI's FL10_0 profile provides it; the Reach default crashes at startup.
        _graphics.GraphicsProfile = GraphicsProfile.FL10_0;
        Content.RootDirectory = "Content";
        IsMouseVisible = false;

        // 240x320 portrait design. AspectPolicy.Locked (default) + null FixedAspectRatio derives
        // the 0.75 aspect from the resolution, so resizing pillarboxes/letterboxes the playfield
        // without changing its world extents. Same code runs on Desktop and BlazorGL — the engine
        // ignores PreferredWindowWidth/Height on KNI (canvas DOM owns sizing).
        var ds = FlatRedBallService.Default.DisplaySettings;
        ds.ResolutionWidth = 240;
        ds.ResolutionHeight = 320;
        ds.PreferredWindowWidth = 720;
        ds.PreferredWindowHeight = 960;
        ds.AllowUserResizing = true;

        FlatRedBallService.Default.PrepareWindow<TitleScreen>(_graphics);
    }

    protected override void Initialize()
    {
        base.Initialize();
        // Skip Gum's all-features shape shader warmup on web: ~3 s at startup there. Without it,
        // the first frame compiles only the shaders it draws with. Must be set before Initialize.
        if (System.OperatingSystem.IsBrowser())
            Gum.Renderables.ShapeRenderer.Self.WarmupFeatures = Apos.Shapes.ShapeFeatures.None;
        FlatRedBallService.Default.Initialize(this);
        FlatRedBallService.Default.EnableAutomationMode();
        FlatRedBallService.Default.Start<TitleScreen>();
    }

    protected override void Update(GameTime gameTime)
    {
        if (Keyboard.GetState().IsKeyDown(Keys.Escape)) Exit();
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        base.Draw(gameTime);
    }
}
