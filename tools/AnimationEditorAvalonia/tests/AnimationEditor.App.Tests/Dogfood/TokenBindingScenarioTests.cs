using AnimationEditor.Core.Tokens;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// Design tokens in the Inspector and the preview (#2255): bind a field through its token menu, see it locked with a
/// "Set by" caption, unbind keeping the number, a broken reference, the re-bake notice, and canvas drags that move only
/// the unbound axes.
/// </summary>
public class TokenBindingScenarioTests
{
    private const string BossTokens = """
        {
          "Shubby": {
            "$type": "number",
            "Eye": {
              "SpreadRight": { "$value": 24, "$description": "Star offset, right side" },
              "SpreadLeft": { "$value": -24 }
            },
            "Body": { "Unit": { "$value": 12 } }
          }
        }
        """;

    // hero.achx beside Boss.tokens.json: one Walk frame at offset (7, 3) with a rectangle, plus whatever setup adds.
    private static async Task<(AnimationEditorHarness Editor, string Path)> OpenAsync(Action<AnimationChainListSave>? setup = null)
    {
        var editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        File.WriteAllText(Path.Combine(editor.ProjectFolder, "Boss.tokens.json"), BossTokens);
        var walk = AnimationEditorHarness.Chain("Walk", "sheet.png", (0, 0, 16, 16));
        var frame = walk.Frames[0];
        (frame.RelativeX, frame.RelativeY) = (7, 3);
        frame.ShapesSave = new ShapesSave();
        frame.ShapesSave.Add(new AARectSave { Name = "Hit", X = 30, Y = 20, ScaleX = 6, ScaleY = 6 });
        var list = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        list.AnimationChains.Add(walk);
        setup?.Invoke(list);
        string path = Path.Combine(editor.ProjectFolder, "hero.achx");
        list.Save(path);
        await editor.OpenAsync(path);
        editor.Expand(editor.ChainNamed("Walk"));
        return (editor, path);
    }

    private static void BindOffsetX(AnimationChainListSave list, string token, float baked)
    {
        list.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
        var frame = list.AnimationChains[0].Frames[0];
        frame.RelativeX = baked;
        frame.TokenReferences.Add($"RelativeX = {{Boss:{token}}}");
    }

    [AvaloniaFact]
    public async Task TokenMenu_PickAToken_BindsTheFieldReadOnlyWithACaption()
    {
        var (editor, path) = await OpenAsync();
        using var _ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];
        editor.ClickRow(frame);

        editor.PickTokenMenuItem("PropFrameOffsetX", "Shubby", "Eye", "SpreadRight");

