using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class FocusPauseTests
{
    [Fact]
    public void ShouldPause_FocusLostDuringPlay_True()
    {
        var focus = new FocusPause();
        focus.ShouldPause(isActive: true, canPause: true).ShouldBeFalse();
        focus.ShouldPause(isActive: false, canPause: true).ShouldBeTrue();
    }

    [Fact]
    public void ShouldPause_StartsUnfocused_False()
    {
        // The web build reports inactive until the page first gets focus; that is not a focus loss.
        var focus = new FocusPause();
        focus.ShouldPause(isActive: false, canPause: true).ShouldBeFalse();
        focus.ShouldPause(isActive: false, canPause: true).ShouldBeFalse();
    }

    [Fact]
    public void ShouldPause_StillUnfocusedOrCannotPause_False()
    {
        // Only the moment focus goes away pauses, so Resume works while the window stays unfocused.
        var focus = new FocusPause();
        focus.ShouldPause(isActive: true, canPause: true);
        focus.ShouldPause(isActive: false, canPause: true).ShouldBeTrue();
        focus.ShouldPause(isActive: false, canPause: true).ShouldBeFalse();

        var blocked = new FocusPause();
        blocked.ShouldPause(isActive: true, canPause: true);
        blocked.ShouldPause(isActive: false, canPause: false).ShouldBeFalse();
    }
}
