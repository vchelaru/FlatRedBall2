using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class FocusPauseTests
{
    [Fact]
    public void ShouldPause_FocusLostDuringPlay_True()
    {
        FocusPause.ShouldPause(wasActive: true, isActive: false, canPause: true).ShouldBeTrue();
    }

    [Fact]
    public void ShouldPause_StillUnfocusedOrCannotPause_False()
    {
        // Only the moment focus goes away pauses, so Resume works while the window stays unfocused.
        FocusPause.ShouldPause(wasActive: false, isActive: false, canPause: true).ShouldBeFalse();
        FocusPause.ShouldPause(wasActive: true, isActive: false, canPause: false).ShouldBeFalse();
    }
}
