using Apos.Shapes;
using Gum.Renderables;
using RenderingLibrary;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.UI;

/// <summary>
/// Issue #2245: Gum's default ShapeRenderer warmup compiles an all-features Apos.Shapes shader at
/// startup, which costs ~3 s on a web build. The engine compiles only the default version instead.
/// </summary>
[Collection(GraphicsDeviceCollection.Name)]
public class ShapeRendererWarmupTests
{
    private readonly GraphicsDeviceFixture _fixture;

    public ShapeRendererWarmupTests(GraphicsDeviceFixture fixture) => _fixture = fixture;

    [Fact]
    public void Initialize_SetsShapeRendererWarmupToDefaultVersionOnly()
    {
        if (SystemManagers.Default is not null)
            return;

        var game = _fixture.Game;
        if (game is null)
            return;

        ShapeRenderer.Self.WarmupFeatures = ShapeRenderer.DefaultWarmupFeatures;
        var engine = new FlatRedBallService();
        engine.Initialize(game);
        try
        {
            ShapeRenderer.Self.WarmupFeatures.ShouldBe(ShapeFeatures.None);
        }
        finally
        {
            engine.Shutdown();
        }
    }
}
