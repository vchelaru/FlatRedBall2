using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// Pointer moves over the preview only ask "is a sprite under the pointer" for the move cursor. Building
/// the full drag scope (every keyframe frame and shape of every selected animation) on each move made
/// the editor's frame rate collapse while several shape-heavy animations played together.
/// </summary>
public class PreviewHoverCostScenarioTests
{
    [AvaloniaFact]
    public async Task HoverOverPlayingSprites_ShowsTheMoveCursor_WithoutBuildingADragScope()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        AnimationChainSave a = AnimationEditorHarness.Chain("A", "sheet.png", (0, 0, 16, 16), (16, 0, 16, 16));
        AnimationChainSave b = AnimationEditorHarness.Chain("B", "sheet.png", (0, 0, 16, 16), (16, 0, 16, 16));
        foreach (AnimationFrameSave frame in a.Frames.Concat(b.Frames))
        {
            // Raised so the sprites clear the group timeline docked over the preview's lower half.
            frame.RelativeY = 40;
            frame.ShapesSave = new ShapesSave();
            frame.ShapesSave.Add(new CircleSave { Name = "Hurt", Radius = 4 });
        }
        string path = editor.WriteAchx("hero.achx", a, b);
        await editor.OpenAsync(path);
        editor.ClickRow(editor.ChainNamed("A"));
        editor.ClickRow(editor.ChainNamed("B"), RawInputModifiers.Control);
        editor.Preview.IsGroupPreviewActive.ShouldBeTrue();
        Point sprite = editor.PreviewPointAt(0, 40);
        int buildsBefore = editor.Preview.DragScopeBuildCount;

        for (int i = 0; i < 5; i++)
        {
            editor.Hover(new Point(sprite.X + i, sprite.Y));
        }

        editor.Preview.DragScopeBuildCount.ShouldBe(buildsBefore);
        Point local = editor.Window.TranslatePoint(sprite, editor.Preview)!.Value;
        editor.Preview.GetHoverCursorTypeForTest((float)local.X, (float)local.Y).ShouldBe(StandardCursorType.SizeAll);
    }
}
