using System;
using FlatRedBall2.Collision;
using FlatRedBall2.Math;
using FlatRedBall2.Rendering;
using FlatRedBall2.Rendering.Batches;
using FlatRedBall2.Tests;
using FlatRedBall2.Tiled;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended.Tilemaps;
using Shouldly;
using Xunit;
using NumericsVector2 = System.Numerics.Vector2;

namespace FlatRedBall2.GoldenImage.Tests.Scenes;

// Camera.PerspectiveDistance (#2330). The measured test covers every renderable type; the golden shows them together.
[Collection(GraphicsDeviceCollection.Name)]
public class PerspectiveCameraTests
{
    private const int Width = 200;
    private const int Height = 120;
    private const int Size = SceneArt.TileSize;

    private readonly GraphicsDeviceFixture _fixture;

    public PerspectiveCameraTests(GraphicsDeviceFixture fixture) => _fixture = fixture;

    private static Screen NewScreen(GraphicsDevice device)
    {
        ShapesBatch.Instance.Initialize(device); // normally done by the engine boot, which new Screen() skips
        return new Screen { Engine = new FlatRedBallService() };
    }

    private static TileMap OneTileMap(GraphicsDevice device, float left, float top, float z)
    {
        var tilemap = new Tilemap("test", 1, 1, Size, Size, TilemapOrientation.Orthogonal);
        tilemap.Tilesets.Add(new TilemapTileset("strip", SceneArt.TileStrip(device), Size, Size, tileCount: 4, columns: 4)
        {
            FirstGlobalId = 1,
        });
        var layer = new TilemapTileLayer("Main", 1, 1, Size, Size);
        layer.SetTile(0, 0, new TilemapTile(globalId: 4));
        tilemap.Layers.Add(layer);

        var map = new TileMap(tilemap, device) { X = left, Y = top };
        map.Layers[0].Z = z;
        return map;
    }

