using System.Numerics;
using FlatRedBall2.Rendering;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.UI;

public class GumRenderableTests
{
    private class TestScreen : Screen { }

    private static (TestScreen Screen, Entity Entity, ContainerRuntime Visual) NewCenteredVisualOnEntity()
    {
        var screen = new TestScreen();
        screen.Cameras[0].ApplyToHostRect(new Viewport(0, 0, 1280, 720), 720);
        var entity = new Entity { X = 150f, Y = -100f };
        var visual = new ContainerRuntime
        {
            Width = 40,
            Height = 30,
            XOrigin = HorizontalAlignment.Center,
            YOrigin = VerticalAlignment.Center,
        };
        visual.Children.Add(new ContainerRuntime { Width = 10, Height = 10, X = 5, Y = 5 });
        screen.AddGumForEntity(visual, entity, null);
        return (screen, entity, visual);
    }

    [Fact]
    public void PositionForCamera_CenteredOrigin_CentersVisualOnEntityWithYUp()
    {
        var (screen, entity, visual) = NewCenteredVisualOnEntity();
        var camera = screen.Cameras[0];
        var renderable = screen.GumRenderables[^1];

        renderable.PositionForCamera(camera);
        var canvas = camera.WorldToCanvas(new Vector2(150f, -100f));
        visual.AbsoluteLeft.ShouldBe(canvas.X - 20, 0.0001f);
        visual.AbsoluteTop.ShouldBe(canvas.Y - 15, 0.0001f);

        entity.Y += 10f;
        renderable.PositionForCamera(camera);
        var movedUp = camera.WorldToCanvas(new Vector2(150f, -90f));
        movedUp.Y.ShouldBeLessThan(canvas.Y);
        visual.AbsoluteTop.ShouldBe(movedUp.Y - 15, 0.0001f);
    }

    // Moving an entity rewrites its visual's X/Y every frame; that must place the visual directly
    // rather than re-run Gum layout, which cost ~35 µs per ball in IGB4's web build.
    [Fact]
    public void PositionForCamera_EntityMoved_DoesNotRunGumLayout()
    {
        var (screen, entity, _) = NewCenteredVisualOnEntity();
        var camera = screen.Cameras[0];
        var renderable = screen.GumRenderables[^1];
        renderable.PositionForCamera(camera);

        entity.X += 7.3f;
        entity.Y += 3.1f;
        int layoutsBefore = GraphicalUiElement.UpdateLayoutCallCount;
        renderable.PositionForCamera(camera);

        (GraphicalUiElement.UpdateLayoutCallCount - layoutsBefore).ShouldBe(0);
    }
}
