using System;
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

    private static TimeSpan Sec(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void Update_ZoomSteady_ReturnsCurrentThreshold()
    {
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };

        freeze.Update(cameras, currentThreshold: 1f, Sec(0));
        freeze.Update(cameras, currentThreshold: 1f, Sec(0.016)).ShouldBe(1f);
    }

    [Fact]
    public void Update_ZoomStopped_RestoresGameThresholdOnceUnchangedForThreeFramesAndSettleTime()
    {
        // 3 is a game-set threshold, not Gum's default of 1, so a hardcoded restore would fail.
        const float gameThreshold = 3f;
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };
        freeze.Update(cameras, gameThreshold, Sec(0));

        camera.Zoom = 1.1f;
        float threshold = freeze.Update(cameras, gameThreshold, Sec(0.1));
        threshold.ShouldBe(float.MaxValue);

        // Frames 1-2 after the change, and frame 3 before the settle time, are still frozen.
        foreach (var t in new[] { 0.15, 0.2, 0.24 })
        {
            threshold = freeze.Update(cameras, threshold, Sec(t));
            threshold.ShouldBe(float.MaxValue);
        }

        freeze.Update(cameras, threshold, Sec(0.26)).ShouldBe(gameThreshold);
    }

    [Fact]
    public void Update_OneSlowFrameWithoutZoomChange_StaysFrozen()
    {
        // A pinch's events don't arrive every frame, and a long frame's input is only read the
        // frame after it, so elapsed time alone must not count as settled.
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };
        freeze.Update(cameras, 1f, Sec(0));
        camera.Zoom = 1.1f;
        float threshold = freeze.Update(cameras, 1f, Sec(0.016));

        freeze.Update(cameras, threshold, Sec(0.5)).ShouldBe(float.MaxValue);
    }

    [Fact]
    public void Update_WindowResize_Freezes()
    {
        var freeze = new FontOversamplingZoomFreeze();
        var camera = CreateCamera(1f);
        var cameras = new[] { camera };
        freeze.Update(cameras, currentThreshold: 1f, Sec(0));

        // Resizing the viewport changes the window scale with Camera.Zoom untouched.
        camera.ApplyToHostRect(new Viewport(0, 0, 1600, 900), orthogonalHeight: 720);

        freeze.Update(cameras, currentThreshold: 1f, Sec(0.016)).ShouldBe(float.MaxValue);
    }

    [Fact]
    public void Update_TwoCamerasAtDifferentSteadyZooms_DoesNotFreeze()
    {
        var freeze = new FontOversamplingZoomFreeze();
        var cameras = new[] { CreateCamera(1f), CreateCamera(2f) };

        freeze.Update(cameras, currentThreshold: 1f, Sec(0));
        freeze.Update(cameras, currentThreshold: 1f, Sec(0.016)).ShouldBe(1f);
    }
}
