using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class UiPointerGateTests
{
    [Fact]
    public void IsBlocked_PressStartsOnUi_BlocksUntilRelease()
    {
        var gate = new UiPointerGate();

        gate.IsBlocked(pressed: true, released: false, overUi: true).ShouldBeTrue();
        // Dragged off the button: still the button's gesture, so it must not aim or fire.
        gate.IsBlocked(pressed: false, released: false, overUi: false).ShouldBeTrue();
        gate.IsBlocked(pressed: false, released: true, overUi: false).ShouldBeTrue();
        gate.IsBlocked(pressed: false, released: false, overUi: false).ShouldBeFalse();
    }

    [Fact]
    public void IsBlocked_ReleaseOverUiWithoutSeenPress_Blocks()
    {
        // The press can land while the screen is paused, when the shooter does not run.
        var gate = new UiPointerGate();

        gate.IsBlocked(pressed: false, released: true, overUi: true).ShouldBeTrue();
    }

    [Fact]
    public void IsBlocked_GestureAwayFromUi_NotBlocked()
    {
        var gate = new UiPointerGate();

        gate.IsBlocked(pressed: true, released: false, overUi: false).ShouldBeFalse();
        gate.IsBlocked(pressed: false, released: true, overUi: false).ShouldBeFalse();
    }
}
