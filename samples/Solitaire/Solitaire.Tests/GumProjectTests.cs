using System;
using System.IO;
using System.Linq;
using Gum.DataTypes;
using Gum.DataTypes.Variables;
using Shouldly;
using Xunit;

namespace Solitaire.Tests;

public class GumProjectTests
{
    private static GumProjectSave LoadProject()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Solitaire.Common")))
            dir = dir.Parent;
        dir.ShouldNotBeNull();
        var path = Path.Combine(dir.FullName, "Solitaire.Common", "Content", "GumProject", "GumProject.gumj");
        return GumProjectSave.Load(path);
    }

    // Dashed strokes make Apos.Shapes compile its Dashes technique on the first frame (#1564).
    [Fact]
    public void GumProject_ComponentsAndScreens_DoNotSetStrokeDash()
    {
        var project = LoadProject();
        ElementSave[] elements = [.. project.Components, .. project.Screens];

        var dashed = elements
            .SelectMany(e => e.States.Concat(e.Categories.SelectMany(c => c.States))
                .SelectMany(s => s.Variables)
                .Select(v => (Element: e.Name, v.Name, v.Value)))
            .Where(v => v.Name.EndsWith("StrokeDashLength") || v.Name.EndsWith("StrokeGapLength"))
            .Where(v => v.Value is float f && f > 0)
            .Select(v => $"{v.Element}: {v.Name}")
            .ToList();

        dashed.ShouldBeEmpty();
    }

    // Gum gives hover, push and click to the deepest child with HasEvents. Containers and components
    // (Forms controls such as Label included) take events by default; Text, Sprite, Svg and shapes
    // don't. So a layout container or a Label caption inside a Button takes the cursor from it.
    // A caption belongs in a plain Text; a layout container needs HasEvents=false.
    // Gum's stock templates block child events at the root (ExposeChildrenEvents=false) instead.
    [Fact]
    public void ButtonComponents_ChildContainersAndComponentsDoNotTakeEvents()
    {
        var buttons = LoadProject().Components
            .Where(c => c.Behaviors.Any(b => b.BehaviorName == "ButtonBehavior"))
            .Where(c => c.DefaultState.GetValue("ExposeChildrenEvents") as bool? != false)
            .ToList();
        buttons.ShouldContain(c => c.Name == "Controls/HudButton");

        var offenders = buttons
            .SelectMany(b => b.Instances
                .Where(i => i.BaseType == "Container" || i.BaseType.Contains('/'))
                .Where(i => b.DefaultState.GetValue($"{i.Name}.HasEvents") as bool? != false)
                .Select(i => $"{b.Name}.{i.Name} ({i.BaseType})"))
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
