using AnimationEditor.Views.Controls;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// A frame's offset (in TRANSFORM) and every shape panel's offset are laid out the same way: an "Offset"
/// sub-heading, the keyframe row, then X and Y side by side in one wrapping row with short labels.
/// </summary>
public class OffsetFieldsParityScenarioTests
{
    private static async Task<(AnimationEditorHarness Editor, AnimationFrameSave Frame, AARectSave Rect, CircleSave Circle, PolygonSave Polygon)> OpenAsync()
    {
        AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        AnimationChainSave authored = AnimationEditorHarness.Chain("Walk", "sheet.png", (0, 0, 16, 16));
        authored.Frames[0].ShapesSave = new ShapesSave();
        authored.Frames[0].ShapesSave!.Add(new AARectSave { Name = "Box", ScaleX = 4, ScaleY = 4 });
        authored.Frames[0].ShapesSave!.Add(new CircleSave { Name = "Ring", Radius = 4 });
        authored.Frames[0].ShapesSave!.Add(new PolygonSave
        {
            Name = "Tri",
            Points = { new Vector2Save { X = 0, Y = 0 }, new Vector2Save { X = 4, Y = 0 }, new Vector2Save { X = 0, Y = 4 } },
        });
        string path = editor.WriteAchx("hero.achx", authored);
        await editor.OpenAsync(path);
        AnimationChainSave walk = editor.ChainNamed("Walk");
        editor.Expand(walk);
        AnimationFrameSave frame = walk.Frames[0];
        editor.Expand(frame);
        ShapesSave shapes = frame.ShapesSave!;
        return (editor, frame, shapes.AARectSaves.Single(), shapes.CircleSaves.Single(), shapes.PolygonSaves.Single());
    }

    private static void AssertOffsetLayout(AnimationEditorHarness editor, string owner)
    {
        var x = editor.Control<NumericUpDown>($"Prop{owner}OffsetX");
        var y = editor.Control<NumericUpDown>($"Prop{owner}OffsetY");
        var keyframe = editor.Control<KeyframeControl>($"Prop{owner}OffsetKeyframe");

        WrapPanel row = x.FindAncestorOfType<WrapPanel>()!;
        row.ShouldNotBeNull($"{owner}: X sits in a wrapping row");
        y.FindAncestorOfType<WrapPanel>().ShouldBeSameAs(row, $"{owner}: X and Y share one row");
        editor.PointIn(x, 0, 0).Y.ShouldBe(editor.PointIn(y, 0, 0).Y, $"{owner}: X and Y side by side");

        var group = (Panel)keyframe.Parent!;
        int keyframeIndex = group.Children.IndexOf(keyframe);
        (group.Children[keyframeIndex - 1] as TextBlock)?.Text.ShouldBe("Offset", $"{owner}: Offset sub-heading above the keyframe row");
        group.Children[keyframeIndex + 1].ShouldBeSameAs(row, $"{owner}: X/Y row right below the keyframe row");
    }

    [AvaloniaFact]
    public async Task OffsetFields_FrameAndEveryShapePanel_ShareOneLayout()
    {
        var (editor, frame, rect, circle, polygon) = await OpenAsync();
        using (editor)
        {
            editor.ClickRow(frame);
            AssertOffsetLayout(editor, "Frame");

            editor.ClickRow(rect);
            AssertOffsetLayout(editor, "Rect");

            editor.ClickRow(circle);
            AssertOffsetLayout(editor, "Circle");

            editor.ClickRow(polygon);
            AssertOffsetLayout(editor, "Polygon");

            editor.ClickRow(rect, RawInputModifiers.Control);
            AssertOffsetLayout(editor, "Shapes");
        }
    }
}