    // Each is a 16x16 world-unit object centered at world (30, 10).
    private static void AddObject(string kind, Screen screen, GraphicsDevice device, float z)
    {
        const float x = 30f, y = 10f, half = Size / 2f;
        switch (kind)
        {
            case "sprite":
                screen.Add(new Sprite { Texture = SceneArt.Quadrants(device), X = x, Y = y, Z = z });
                break;
            case "rectangle":
                screen.Add(new AARect { X = x, Y = y, Z = z, Width = Size, Height = Size, IsVisible = true, IsFilled = true });
                break;
            case "circle":
                screen.Add(new Circle { X = x, Y = y, Z = z, Radius = half, IsVisible = true, IsFilled = true });
                break;
            case "polygon-filled":
            case "polygon-outline":
                var polygon = Polygon.CreateRectangle(Size, Size);
                polygon.X = x;
                polygon.Y = y;
                polygon.Z = z;
                polygon.IsVisible = true;
                polygon.IsFilled = kind == "polygon-filled";
                screen.Add(polygon);
                break;
            case "line":
                screen.Add(new Line { X = x - half, Y = y - half, Z = z, EndPoint = new NumericsVector2(Size, Size), IsVisible = true });
                break;
            case "path":
                screen.Add(new Path { Z = z }.MoveTo(x - half, y - half).LineTo(x + half, y + half));
                break;
            case "tile-layer":
                screen.Add(OneTileMap(device, x - half, y + half, z));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    [GoldenTheory]
    [InlineData("sprite")]
    [InlineData("rectangle")]
    [InlineData("circle")]
    [InlineData("polygon-filled")]
    [InlineData("polygon-outline")]
    [InlineData("line")]
    [InlineData("path")]
    [InlineData("tile-layer")]
    public void Draw_ObjectHalfwayToCamera_CoversTwiceTheSizeAtTwiceTheOffset(string kind)
    {
        var device = GoldenDevice.Require(_fixture);
        var screen = NewScreen(device);
        AddObject(kind, screen, device, z: 50f);
        var background = new Color(24, 32, 64);

        // Camera at (10, 0): the object's offset of (20, 10) doubles to (40, 20) and its size to 32.
        var image = OffscreenRenderer.Render(device, screen, Width, Height, cameraX: 10f, background: background,
            perspectiveDistance: 100f);
        var moved = OffscreenRenderer.Render(device, screen, Width, Height, cameraX: 10f, background: background,
            perspectiveDistance: 100f, vanishingPoint: MovedVanishingPoint);

        // Outlines are a fixed pixel thickness and anti-aliased, so edges can spill a little.
        ShouldCover32PixelsFrom(124, 24, image, background, tolerance: 2);
        ShouldCover32PixelsFrom(144, 44, moved, background, tolerance: 2);
    }

    // Pixel (80, 40). At Z = 0 the object is centered at pixel (120, 50), so doubling its offset from here
    // centers it at (160, 60).
    private static readonly NumericsVector2 MovedVanishingPoint = new(0.4f, 1f / 3f);

    private static void ShouldCover32PixelsFrom(int expectedLeft, int expectedTop, PixelImage image, Color background, int tolerance)
    {
        var (left, top, right, bottom) = Bounds(image, background);
        left.ShouldBeInRange(expectedLeft - tolerance, expectedLeft + tolerance);
        right.ShouldBeInRange(expectedLeft + 32 - tolerance, expectedLeft + 32 + tolerance);
        top.ShouldBeInRange(expectedTop - tolerance, expectedTop + tolerance);
        bottom.ShouldBeInRange(expectedTop + 32 - tolerance, expectedTop + 32 + tolerance);
    }

    [GoldenFact]
    public void Draw_ObjectsAtThreeDepths_MatchesGolden()
    {
        var device = GoldenDevice.Require(_fixture);
        var screen = NewScreen(device);
        foreach (float z in new[] { -100f, 0f, 40f })
        {
            screen.Add(OneTileMap(device, left: -40f, top: 20f, z));
            screen.Add(new Sprite { Texture = SceneArt.Quadrants(device), X = 0f, Y = 12f, Z = z });
            screen.Add(new AARect { X = 32f, Y = 12f, Z = z, Width = Size, Height = Size, IsVisible = true, Color = Color.Orange });
            screen.Add(new Circle { X = 32f, Y = -12f, Z = z, Radius = Size / 2f, IsVisible = true, Color = Color.LightGreen });
        }
        // At the camera, so it must not appear.
        screen.Add(new AARect { Z = 100f, Width = 60f, Height = 60f, IsVisible = true, IsFilled = true, Color = Color.Magenta });

        GoldenImage.Verify("camera-perspective-depths",
            OffscreenRenderer.Render(device, screen, Width, Height, perspectiveDistance: 100f));
    }

    // Gum has one zoom per batch, so entity visuals take a different path from the kinds above.
    [GoldenTheory]
    [InlineData("rectangle")]
    [InlineData("svg")]
    [InlineData("clipped")]
    [InlineData("render-target")]
    public void Draw_EntityGumHalfwayToCamera_CoversTwiceTheSizeAtTwiceTheOffset(string kind)
    {
        var device = GoldenDevice.Require(_fixture);
        using var gum = GoldenGum.Boot(_fixture);
        gum.Engine.Start<EntityGumScreen>(s => s.Kind = kind);
        var background = new Color(24, 32, 64);

        var image = OffscreenRenderer.RenderCameras(device, gum.Engine.CurrentScreen, Width, Height, background);

        gum.Engine.CurrentScreen.Camera.VanishingPoint = MovedVanishingPoint;
        var moved = OffscreenRenderer.RenderCameras(device, gum.Engine.CurrentScreen, Width, Height, background);

        // Same object and camera as Draw_ObjectHalfwayToCamera_CoversTwiceTheSizeAtTwiceTheOffset.
        ShouldCover32PixelsFrom(124, 24, image, background, tolerance: 1);
        ShouldCover32PixelsFrom(144, 44, moved, background, tolerance: 1);
    }

    [GoldenFact]
    public void Draw_EntityGumAtThreeDepthsWithHud_MatchesGolden()
    {
        var device = GoldenDevice.Require(_fixture);
        using var gum = GoldenGum.Boot(_fixture);
        gum.Engine.Start<GumDepthsScreen>(s => s.Texture = SceneArt.Quadrants(device));

        GoldenImage.Verify("camera-perspective-gum",
            OffscreenRenderer.RenderCameras(device, gum.Engine.CurrentScreen, Width, Height));
    }

    private sealed class EntityGumScreen : Screen
    {
        public string Kind { get; set; } = "";

        public override void CustomInitialize()
        {
            Camera.X = 10f;
            Camera.PerspectiveDistance = 100f;
            var entity = new Factory<PlainEntity>(this).Create();
            entity.X = 30f;
            entity.Y = 10f;
            entity.Z = 50f;
            entity.Add(Visual());
        }

        private GraphicalUiElement Visual()
        {
            if (Kind == "svg")
            {
                string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "frb-perspective-square.svg");
                System.IO.File.WriteAllText(file,
                    "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect width='16' height='16' fill='#dc3232'/></svg>");
                return Centered(new SvgRuntime { SourceFile = file, HeightUnits = Gum.DataTypes.DimensionUnitType.Absolute });
            }
            var container = (ContainerRuntime)Centered(new ContainerRuntime
            {
                ClipsChildren = Kind == "clipped",
                IsRenderTarget = Kind == "render-target",
            });
            float size = Kind == "clipped" ? Size * 2f : Size; // spills out unless the clip follows the scale
            container.AddChild(new ColoredRectangleRuntime { Width = size, Height = size, Color = Color.Orange });
            return container;
        }
    }

    private sealed class GumDepthsScreen : Screen
    {
        public Texture2D? Texture { get; set; }

        public override void CustomInitialize()
        {
            Camera.PerspectiveDistance = 100f;
            var factory = new Factory<PlainEntity>(this);
            foreach (float z in new[] { -100f, 0f, 40f })
            {
                var entity = factory.Create();
                entity.X = 20f;
                entity.Y = 14f;
                entity.Z = z;
                entity.Add(new Sprite { Texture = Texture });
                // Centered under the sprite, so the pair only lines up when both follow the depth.
                var holder = new ContainerRuntime { Width = 0f, Height = 0f };
                holder.AddChild(new ColoredRectangleRuntime { X = -Size / 2f, Y = Size / 2f + 2f, Width = Size, Height = 4f, Color = Color.Orange });
                entity.Add(holder);
            }
            Add(new ColoredRectangleRuntime { X = 4f, Y = 4f, Width = 30f, Height = 6f, Color = Color.White });
        }
    }

    private sealed class PlainEntity : Entity { }

    private static GraphicalUiElement Centered(GraphicalUiElement visual)
    {
        visual.Width = Size;
        visual.Height = Size;
        visual.XOrigin = RenderingLibrary.Graphics.HorizontalAlignment.Center;
        visual.YOrigin = RenderingLibrary.Graphics.VerticalAlignment.Center;
        return visual;
    }

    // Exclusive right/bottom.
    private static (int Left, int Top, int Right, int Bottom) Bounds(PixelImage image, Color background)
    {
        int left = image.Width, top = image.Height, right = 0, bottom = 0;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                if (image[x, y] == background) continue;
                left = System.Math.Min(left, x);
                top = System.Math.Min(top, y);
                right = System.Math.Max(right, x + 1);
                bottom = System.Math.Max(bottom, y + 1);
            }
        }
        return (left, top, right, bottom);
    }
}
