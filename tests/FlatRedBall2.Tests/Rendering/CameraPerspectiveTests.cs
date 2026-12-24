using FlatRedBall2.Collision;
using FlatRedBall2.Rendering;
using FlatRedBall2.Rendering.Batches;
using FlatRedBall2.UI;
using Gum.GueDeriving;
using Microsoft.Xna.Framework.Graphics;
using Shouldly;
using Xunit;
using NumericsVector2 = System.Numerics.Vector2;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;

namespace FlatRedBall2.Tests.Rendering;

// Issue #2330. The camera is off-origin and zoomed in most tests so a projection about the world
// origin, or one that ignores Zoom, fails.
public class CameraPerspectiveTests
{
    // 200x100 viewport at orthogonal height 100: one world unit is one pixel at Zoom 1.
    private static Camera MakeCamera(float? distance, float x = 0f, float y = 0f, float zoom = 1f)
    {
        var camera = new Camera { X = x, Y = y, Zoom = zoom, PerspectiveDistance = distance };
        camera.ApplyToHostRect(new Viewport(0, 0, 200, 100), orthogonalHeight: 100);
        return camera;
    }

    private static Sprite MakeSprite(float x, float y, float z, float size = 16f) =>
        new() { X = x, Y = y, Z = z, TextureScale = null, Width = size, Height = size };

    [Theory]
    [InlineData(50f, 2f)]     // halfway to the camera: twice the size
    [InlineData(0f, 1f)]
    [InlineData(-100f, 0.5f)] // twice as far: half the size
    public void WorldToScreen_Perspective_ScalesOffsetFromCameraCenter(float z, float scale)
    {
        var camera = MakeCamera(distance: 100f, x: 10f, y: 5f, zoom: 2f);

        var screen = camera.WorldToScreen(new NumericsVector2(20f, 10f), z);

        // The offset is (10, 5) world units, drawn at Zoom 2, from the viewport center (100, 50).
        screen.X.ShouldBe(100f + 10f * 2f * scale, tolerance: 1e-3f);
        screen.Y.ShouldBe(50f - 5f * 2f * scale, tolerance: 1e-3f);
    }

    [Theory]
    [InlineData(75f)]
    [InlineData(0f)]
    [InlineData(-300f)]
    public void ScreenToWorld_Perspective_InvertsWorldToScreen(float z)
    {
        var camera = MakeCamera(distance: 100f, x: 10f, y: 5f, zoom: 2f);
        // Computed by hand so the round trip can't pass by both directions ignoring Z.
        float scale = 100f / (100f - z);
        var pixel = new NumericsVector2(100f + 13f * 2f * scale, 50f - 7f * 2f * scale);

        var world = camera.ScreenToWorld(pixel, z);

        world.X.ShouldBe(23f, tolerance: 1e-3f);
        world.Y.ShouldBe(12f, tolerance: 1e-3f);
        camera.WorldToScreen(world, z).X.ShouldBe(pixel.X, tolerance: 1e-2f);
    }

    [Fact]
    public void WorldToScreen_PerspectiveOff_IgnoresZ()
    {
        var camera = MakeCamera(distance: null, x: 10f);
        var point = new NumericsVector2(23f, 12f);

        camera.WorldToScreen(point, 50f).ShouldBe(camera.WorldToScreen(point));
        camera.ScreenToWorld(point, 50f).ShouldBe(camera.ScreenToWorld(point));
    }

    [Fact]
    public void ComputeDraw_SpriteOnRaisedEntity_UsesAbsoluteZForSizeAndPosition()
    {
        var camera = MakeCamera(distance: 100f, x: 10f, y: 5f);
        var entity = new Entity { X = 20f, Y = 10f, Z = 30f };
        var sprite = MakeSprite(0f, 0f, z: 20f); // absolute Z 50: scale 2
        entity.Add(sprite);

        // Drawn through the Z = 0 matrix, so the offset from the camera is what doubles.
        sprite.ComputeDrawPosition(camera).ShouldBe(new XnaVector2(30f, 15f));
        sprite.ComputeDrawScale(16f, 8f, camera).ShouldBe(new XnaVector2(2f, 4f));
    }

    [Fact]
    public void ComputeDraw_PerspectiveOff_IgnoresZ()
    {
        var camera = MakeCamera(distance: null, x: 10f, y: 5f);
        var sprite = MakeSprite(20f, 10f, z: 50f);

        sprite.ComputeDrawPosition(camera).ShouldBe(new XnaVector2(20f, 10f));
        sprite.ComputeDrawScale(16f, 16f, camera).ShouldBe(XnaVector2.One);
    }

    [Fact]
    public void ComputeDraw_ScreenSpaceSprite_IgnoresPerspective()
    {
        var camera = MakeCamera(distance: 100f, x: 10f, y: 5f);
        var sprite = MakeSprite(20f, 10f, z: 50f);
        sprite.Batch = ScreenSpaceBatch.Instance;

        sprite.ComputeDrawPosition(camera).ShouldBe(new XnaVector2(20f, 10f));
        sprite.ComputeDrawScale(16f, 16f, camera).ShouldBe(XnaVector2.One);
    }

    [Fact]
    public void ComputeDrawPosition_SnappedSprite_SnapsUsingScaledSize()
    {
        // 15 units at scale 2 is 30 pixels, so the center lands on a whole pixel. Snapping with the
        // unscaled, odd width would put it on a half pixel.
        var camera = MakeCamera(distance: 100f);
        var sprite = MakeSprite(5.2f, 5.2f, z: 50f, size: 15f);
        camera.SnappedSprites.Add(sprite);

        sprite.ComputeDrawPosition(camera).ShouldBe(new XnaVector2(10f, 10f));
    }

    [Theory]
    [InlineData(99f, true)]
    [InlineData(100f, false)]
    [InlineData(150f, false)]
    public void IsDrawnForCamera_WorldSpaceRenderables_StopAtTheCamera(float z, bool expected)
    {
        var perspective = MakeCamera(distance: 100f);
        var flat = MakeCamera(distance: null);
        var entity = new Entity { Z = z };
        var sprite = new Sprite();
        var rectangle = new AARect { IsVisible = true };
        entity.Add(sprite);
        entity.Add(rectangle);
        var gum = new GumRenderable(new ContainerRuntime()) { Parent = entity };

        Screen.IsDrawnForCamera(gum, perspective).ShouldBe(expected);
        Screen.IsDrawnForCamera(gum, flat).ShouldBeTrue();
        Screen.IsDrawnForCamera(sprite, perspective).ShouldBe(expected);
        Screen.IsDrawnForCamera(rectangle, perspective).ShouldBe(expected);
        Screen.IsDrawnForCamera(sprite, flat).ShouldBeTrue();
        Screen.IsDrawnForCamera(rectangle, flat).ShouldBeTrue();
    }

    [Fact]
    public void IsDrawnForCamera_GumHudAndScreenSpaceSprites_DrawAtAnyZ()
    {
        var camera = MakeCamera(distance: 100f);
        var gum = new GumRenderable(new ContainerRuntime()) { Z = 150f, OwningCamera = camera };
        var sprite = new Sprite { Z = 150f, Batch = ScreenSpaceBatch.Instance };

        Screen.IsDrawnForCamera(gum, camera).ShouldBeTrue();
        Screen.IsDrawnForCamera(sprite, camera).ShouldBeTrue();
    }
}
