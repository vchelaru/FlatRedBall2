using System.Xml.Linq;
using Shouldly;

namespace Mahjong.Tests;

public class GumButtonComponentTests
{
    // Gum gives the cursor to the deepest child with HasEvents, and every Container has it on by default, so a
    // layout-only container such as IconArt takes hover, push and click away from the Button unless it opts out.
    [Fact]
    public void ButtonComponents_ContainerChildrenHaveEventsOff()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Content/GumProject/Components");
        var buttons = Directory.GetFiles(folder, "*.gucx")
            .Select(XDocument.Load)
            .Where(d => d.Descendants("BehaviorName").Any(b => b.Value == "ButtonBehavior"))
            .ToList();

        buttons.Count.ShouldBeGreaterThan(0);
        foreach (var doc in buttons)
        {
            var name = doc.Root!.Element("Name")!.Value;
            var defaultState = doc.Root.Elements("State").Single(s => s.Element("Name")!.Value == "Default");
            string? Value(string variable) =>
                defaultState.Elements("Variable").SingleOrDefault(v => (string?)v.Attribute("Name") == variable)?.Element("Value")?.Value;

            Value("ExposeChildrenEvents").ShouldNotBe("false", $"{name}: children that should take clicks must still get them");
            foreach (var container in doc.Root.Elements("Instance").Where(i => (string?)i.Attribute("BaseType") == "Container"))
            {
                var instance = (string)container.Attribute("Name")!;
                Value($"{instance}.HasEvents").ShouldBe("false", $"{name}.{instance} would take the button's clicks");
            }
        }
    }
}
