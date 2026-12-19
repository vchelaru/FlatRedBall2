using AnimationEditor.Core.Export;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests;

public class ExportTimelinePlannerTests
{
    private static AnimationChainSave Chain(string name, bool loop, params (float length, float x)[] frames)
    {
        var chain = new AnimationChainSave { Name = name, Loop = loop };
        foreach (var (length, x) in frames)
            chain.Frames.Add(new AnimationFrameSave { FrameLength = length, RelativeX = x });
        return chain;
    }

    // Stored on the first frame so its offset glides to the next frame's.
    private static AnimationChainSave Linear(AnimationChainSave chain)
    {
        chain.Frames[0].OffsetInterpolation = "Linear";
        return chain;
    }

    // GIF-style ticks: centiseconds, 2cs minimum.
    private static IReadOnlyList<ExportTimelineFrame> PlanGif(int frameRate, params ExportSourceChain[] sources) =>
        ExportTimelinePlanner.Plan(sources, frameRate, ticksPerSecond: 100, minTicks: 2);

    [Fact]
    public void Plan_SnappedChain_MergesIdenticalSteps_IntoOneLongFramePerAnimationFrame()
    {
        var walk = Chain("Walk", loop: true, (0.1f, 0f), (0.1f, 4f));

        var timeline = PlanGif(50, new ExportSourceChain(walk, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline.Select(f => f.DelayTicks).ShouldBe(new[] { 10, 10 });
        timeline.Select(f => f.Layers[0].OffsetX).ShouldBe(new[] { 0f, 4f });
    }

    [Fact]
    public void Plan_StoredLinearCurve_GlidesTheOffsetAcrossEachFrame()
    {
        // 0.1s at 50fps is 5 steps from x=0 toward x=10: 0, 2, 4, 6, 8.
        var slide = Linear(Chain("Slide", loop: false, (0.1f, 0f), (0.1f, 10f)));

        var timeline = PlanGif(50, new ExportSourceChain(slide, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline.Take(5).Select(f => MathF.Round(f.Layers[0].OffsetX, 3)).ShouldBe(new[] { 0f, 2f, 4f, 6f, 8f });
        timeline[5].Layers[0].OffsetX.ShouldBe(10f, tolerance: 1e-3f);
    }

    [Fact]
    public void Plan_ShorterLoopingChain_CyclesUntilTheLongestChainEnds()
    {
        var longClip = Chain("Long", loop: false, (0.2f, 0f), (0.2f, 0f));
        var blink = Chain("Blink", loop: true, (0.1f, 1f), (0.1f, 2f));

        var timeline = PlanGif(50, new ExportSourceChain(longClip, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds), new ExportSourceChain(blink, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline.Select(f => f.Layers[1].OffsetX).ShouldBe(new[] { 1f, 2f, 1f, 2f });
        timeline.Sum(f => f.DelayTicks).ShouldBe(40);
    }

    [Fact]
    public void Plan_ShorterNonLoopingChain_HoldsItsLastFrame()
    {
        var longClip = Chain("Long", loop: false, (0.2f, 0f), (0.2f, 0f));
        var once = Chain("Once", loop: false, (0.1f, 1f), (0.1f, 2f));

        var timeline = PlanGif(50, new ExportSourceChain(longClip, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds), new ExportSourceChain(once, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        // Three timeline frames: the long clip changes frame at 0.2s while "Once" sits on its last frame.
        timeline.Select(f => f.Layers[1].OffsetX).ShouldBe(new[] { 1f, 2f, 2f });
        timeline.Sum(f => f.DelayTicks).ShouldBe(40);
    }

    [Fact]
    public void Plan_KeepsLayersInSelectionOrder_BackToFront()
    {
        var back = Chain("Back", loop: true, (0.1f, 0f));
        var front = Chain("Front", loop: true, (0.1f, 0f));

        var timeline = PlanGif(50, new ExportSourceChain(back, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds), new ExportSourceChain(front, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline[0].Layers.Select(l => l.Chain.Name).ShouldBe(new[] { "Back", "Front" });
    }

    [Fact]
    public void Plan_ChainsWithoutFrames_ProduceNoTimeline()
    {
        var empty = new AnimationChainSave { Name = "Empty" };

        PlanGif(50, new ExportSourceChain(empty, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds)).ShouldBeEmpty();
    }

    [Fact]
    public void Plan_MillisecondTicksAt60Fps_SamplesEverySixtiethOfASecond()
    {
        // 0.1s eased from x=0 to x=6 at 60fps is 6 steps of 1 each; delays total exactly 200ms over both frames.
        var slide = Linear(Chain("Slide", loop: false, (0.1f, 0f), (0.1f, 6f)));

        var timeline = ExportTimelinePlanner.Plan(
            new[] { new ExportSourceChain(slide, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds) }, frameRate: 60, ticksPerSecond: 1000, minTicks: 10);

        timeline.Take(6).Select(f => MathF.Round(f.Layers[0].OffsetX, 3)).ShouldBe(new[] { 0f, 1f, 2f, 3f, 4f, 5f });
        timeline.Sum(f => f.DelayTicks).ShouldBe(200);
        timeline.ShouldAllBe(f => f.DelayTicks >= 10);
    }

    [Fact]
    public void Plan_StoredColorCurve_GlidesTheLayerColor_AndKeepsStepsApart()
    {
        var fade = Chain("Fade", loop: false, (0.1f, 0f), (0.1f, 0f));
        fade.Frames[0].Alpha = 0;
        fade.Frames[1].Alpha = 200;
        fade.Frames[0].ColorInterpolation = "Linear";

        var timeline = PlanGif(50, new ExportSourceChain(fade, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline.Take(5).Select(f => f.Layers[0].Color.Alpha).ShouldBe(new int?[] { 0, 40, 80, 120, 160 });
        timeline.Select(f => f.Layers[0].Frame).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public void Plan_SnapColor_StillMergesIdenticalSteps()
    {
        var steady = Chain("Steady", loop: true, (0.1f, 0f), (0.1f, 0f));
        steady.Frames[0].Alpha = 10;
        steady.Frames[1].Alpha = 20;

        var timeline = PlanGif(50, new ExportSourceChain(steady, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline.Select(f => f.DelayTicks).ShouldBe(new[] { 10, 10 });
        timeline.Select(f => f.Layers[0].Color.Alpha).ShouldBe(new int?[] { 10, 20 });
    }

    [Fact]
    public void Plan_StoredLinearScaleCurve_GlidesTheScaleAcrossEachFrame()
    {
        // 0.1s at 50fps is 5 steps from scale 1 toward 2: 1, 1.2, 1.4, 1.6, 1.8, then 2.
        var pulse = Chain("Pulse", loop: false, (0.1f, 0f), (0.1f, 0f));
        pulse.Frames[0].ScaleInterpolation = "Linear";
        pulse.Frames[1].ScaleX = 2;
        pulse.Frames[1].ScaleY = 2;

        var timeline = PlanGif(50, new ExportSourceChain(pulse, AnimationEditor.Core.Utilities.FrameLengthUnit.Seconds));

        timeline.Take(5).Select(f => MathF.Round(f.Layers[0].ScaleX, 3)).ShouldBe(new[] { 1f, 1.2f, 1.4f, 1.6f, 1.8f });
        timeline[5].Layers[0].ScaleY.ShouldBe(2f, tolerance: 1e-3f);
    }

    [Fact]
    public void Plan_FromLayersAt_ALayerJoiningIsANewFrame_EvenWhenTheOthersAreUnchanged()
    {
        var walk = Chain("Walk", loop: true, (1f, 0f));
        var big = Chain("Big", loop: true, (1f, 0f));
        var walkLayer = new ExportLayer(walk, walk.Frames[0], 0, 0, default);
        var bigLayer = new ExportLayer(big, big.Frames[0], 0, 0, default);

        var timeline = ExportTimelinePlanner.Plan(0.2, t => t < 0.1 ? [walkLayer] : [walkLayer, bigLayer], 50, 100, 2);

        timeline.Select(f => f.Layers.Count).ShouldBe(new[] { 1, 2 });
        timeline.Select(f => f.DelayTicks).ShouldBe(new[] { 10, 10 });
    }
}
