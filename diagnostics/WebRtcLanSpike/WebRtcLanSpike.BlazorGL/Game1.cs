using System.Runtime.Versioning;
using FlatRedBall2;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace WebRtcLanSpike;

[SupportedOSPlatform("browser")]
public class Game1 : Game
{
    public Game1()
    {
        var graphics = new GraphicsDeviceManager(this);
        graphics.GraphicsProfile = GraphicsProfile.FL10_0;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        base.Initialize();
        FlatRedBallService.Default.Initialize<SpikeScreen>(this);
    }

    protected override void Update(GameTime gameTime)
    {
        FlatRedBallService.Default.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FlatRedBallService.Default.Draw();
        base.Draw(gameTime);
    }
}
