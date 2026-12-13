using System;
using System.Collections.Generic;
using FlatRedBall2.Rendering;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests;

public class FlatRedBallServiceFocusTests
{
    private sealed class FakePageVisibilityApi : IBrowserPageVisibilityApi
    {
        public bool IsVisible { get; set; } = true;
        public bool HasFocus { get; set; } = true;
        public event Action? VisibilityChanged;
        public void Raise() => VisibilityChanged?.Invoke();
    }

    private sealed class FocusScreen : Screen
    {
        public List<string> Calls { get; } = new();
        public override void CustomFocusLost() => Calls.Add("lost");
        public override void CustomFocusGained() => Calls.Add("gained");
    }

    [Fact]
    public void BrowserPageVisibility_HiddenThenVisible_RaisesEventsAndScreenHooks()
    {
        var api = new FakePageVisibilityApi();
        var engine = new FlatRedBallService { BrowserPageVisibility = api };
        engine.Start<FocusScreen>();
        var events = new List<string>();
        engine.FocusLost += () => events.Add("lost");
        engine.FocusGained += () => events.Add("gained");

        api.IsVisible = false;
        api.Raise();
        engine.IsFocused.ShouldBeFalse();
        api.IsVisible = true;
        api.Raise();

        events.ShouldBe(new[] { "lost", "gained" });
        ((FocusScreen)engine.CurrentScreen).Calls.ShouldBe(new[] { "lost", "gained" });
    }
}
