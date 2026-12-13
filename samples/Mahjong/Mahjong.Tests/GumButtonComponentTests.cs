using System.Xml.Linq;
using Shouldly;

namespace Mahjong.Tests;

public class GumButtonComponentTests
{
    // Gum gives the cursor to the deepest child with HasEvents (containers default to true), so a child
    // container such as IconArt takes hover, push and click away from the Button unless the root stops it.
    [Fact]
    public void ButtonComponents_RootDoesNotExposeChildrenEvents()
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
            var expose = defaultState.Elements("Variable").SingleOrDefault(v => (string?)v.Attribute("Name") == "ExposeChildrenEvents");
            expose.ShouldNotBeNull($"{name} must set ExposeChildrenEvents=false");
            expose.Element("Value")!.Value.ShouldBe("false", name);
        }
    }
}
