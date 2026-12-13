using System;
using FlatRedBall2.Rendering;
using Microsoft.Xna.Framework;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests;

// On the web, WindowMode maps to the browser Fullscreen API through the host-supplied
// IBrowserFullscreenApi (FlatRedBall2.BlazorGL wires the real one).
public class BrowserFullscreenTests
{
    private sealed class FakeFullscreenApi : IBrowserFullscreenApi
    {
        public bool IsEnabled { get; set; } = true;
        public bool IsActive { get; set; }
        public int RequestCount;
        public int ExitCount;
        public void Request() => RequestCount++;
        public void Exit() => ExitCount++;
    }

    [Fact]
    public void ApplyWindowSettings_BrowserFullscreenBorderless_RequestsBrowserFullscreen()
    {
        var api = new FakeFullscreenApi();
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserFullscreen = api };

        engine.ApplyWindowSettings(new DisplaySettings { WindowMode = WindowMode.FullscreenBorderless });

        api.RequestCount.ShouldBe(1);
    }

    [Fact]
    public void ApplyWindowSettings_BrowserWindowedWhileFullscreen_ExitsBrowserFullscreen()
    {
        var api = new FakeFullscreenApi { IsActive = true };
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserFullscreen = api };

        engine.ApplyWindowSettings(new DisplaySettings { WindowMode = WindowMode.Windowed });

        api.ExitCount.ShouldBe(1);
    }

    [Fact]
    public void IsFullscreenSupported_BrowserApiDisabled_ReturnsFalse()
    {
        // iPhone Safari: document.fullscreenEnabled is false.
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserFullscreen = new FakeFullscreenApi { IsEnabled = false } };

        engine.IsFullscreenSupported.ShouldBeFalse();
    }

    [Fact]
    public void Update_BrowserLeftFullscreenByItself_WindowModeBecomesWindowed()
    {
        // The player can leave fullscreen with Esc or a system gesture; WindowMode must follow.
        var api = new FakeFullscreenApi { IsActive = true };
        var engine = new FlatRedBallService { IsBrowserHost = true, BrowserFullscreen = api };
        engine.ApplyWindowSettings(new DisplaySettings { WindowMode = WindowMode.FullscreenBorderless });
        engine.DisplaySettings.WindowMode.ShouldBe(WindowMode.FullscreenBorderless);
        api.IsActive = false;

        engine.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1 / 60.0)));

        engine.DisplaySettings.WindowMode.ShouldBe(WindowMode.Windowed);
    }
}
