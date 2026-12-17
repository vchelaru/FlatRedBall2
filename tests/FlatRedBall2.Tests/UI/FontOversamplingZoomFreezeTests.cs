using FlatRedBall2.Rendering;
using FlatRedBall2.UI;
using Microsoft.Xna.Framework.Graphics;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.UI;

public class FontOversamplingZoomFreezeTests
{
    private static Camera CreateCamera(float zoom)
    {
        var camera = new Camera();
        camera.ApplyToHostRect(new Viewport(0, 0, 1280, 720), orthogonalHeight: 720);
        camera.Zoom = zoom;
        return camera;
    }

    [Fact]
    public void Update_ZoomSteady_ReturnsCurrentThreshold()
    {
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };

        freeze.Update(cameras, currentThreshold: 1f);
        freeze.Update(cameras, currentThreshold: 1f).ShouldBe(1f);
    }

    [Fact]
    public void Update_ZoomChanging_FreezesThenRestoresGameThresholdOnSettle()
    {
        // 3 is a game-set threshold, not Gum's default of 1, so a hardcoded restore would fail.
        const float gameThreshold = 3f;
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };
        freeze.Update(cameras, gameThreshold);

        camera.Zoom = 1.1f;
        float frozen = freeze.Update(cameras, gameThreshold);
        camera.Zoom = 1.2f;
        float stillFrozen = freeze.Update(cameras, frozen);
        float settled = freeze.Update(cameras, stillFrozen);

        frozen.ShouldBe(float.MaxValue);
        stillFrozen.ShouldBe(float.MaxValue);
        settled.ShouldBe(gameThreshold);
    }

    [Fact]
    public void Update_WindowResize_Freezes()
    {
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };
        freeze.Update(cameras, currentThreshold: 1f);

        // Resizing the viewport changes the window scale with Camera.Zoom untouched.
        camera.ApplyToHostRect(new Viewport(0, 0, 1600, 900), orthogonalHeight: 720);

        freeze.Update(cameras, currentThreshold: 1f).ShouldBe(float.MaxValue);
    }

    [Fact]
    public void Update_TwoCamerasAtDifferentSteadyZooms_DoesNotFreeze()
    {
        var freeze = new FontOversamplingZoomFreeze();
        var cameras = new[] { CreateCamera(1f), CreateCamera(2f) };

        freeze.Update(cameras, currentThreshold: 1f);
        freeze.Update(cameras, currentThreshold: 1f).ShouldBe(1f);
    }
}
