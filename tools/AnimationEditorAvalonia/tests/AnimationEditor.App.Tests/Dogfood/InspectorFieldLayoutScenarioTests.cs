using System.Text.RegularExpressions;
using AnimationEditor.Views.Controls;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// Every field group in the .achx Inspector is laid out the same way: a sub-heading, the group's keyframe row if it
/// has one, then one wrapping row of short-label cells (a single value uses a 78-wide label column instead), and its
/// fields are named <c>Prop{Owner}{Group}{Axis}</c>.
/// </summary>
public class InspectorFieldLayoutScenarioTests
{
    private const double SingleValueLabelWidth = 78;
    private const double ShortLabelWidth = 14;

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

    /// <summary>
    /// The group's fields sit side by side in one wrapping row, under <paramref name="heading"/> (the nearest heading
    /// above them), with the group's keyframe row, if any, between the two.
    /// </summary>
    private static void AssertGroup(AnimationEditorHarness editor, string owner, string group, string heading, params string[] axes)
    {
        var fields = axes.Select(a => editor.Control<NumericUpDown>($"Prop{owner}{group}{a}")).ToList();
        WrapPanel row = fields[0].FindAncestorOfType<WrapPanel>()!;
        row.ShouldNotBeNull($"{owner} {group}: fields sit in a wrapping row");
        foreach (var field in fields)
            field.FindAncestorOfType<WrapPanel>().ShouldBeSameAs(row, $"{owner} {group}: one row for the whole group");
        editor.PointIn(fields[0], 0, 0).Y.ShouldBe(editor.PointIn(fields[1], 0, 0).Y, $"{owner} {group}: side by side");

        var siblings = ((Panel)row.Parent!).Children.ToList();
        int rowIndex = siblings.IndexOf(row);
        int headingIndex = siblings.FindLastIndex(rowIndex, c => HeadingOf(c) is not null);
        headingIndex.ShouldBeGreaterThanOrEqualTo(0, $"{owner} {group}: a heading above the row");
        HeadingOf(siblings[headingIndex])!.Text.ShouldBe(heading, $"{owner} {group}: heading above the row");

        string keyframeName = $"Prop{owner}{group}Keyframe";
        var keyframe = siblings.OfType<KeyframeControl>().SingleOrDefault(k => k.Name == keyframeName);
        if (keyframe is not null)
            siblings.IndexOf(keyframe).ShouldBeInRange(headingIndex + 1, rowIndex - 1, $"{owner} {group}: keyframe row between heading and fields");
    }

    // A heading is a SemiBold TextBlock, or a header row that starts with one (COLOR carries an info badge).
    private static TextBlock? HeadingOf(Control control) => control switch
    {
        TextBlock { FontWeight: FontWeight.SemiBold } text => text,
        StackPanel { Orientation: Avalonia.Layout.Orientation.Horizontal } header
            when header.Children.FirstOrDefault() is TextBlock { FontWeight: FontWeight.SemiBold } text => text,
        _ => null,
    };

    [AvaloniaFact]
    public async Task FieldGroups_FrameAndEveryShapePanel_ShareOneLayout()
    {
        var (editor, frame, rect, circle, polygon) = await OpenAsync();
        using (editor)
        {
            editor.ClickRow(frame);
            AssertGroup(editor, "Frame", "Position", "Position", "X", "Y");
            AssertGroup(editor, "Frame", "Size", "Size", "W", "H");
            AssertGroup(editor, "Frame", "Offset", "Offset", "X", "Y");
            AssertGroup(editor, "Frame", "Color", "COLOR", "R", "G", "B", "A");

            editor.ClickRow(rect);
            AssertGroup(editor, "Rect", "Offset", "Offset", "X", "Y");
            AssertGroup(editor, "Rect", "Size", "Size", "X", "Y");

            editor.ClickRow(circle);
            AssertGroup(editor, "Circle", "Offset", "Offset", "X", "Y");

            editor.ClickRow(polygon);
            AssertGroup(editor, "Polygon", "Offset", "Offset", "X", "Y");

            editor.ClickRow(rect, RawInputModifiers.Control);
            AssertGroup(editor, "Shapes", "Offset", "Offset", "X", "Y");
        }
    }

