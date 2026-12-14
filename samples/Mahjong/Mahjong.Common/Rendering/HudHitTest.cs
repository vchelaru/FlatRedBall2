using Gum.Wireframe;

namespace Mahjong.Rendering;

public static class HudHitTest
{
    /// <summary>
    /// True when <paramref name="over"/>, the Gum element under the cursor, is a HUD control: inside
    /// <paramref name="hudRoot"/> but not the full-screen root itself. Gum visuals attached to entities,
    /// such as a hovered tile's outline, sit outside the HUD and never count, even though Gum reports
    /// them under the cursor (every container has HasEvents on by default).
    /// </summary>
    public static bool IsOverHudControl(object? over, GraphicalUiElement hudRoot)
    {
        if (over is not GraphicalUiElement element || element == hudRoot) return false;
        for (var parent = element.Parent as GraphicalUiElement; parent != null; parent = parent.Parent as GraphicalUiElement)
        {
            if (parent == hudRoot) return true;
        }
        return false;
    }
}
