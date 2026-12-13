using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests;

public class FocusTrackerTests
{
    [Fact]
    public void OnPageVisibilityChanged_BlurThenHidden_RaisesLostOnce()
    {
        // A desktop browser hiding a tab fires window blur, then visibilitychange.
        var tracker = new FocusTracker();
        int lost = 0;
        tracker.Lost += () => lost++;

        tracker.OnWindowActivationChanged(false);
        tracker.OnPageVisibilityChanged(visible: false, documentHasFocus: false);

        lost.ShouldBe(1);
        tracker.IsFocused.ShouldBeFalse();
    }

    [Fact]
    public void OnWindowActivationChanged_ActivatedWithoutPriorLoss_RaisesNothing()
    {
        // The web page starts unfocused until the first click, which then fires window focus.
        // Neither the unfocused start nor that first focus is a focus change the game should see.
        var tracker = new FocusTracker();
        int raised = 0;
        tracker.Lost += () => raised++;
        tracker.Gained += () => raised++;

        tracker.OnWindowActivationChanged(true);

        raised.ShouldBe(0);
        tracker.IsFocused.ShouldBeTrue();
    }

    [Fact]
    public void OnPageVisibilityChanged_VisibleWithFocusButNoFocusEvent_RaisesGained()
    {
        // iOS Safari: blur on lock, but no window focus event on unlock; document.hasFocus() is true.
        var tracker = new FocusTracker();
        int gained = 0;
        tracker.Gained += () => gained++;
        tracker.OnWindowActivationChanged(false);
        tracker.OnPageVisibilityChanged(visible: false, documentHasFocus: false);

        tracker.OnPageVisibilityChanged(visible: true, documentHasFocus: true);

        gained.ShouldBe(1);
    }
}
