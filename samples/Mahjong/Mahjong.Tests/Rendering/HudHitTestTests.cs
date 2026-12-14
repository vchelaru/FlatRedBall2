using Gum.Wireframe;
using Mahjong.Rendering;
using MonoGameGum.GueDeriving;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class HudHitTestTests
{
    // A hovered tile shows its outline, and the outline's container has Gum's default HasEvents, so the
    // cursor reports it as the element under the cursor. It is not part of the HUD and must not block the board.
    [Fact]
    public void IsOverHudControl_ElementOutsideHud_False()
    {
        var hud = new ContainerRuntime();
        var tileOutline = new ContainerRuntime();

        HudHitTest.IsOverHudControl(tileOutline, hud).ShouldBeFalse();
    }

    [Fact]
    public void IsOverHudControl_HudRoot_False()
    {
        var hud = new ContainerRuntime();

        HudHitTest.IsOverHudControl(hud, hud).ShouldBeFalse();
    }

    [Fact]
    public void IsOverHudControl_NestedHudChild_True()
    {
        var hud = new ContainerRuntime();
        var bar = new ContainerRuntime();
        var button = new ContainerRuntime();
        hud.Children.Add(bar);
        bar.Children.Add(button);

        HudHitTest.IsOverHudControl(button, hud).ShouldBeTrue();
    }

    [Fact]
    public void IsOverHudControl_Nothing_False()
    {
        HudHitTest.IsOverHudControl(null, new ContainerRuntime()).ShouldBeFalse();
    }
}
