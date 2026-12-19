using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditorCommon.Tests;

/// <summary>
/// Frame scale keyframes (#2314): ScaleX/ScaleY glide between scale keyframes by the scale curve, independent of the
/// offset group, and snap (the default) holds each frame's own scale.
/// </summary>
public class ScaleKeyframeEvaluatorTests
{
    private static AnimationFrameSave Frame(float scaleX = 1, float scaleY = 1, string? scaleType = null,
        bool skipScale = false, string? offsetType = null, float x = 0)
        => new()
        {
            FrameLength = 1f,
            ScaleX = scaleX,
            ScaleY = scaleY,
            ScaleInterpolation = scaleType,
            SkipScaleKeyframe = skipScale,
            OffsetInterpolation = offsetType,
            RelativeX = x,
        };

    private static AnimationChainSave Chain(bool loop, params AnimationFrameSave[] frames)
    {
        var chain = new AnimationChainSave { Name = "c", Loop = loop };
        chain.Frames.AddRange(frames);
        return chain;
    }

    [Fact]
    public void EvaluateScale_DefaultFrames_ReturnsOwnScaleAtAnyElapsed()
    {
        var chain = Chain(true, Frame(2, 0.5f), Frame(1, 3));

        KeyframeEvaluator.EvaluateScale(chain, 0, 0.9).ShouldBe((2f, 0.5f));
        KeyframeEvaluator.EvaluateScale(chain, 1, 0.9).ShouldBe((1f, 3f));
    }

    [Fact]
    public void EvaluateScale_Linear_ReturnsMidpointAtHalfway()
    {
        var chain = Chain(true, Frame(1, 2, scaleType: "Linear"), Frame(3, 0));

        var (x, y) = KeyframeEvaluator.EvaluateScale(chain, 0, 0.5);

        x.ShouldBe(2f, 0.001f);
        y.ShouldBe(1f, 0.001f);
    }

    [Fact]
    public void EvaluateScale_SkippedFrame_GlideSpansIt()
    {
        var chain = Chain(false, Frame(1, 1, scaleType: "Linear"), Frame(9, 9, skipScale: true), Frame(3, 3));

        KeyframeEvaluator.EvaluateScale(chain, 1, 0).X.ShouldBe(2f, 0.001f);
    }

    [Fact]
    public void EvaluateScale_LoopingLastKeyframe_GlidesBackToFirst()
    {
        var chain = Chain(true, Frame(1), Frame(3, scaleType: "Linear"));

        KeyframeEvaluator.EvaluateScale(chain, 1, 0.5).X.ShouldBe(2f, 0.001f);
    }

    [Fact]
    public void EvaluateScale_IsIndependentOfOffsetCurveAndSkip()
    {
        // The offset glides but the scale snaps, and the reverse.
        var chain = Chain(true, Frame(1, offsetType: "Linear", x: 0), Frame(3, x: 100));
        KeyframeEvaluator.EvaluateScale(chain, 0, 0.5).X.ShouldBe(1f);

        var scaling = Chain(true, Frame(1, scaleType: "Linear", x: 0), Frame(3, x: 100));
        KeyframeEvaluator.EvaluateOffset(scaling, 0, 0.5).X.ShouldBe(0f);
    }

    [Fact]
    public void EvaluateScale_EmptyList_IsOne()
    {
        KeyframeEvaluator.EvaluateScale(Array.Empty<SaveKeyframeFrame>(), true, 0, 0).ShouldBe((1f, 1f));
    }
}