        frame.RelativeX.ShouldBe(24);
        var box = editor.Control<NumericUpDown>("PropFrameOffsetX");
        (box.Value, box.IsReadOnly).ShouldBe((24m, true));
        editor.Control<NumericUpDown>("PropFrameOffsetY").IsReadOnly.ShouldBeFalse();
        editor.Window.TokenCaptionText(box).ShouldBe("X  Set by {Boss:Shubby.Eye.SpreadRight}");
        editor.TokenButton("PropFrameOffsetX").Status.ShouldBe(TokenFieldStatus.Bound);
        editor.UndoLabels.ShouldBe(["Bind Token"]);
        var saved = AnimationEditorHarness.ReadSaved(path);
        saved.AnimationChains[0].Frames[0].TokenReferences.ShouldBe(["RelativeX = {Boss:Shubby.Eye.SpreadRight}"]);
        saved.TokenFiles.Single().Alias.ShouldBe("Boss");
    }

    [AvaloniaFact]
    public async Task TokenMenu_BoundField_ListsNoTokenCheckedOffAndTheUsedSection()
    {
        var (editor, _) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 24));
        using var __ = editor;
        editor.ClickRow(editor.ChainNamed("Walk").Frames[0]);

        var labels = editor.TokenMenuLabels("PropFrameOffsetY");

        labels.ShouldBe(["No token", "---", "Used in this file", "SpreadRight", "---", "Shubby", "---", "Open Boss.tokens.json in Editor"]);
    }

    [AvaloniaFact]
    public async Task TokenMenu_NoToken_UnbindsAndKeepsTheBakedNumber()
    {
        var (editor, path) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 24));
        using var _ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];
        editor.ClickRow(frame);

        editor.PickTokenMenuItem("PropFrameOffsetX", "No token");

        frame.RelativeX.ShouldBe(24);
        var box = editor.Control<NumericUpDown>("PropFrameOffsetX");
        box.IsReadOnly.ShouldBeFalse();
        editor.Window.TokenCaptionText(box).ShouldBe("");
        var saved = AnimationEditorHarness.ReadSaved(path);
        saved.AnimationChains[0].Frames[0].TokenReferences.ShouldBeEmpty();
        saved.TokenFiles.ShouldBeEmpty();
        editor.TypeNumber("PropFrameOffsetX", "5");
        frame.RelativeX.ShouldBe(5);
    }

    [AvaloniaFact]
    public async Task MissingToken_ShowsBrokenAndKeepsTheLastValue()
    {
        var (editor, _) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.Gone", 9));
        using var __ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];
        editor.ClickRow(frame);

        var box = editor.Control<NumericUpDown>("PropFrameOffsetX");
        (frame.RelativeX, box.Value, box.IsReadOnly).ShouldBe((9f, 9m, true));
        editor.Window.TokenCaptionText(box).ShouldBe("X  Missing {Boss:Shubby.Eye.Gone}");
        editor.TokenButton("PropFrameOffsetX").Status.ShouldBe(TokenFieldStatus.Broken);
    }

    [AvaloniaFact]
    public async Task Open_TokenDisagreesWithTheBakedValue_RebakesAndListsTheChange()
    {
        var (editor, _) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 10));
        using var __ = editor;

        editor.ChainNamed("Walk").Frames[0].RelativeX.ShouldBe(24);
        editor.InfoText.ShouldBe("Token value updated:\nWalk, frame 1: Offset X 10 → 24");
    }

    [AvaloniaFact]
    public async Task TokenFileEditedOnDisk_RebakesAndListsTheChange()
    {
        var (editor, _) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 24));
        using var __ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];

        File.WriteAllText(Path.Combine(editor.ProjectFolder, "Boss.tokens.json"), BossTokens.Replace("24", "30"));

        (await editor.WaitUntilAsync(() => frame.RelativeX == 30, TimeSpan.FromSeconds(10))).ShouldBeTrue("the token file change re-bakes");
        editor.InfoText.ShouldBe("Token value updated:\nWalk, frame 1: Offset X 24 → 30");
    }

    [AvaloniaFact]
    public async Task TokenMenu_OpenInEditor_OpensTheTokenFile()
    {
        var (editor, _) = await OpenAsync();
        using var __ = editor;
        editor.ClickRow(editor.ChainNamed("Walk").Frames[0]);
        var opened = new List<string>();
        editor.Window.OpenInDefaultApp = file => { opened.Add(file); return null; };

        editor.PickTokenMenuItem("PropFrameOffsetX", "Open Boss.tokens.json in Editor");

        opened.ShouldHaveSingleItem().ShouldEndWith("Boss.tokens.json");
    }

    [AvaloniaFact]
    public async Task PreviewDrag_OffsetXBound_MovesTheFrameVerticallyOnly()
    {
        var (editor, _) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 24));
        using var __ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];
        editor.ClickRow(frame);
        Point onSprite = editor.PreviewPointAt(24, 3) - editor.PointIn(editor.Preview, 0, 0);
        editor.Preview.GetHoverCursorTypeForTest((float)onSprite.X, (float)onSprite.Y).ShouldBe(Avalonia.Input.StandardCursorType.SizeNorthSouth);

        editor.Drag(editor.PreviewPointAt(24, 3), editor.PreviewPointAt(34, 9));

        (frame.RelativeX, frame.RelativeY).ShouldBe((24f, 9f));
    }

    [AvaloniaFact]
    public async Task PreviewDrag_RectXAndYBound_DoesNotMoveIt()
    {
        var (editor, _) = await OpenAsync(list =>
        {
            list.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
            var rect = list.AnimationChains[0].Frames[0].ShapesSave!.AARectSaves.First();
            (rect.X, rect.Y) = (12, 12);
            rect.TokenReferences.AddRange(["X = {Boss:Shubby.Body.Unit}", "Y = {Boss:Shubby.Body.Unit}"]);
        });
        using var __ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];
        editor.Expand(frame);
        var rect = frame.ShapesSave!.AARectSaves.First();
        editor.ClickRow(rect);

        editor.Drag(editor.PreviewPointAt(12, 12), editor.PreviewPointAt(20, 4));

        (rect.X, rect.Y).ShouldBe((12f, 12f));
        editor.UndoLabels.ShouldBeEmpty();
    }

    [AvaloniaFact]
    public async Task PreviewResize_RectScaleXBound_RightHandleIsHiddenAndTopHandleStillResizes()
    {
        var (editor, _) = await OpenAsync(list =>
        {
            list.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
            var rect = list.AnimationChains[0].Frames[0].ShapesSave!.AARectSaves.First();
            rect.ScaleX = 12;
            rect.TokenReferences.Add("ScaleX = {Boss:Shubby.Body.Unit}");
        });
        using var __ = editor;
        var frame = editor.ChainNamed("Walk").Frames[0];
        editor.Expand(frame);
        var rect = frame.ShapesSave!.AARectSaves.First();
        editor.ClickRow(rect);
        editor.Control<NumericUpDown>("PropRectSizeX").IsReadOnly.ShouldBeTrue();
        editor.Window.TokenCaptionText(editor.Control<NumericUpDown>("PropRectSizeX")).ShouldBe("Scale X  Set by {Boss:Shubby.Body.Unit}");

        // Where the right handle would be: past the 5 px grab margin of the right edge (x = 30 + 12), inside the handle square.
        Point right = editor.PreviewPointAt(42, 20);
        editor.Drag(new Point(right.X + 8, right.Y), new Point(right.X + 45, right.Y));
        (rect.X, rect.ScaleX).ShouldBe((30f, 12f));

        // The top handle sits 5 px above the top edge, y = 20 + 6.
        Point top = editor.PreviewPointAt(30, 26);
        editor.Drag(new Point(top.X, top.Y - 5), new Point(top.X, top.Y - 45));
        rect.ScaleX.ShouldBe(12f);
        rect.ScaleY.ShouldBeGreaterThan(6f);
    }

    private static void CopyFirstFrame(AnimationEditorHarness editor)
    {
        editor.ClickRow(editor.ChainNamed("Walk").Frames[0]);
        editor.Press(Avalonia.Input.Key.C, Avalonia.Input.RawInputModifiers.Control);
        editor.Wait(TimeSpan.FromMilliseconds(100));
    }

    private static void PasteOn(AnimationEditorHarness editor, AnimationChainSave chain)
    {
        editor.ClickRow(chain);
        editor.Press(Avalonia.Input.Key.V, Avalonia.Input.RawInputModifiers.Control);
        editor.Wait(TimeSpan.FromMilliseconds(100));
    }

    [AvaloniaFact]
    public async Task Paste_BoundFrameIntoAnotherTab_BringsTheTokenFile()
    {
        var (editor, _) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 24));
        using var _ = editor;
        CopyFirstFrame(editor);
        string other = Path.Combine(editor.ProjectFolder, "Sub", "other.achx");
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        var list = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        list.AnimationChains.Add(new AnimationChainSave { Name = "Run" });
        list.Save(other);
        await editor.OpenAsync(other);

        PasteOn(editor, editor.ChainNamed("Run"));

        var pasted = editor.ChainNamed("Run").Frames.ShouldHaveSingleItem();
        editor.ClickRow(pasted);
        editor.TokenButton("PropFrameOffsetX").Status.ShouldBe(TokenFieldStatus.Bound);
        var saved = AnimationEditorHarness.ReadSaved(other);
        saved.TokenFiles.Select(f => (f.Alias, f.Path)).ShouldBe([("Boss", "../Boss.tokens.json")]);
        saved.AnimationChains[0].Frames[0].TokenReferences.ShouldBe(["RelativeX = {Boss:Shubby.Eye.SpreadRight}"]);
    }

    [AvaloniaFact]
    public async Task Paste_BoundFrameIntoItsOwnFile_KeepsTheOneTokenFile()
    {
        var (editor, path) = await OpenAsync(list => BindOffsetX(list, "Shubby.Eye.SpreadRight", 24));
        using var _ = editor;
        CopyFirstFrame(editor);

        PasteOn(editor, editor.ChainNamed("Walk"));

        var saved = AnimationEditorHarness.ReadSaved(path);
        saved.TokenFiles.Select(f => (f.Alias, f.Path)).ShouldBe([("Boss", "Boss.tokens.json")]);
        saved.AnimationChains[0].Frames.Select(f => f.TokenReferences.Single())
            .ShouldBe(["RelativeX = {Boss:Shubby.Eye.SpreadRight}", "RelativeX = {Boss:Shubby.Eye.SpreadRight}"]);
    }
}
