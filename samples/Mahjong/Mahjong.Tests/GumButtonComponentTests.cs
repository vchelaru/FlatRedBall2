using Gum.DataTypes;
using Shouldly;

namespace Mahjong.Tests;

public class GumButtonComponentTests
{
    // Gum gives the cursor to the deepest child with HasEvents, and every Container has it on by default, so a
    // layout-only container such as IconArt takes hover, push and click away from the Button unless it opts out.
    // Only the game's own buttons: the stock Controls/ templates block child events at the root instead.
    [Fact]
    public void ButtonComponents_ContainerChildrenHaveEventsOff()
    {
        var project = GumProjectSave.Load(Path.Combine(AppContext.BaseDirectory, "Content/GumProject/GumProject.gumj"));
        var buttons = project.Components
            .Where(c => !c.Name.Contains('/'))
            .Where(c => c.Behaviors.Any(b => b.BehaviorName == "ButtonBehavior"))
            .ToList();

        buttons.Count.ShouldBeGreaterThan(0);
        foreach (var button in buttons)
        {
            var state = button.DefaultState;
            (state.GetValue("ExposeChildrenEvents") as bool?).ShouldNotBe(false, $"{button.Name}: children that should take clicks must still get them");
            foreach (var container in button.Instances.Where(i => i.BaseType == "Container"))
                (state.GetValue($"{container.Name}.HasEvents") as bool?).ShouldBe(false, $"{button.Name}.{container.Name} would take the button's clicks");
        }
    }
}