    /// <summary>
    /// Sweeps every number field written in the .achx Inspector's XAML, so a field added later in another layout
    /// fails here: it must be a short-label cell of a wrapping row, or a single value in a 78-wide label row, and be
    /// named <c>Prop{Owner}{Group}{Axis}</c> (no axis for a single value).
    /// </summary>
    [AvaloniaFact]
    public void EveryInspectorNumberField_UsesTheSharedLayoutAndNaming()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        var inspector = editor.Control<ScrollViewer>("AchxInspector");
        var fields = inspector.GetLogicalDescendants().OfType<NumericUpDown>().ToList();
        fields.Count.ShouldBeGreaterThan(10);
        var name = new Regex("^Prop(Chain|Frame|Shapes|Rect|Circle|Polygon)[A-Z][a-zA-Z]*$");
        foreach (var field in fields)
        {
            name.IsMatch(field.Name ?? "").ShouldBeTrue($"{field.Name}: named Prop{{Owner}}{{Group}}{{Axis}}");
            var cell = field.Parent.ShouldBeOfType<Grid>($"{field.Name}: sits in a label grid");
            var label = cell.Children.OfType<TextBlock>().Single(t => Grid.GetColumn(t) == 0);
            double labelWidth = cell.ColumnDefinitions[0].Width.Value;
            if (cell.Parent is WrapPanel)
            {
                labelWidth.ShouldBe(ShortLabelWidth, $"{field.Name}: short-label cell");
                label.Text!.Length.ShouldBeLessThanOrEqualTo(1, $"{field.Name}: short label");
            }
            else
            {
                labelWidth.ShouldBe(SingleValueLabelWidth, $"{field.Name}: a single value uses the 78 label column");
            }
        }
    }

    [AvaloniaFact]
    public void EveryInspectorLabelRow_UsesThe78LabelColumn()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        var inspector = editor.Control<ScrollViewer>("AchxInspector");
        var rows = inspector.GetLogicalDescendants().OfType<Grid>()
            .Where(g => g.Parent is not WrapPanel && g.ColumnDefinitions.Count >= 2
                        && g.Children.OfType<TextBlock>().Any(t => Grid.GetColumn(t) == 0))
            .ToList();
        rows.Count.ShouldBeGreaterThan(3);
        foreach (var row in rows)
        {
            var label = row.Children.OfType<TextBlock>().First(t => Grid.GetColumn(t) == 0);
            var width = row.ColumnDefinitions[0].Width;
            (width.IsAbsolute && width.Value == SingleValueLabelWidth).ShouldBeTrue($"'{label.Text}' row: 78 label column");
        }
    }

    /// <summary>
    /// Every number field a design token can set has its token button in the last column of its own cell (#2255). The
    /// region fields are stored as edges, not as the X / Y / W / H the Inspector shows, and a tileset's owner tile is
    /// not frame or shape data, so those have none.
    /// </summary>
    [AvaloniaFact]
    public void EveryInspectorNumberField_HasATokenButtonInItsCell()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        var withoutTokens = new[] { "PropChainPlacedTile", "PropFramePositionX", "PropFramePositionY", "PropFrameSizeW", "PropFrameSizeH" };
        var inspector = editor.Control<ScrollViewer>("AchxInspector");
        var fields = inspector.GetLogicalDescendants().OfType<Control>()
            .Where(c => c is NumericUpDown or FlankerNumericField && c.Name is { } name && !withoutTokens.Contains(name)).ToList();
        fields.Count.ShouldBeGreaterThan(10);
        foreach (var field in fields)
        {
            var cell = field.Parent.ShouldBeOfType<Grid>($"{field.Name}: sits in a label grid");
            var button = cell.Children.OfType<AnimationEditor.App.Controls.TokenFieldButton>().SingleOrDefault();
            button.ShouldNotBeNull($"{field.Name}: has a token button");
            Grid.GetColumn(button).ShouldBe(cell.ColumnDefinitions.Count - 1, $"{field.Name}: token button in the last column");
        }
    }
}
