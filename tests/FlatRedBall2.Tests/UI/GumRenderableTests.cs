using System.Numerics;
using FlatRedBall2.Rendering;
using FlatRedBall2.UI;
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

    // An oversampled font rebuild stalls the frame, so text on an entity moving in Z must not ask for
    // one per frame. At a constant scale (perspective off is always 1) nothing is held back.
    [Fact]
    public void UpdateFontSettled_ScaleChanging_IsFalseUntilItHolds()
    {
        var renderable = new GumRenderable(new ContainerRuntime());

        renderable.UpdateFontSettled(1f).ShouldBeTrue();
        renderable.UpdateFontSettled(1.5f).ShouldBeFalse();
        renderable.UpdateFontSettled(1.6f).ShouldBeFalse();
        for (int i = 1; i < FontOversamplingZoomFreeze.SettleFrames; i++)
            renderable.UpdateFontSettled(1.6f).ShouldBeFalse();
        renderable.UpdateFontSettled(1.6f).ShouldBeTrue();
    }
}
