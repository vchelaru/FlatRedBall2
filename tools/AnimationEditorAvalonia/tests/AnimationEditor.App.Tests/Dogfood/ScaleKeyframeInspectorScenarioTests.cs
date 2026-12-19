using AnimationEditor.Core.Keyframes;
using AnimationEditor.Views.Controls;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// The Scale group of the frame inspector's Transform section (#2314): X/Y fields, the keyframe diamond and curves,
/// and the read-only glided value while the scale keyframe is off.
/// </summary>
public class ScaleKeyframeInspectorScenarioTests
{
    private static async Task<(AnimationEditorHarness Editor, string Path, AnimationChainSave Chain)> OpenPulseAsync()
    {
        AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        AnimationChainSave authored = AnimationEditorHarness.Chain(
            "Pulse", "sheet.png", (0, 0, 16, 16), (16, 0, 16, 16), (32, 0, 16, 16));
        authored.Frames[1].ScaleX = 9;
        authored.Frames[2].ScaleX = 3;
        authored.Frames[0].ScaleInterpolation = "Linear";
        string path = editor.WriteAchx("hero.achx", authored);
        await editor.OpenAsync(path);
        AnimationChainSave pulse = editor.ChainNamed("Pulse");
        editor.Expand(pulse);
        return (editor, path, pulse);
    }

    private static KeyframeControl ScaleRow(AnimationEditorHarness editor) =>
        editor.Control<KeyframeControl>("PropFrameScaleKeyframe");

    [AvaloniaFact]
    public async Task TypingScale_WritesTheFrame_SavesIt_AndUndoes()
    {
        var (editor, path, pulse) = await OpenPulseAsync();
        using (editor)
        {
            editor.ClickRow(pulse.Frames[1]);
            editor.Control<NumericUpDown>("PropFrameScaleX").Value.ShouldBe(9m);
            editor.Control<NumericUpDown>("PropFrameScaleY").Value.ShouldBe(1m);

            editor.TypeNumber("PropFrameScaleY", "0.5");

            pulse.Frames[1].ScaleY.ShouldBe(0.5f);
            pulse.Frames[1].ScaleX.ShouldBe(9f);
            editor.UndoLabels[^1].ShouldBe("Set Scale");
            AnimationEditorHarness.ReadSaved(path).AnimationChains.Single().Frames[1].ScaleY.ShouldBe(0.5f);

            editor.Press(Key.Z, RawInputModifiers.Control);

            pulse.Frames[1].ScaleY.ShouldBe(1f);
        }
    }

    [AvaloniaFact]
    public async Task ScaleDiamondOff_MakesTheFieldsReadOnlyWithTheGlide_AndLeavesOffsetAlone()
    {
        var (editor, _, pulse) = await OpenPulseAsync();
        using (editor)
        {
            editor.ClickRow(pulse.Frames[1]);
            KeyframeControl row = ScaleRow(editor);
            editor.ScrollIntoView(row);

            editor.Click(row.DiamondButton);

            pulse.Frames[1].SkipScaleKeyframe.ShouldBeTrue();
            pulse.Frames[1].SkipOffsetKeyframe.ShouldBeFalse("the groups are independent");
            editor.UndoLabels[^1].ShouldBe("Disable Scale Keyframe");
            NumericUpDown x = editor.Control<NumericUpDown>("PropFrameScaleX");
            x.IsReadOnly.ShouldBeTrue();
            x.Value.ShouldBe(2m, "the Linear glide from 1 to 3 across two frames, at the start of the middle frame");
        }
    }

    [AvaloniaFact]
    public async Task ScaleKeyframes_GetTheirOwnTimelineLane_AndTogglingOneOffDropsItsDiamond()
    {
        var (editor, _, pulse) = await OpenPulseAsync();
        using (editor)
        {
            editor.ClickRow(pulse.Frames[1]);
            KeyframeLaneControl lane = editor.Control<KeyframeLaneControl>("ScaleLane");
            lane.IsVisible.ShouldBeTrue();
            lane.Lane!.KeyframeXs.Count.ShouldBe(3);
            editor.Control<TextBlock>("ScaleLaneLabel").Text.ShouldBe("Scale");
            editor.Control<KeyframeLaneControl>("OffsetLane").IsVisible.ShouldBeFalse("the offsets never differ");

            KeyframeControl row = ScaleRow(editor);
            editor.ScrollIntoView(row);
            editor.Click(row.DiamondButton);

            editor.Control<KeyframeLaneControl>("ScaleLane").Lane!.KeyframeXs.Count.ShouldBe(2);
        }
    }

    [AvaloniaFact]
    public async Task ClickingAScaleCurve_WritesTheScalePair()
    {
        var (editor, _, pulse) = await OpenPulseAsync();
        using (editor)
        {
            editor.ClickRow(pulse.Frames[1]);
            KeyframeControl row = ScaleRow(editor);
            editor.ScrollIntoView(row);

            editor.Click(row.CurveButton(KeyframeCurveChoice.EaseInOut));

            (pulse.Frames[1].ScaleInterpolation, pulse.Frames[1].ScaleEasing).ShouldBe(("Quadratic", "InOut"));
            pulse.Frames[1].OffsetInterpolation.ShouldBeNull();
            editor.UndoLabels[^1].ShouldBe("Set Scale Curve: Ease In-Out");
        }
    }
}
