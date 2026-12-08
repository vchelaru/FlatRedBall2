using System.Linq;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class TokenPickerTests
{
    private const string AchxPath = @"C:\proj\a.achx";
    private const string BossPath = @"C:\proj\Boss.tokens.json";

    private const string BossJson = """
        {
          "Shubby": {
            "$type": "number",
            "Eye": {
              "SpreadRight": { "$value": 24, "$description": "Right side" },
              "SpreadLeft": { "$value": -24 }
            },
            "Body": { "Unit": { "$value": 12 }, "Size": { "$value": "{Shubby.Body.Unit}" } }
          },
          "Fx": { "Flash": { "$type": "number", "$value": 0.2 } }
        }
        """;

    private static (TokenDocument Doc, AnimationFrameSave Frame) Document()
    {
        var frame = new AnimationFrameSave();
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave();
        save.AnimationChains.Add(chain);
        return (new TokenDocument(save, AchxPath), frame);
    }

    private static TokenLibrary Library(params (string Path, string? Json)[] files) =>
        TokenLibrary.FromText(files);

    [Fact]
    public void Build_OneFileUnbound_NoTokenCheckedThenTreeWithoutFileLevel()
    {
        var (doc, _) = Document();

        var menu = TokenPicker.Build(doc, Library((BossPath, BossJson)), current: null);

        menu[0].Kind.ShouldBe(TokenPickerKind.NoToken);
        menu[0].IsChecked.ShouldBeTrue();
        menu.Where(e => e.Kind == TokenPickerKind.Header).ShouldBeEmpty();
        menu.Where(e => e.Kind is TokenPickerKind.Group or TokenPickerKind.Token).Select(e => e.Label).ShouldBe(["Shubby", "Fx/Flash"]);
        menu.Last().Label.ShouldBe("Open Boss.tokens.json in Editor");
        var eye = menu.Single(e => e.Label == "Shubby").Items.Single(e => e.Label == "Eye");
        var right = eye.Items[0];
        (right.Label, right.Value, right.Detail, right.TokenPath).ShouldBe(("SpreadRight", 24, "Right side", "Shubby.Eye.SpreadRight"));
        var size = menu.Single(e => e.Label == "Shubby").Items.Single(e => e.Label == "Body").Items.Single(e => e.Label == "Size");
        (size.Value, size.Detail).ShouldBe((12, "= {Shubby.Body.Unit}"));
    }

    [Fact]
    public void Build_BoundField_ListsUsedMostUsedFirstAndChecksTheBinding()
    {
        var (doc, frame) = Document();
        var second = new AnimationFrameSave();
        doc.Save.AnimationChains[0].Frames.Add(second);
        TokenBindings.Bind(doc, frame, "RelativeX", BossPath, "Shubby.Eye.SpreadRight");
        TokenBindings.Bind(doc, frame, "RelativeY", BossPath, "Fx.Flash");
        TokenBindings.Bind(doc, second, "RelativeY", BossPath, "Fx.Flash");

        var menu = TokenPicker.Build(doc, Library((BossPath, BossJson)), TokenBindings.Find(frame, "RelativeX"));

        menu[0].IsChecked.ShouldBeFalse();
        int header = menu.ToList().FindIndex(e => e.Kind == TokenPickerKind.Header);
        menu[header].Label.ShouldBe("Used in this file");
        menu[header + 1].Label.ShouldBe("Flash");
        menu[header + 2].Label.ShouldBe("SpreadRight");
        (menu[header + 2].Detail, menu[header + 2].IsChecked).ShouldBe(("Shubby/Eye", true));
    }

    [Fact]
    public void Build_TwoFiles_OneSubmenuPerFileNamedByAlias()
    {
        var (doc, _) = Document();

        var menu = TokenPicker.Build(doc, Library((BossPath, BossJson), (@"C:\proj\Ui.tokens.json", """{ "Gap": { "$type": "number", "$value": 4 } }""")), null);

        var files = menu.Where(e => e.Kind == TokenPickerKind.Group).ToList();
        files.Select(f => (f.Label, f.Detail)).ShouldBe([("Boss", "Boss.tokens.json"), ("Ui", "Ui.tokens.json")]);
        files[1].Items.Select(e => e.Kind).ShouldBe([TokenPickerKind.Token, TokenPickerKind.Separator, TokenPickerKind.OpenFile]);
    }

    [Fact]
    public void Build_MalformedFile_ListedWithOnlyOpenInEditor()
    {
        var (doc, _) = Document();

        var menu = TokenPicker.Build(doc, Library((BossPath, BossJson), (@"C:\proj\Ui.tokens.json", """{ "Gap": """)), null);

        menu.Single(e => e.Label == "Ui").Items.Select(e => e.Kind).ShouldBe([TokenPickerKind.Separator, TokenPickerKind.OpenFile]);
    }
}
