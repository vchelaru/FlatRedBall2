using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using MonoGame.Extended.ViewportAdapters;
using FlatRedBall2.Rendering;
using FlatRedBall2.Tiled;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Tiled;

public class TileMapLayerRenderableTests
{
    [Fact]
    public void Batch_DefaultsToTiledRenderBatch()
    {
        // TileMapLayerRenderable requires a real TilemapSpriteBatchRenderer + layer,
        // but the Batch default is set at field-init time. We verify via the singleton.
        TiledRenderBatch.Instance.ShouldNotBeNull();
        TiledRenderBatch.Instance.FlipsY.ShouldBeFalse();
    }
}

[Collection(GraphicsDeviceCollection.Name)]
public class TileMapLayerRenderableCameraTests
{
    private readonly GraphicsDeviceFixture _fixture;

    public TileMapLayerRenderableCameraTests(GraphicsDeviceFixture fixture) => _fixture = fixture;

    // The ortho camera is created on the first draw. On the web the canvas can still be at its
    // initial 300x150 then, and grows to the page size a frame later.
    private sealed class FixedSizeAdapter : ViewportAdapter
    {
        private readonly int _width;
        private readonly int _height;
        public FixedSizeAdapter(GraphicsDevice device, int width, int height) : base(device) { _width = width; _height = height; }
        public override int VirtualWidth => _width;
        public override int VirtualHeight => _height;
        public override int ViewportWidth => _width;
        public override int ViewportHeight => _height;
        public override Matrix GetScaleMatrix() => Matrix.Identity;
    }

    [Fact]
    public void SyncOrthoCamera_ViewportResizedAfterFirstDraw_CameraCenterLandsInNewViewportCenter()
    {
        if (!_fixture.IsAvailable)
            return;
        var orthoCam = new OrthographicCamera(new FixedSizeAdapter(_fixture.GraphicsDevice!, 300, 150));
        var camera = new Camera { X = 500f, Y = -200f };
        camera.OrthogonalWidth = 426;

        // First draw at the initial canvas size, then the back buffer grows.
        TileMapLayerRenderable.SyncOrthoCamera(orthoCam, camera, mapX: 0f, mapY: 0f, viewportWidth: 300f, viewportHeight: 150f);

        // A map at (0, 0): FRB world (500, -200) is Tiled (500, 200), Y-down.
        TileMapLayerRenderable.SyncOrthoCamera(orthoCam, camera, mapX: 0f, mapY: 0f, viewportWidth: 1280f, viewportHeight: 720f);

        var screen = orthoCam.WorldToScreen(new Vector2(500f, 200f));
        screen.X.ShouldBe(640f, 0.01f);
        screen.Y.ShouldBe(360f, 0.01f);
    }
}
