using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Keyframes;

/// <summary>The offset, resolved color and scale (around the frame's center) to display at one instant of a chain's playback.</summary>
public readonly record struct KeyframeSample(float OffsetX, float OffsetY, ResolvedFrameColor Color, float ScaleX = 1f, float ScaleY = 1f)
{
    public FrameScale Scale => new(ScaleX, ScaleY);
}

/// <summary>
/// Samples a chain the way the runtime plays it: the curves stored on each frame glide offset and
/// color between keyframes (#1478), through the shared <see cref="KeyframeEvaluator"/>. The preview,
/// the animated-image export and the inspector's read-only values all go through here.
/// </summary>
public static class KeyframeSampler
{
    /// <summary>
    /// The offset and color <paramref name="elapsedInFrame"/> seconds into frame <paramref name="frameIndex"/>
    /// (clamped to the chain). A missing or empty chain yields zero offset, unset color and scale 1. The color
    /// operation is the frame's resolved one; it never glides.
    /// </summary>
    public static KeyframeSample Sample(AnimationChainSave? chain, FrameLengthUnit unit, int frameIndex, double elapsedInFrame)
    {
        if (chain is null || chain.Frames.Count == 0) return new KeyframeSample(0f, 0f, default);
        frameIndex = Math.Clamp(frameIndex, 0, chain.Frames.Count - 1);

        var frames = SaveKeyframeFrame.Create(chain, unit.Unit);
        return Evaluate(frames, PlaybackTimeline.GlidesAcrossLoop(chain.Loop, chain.PingPong), frameIndex, elapsedInFrame);
    }

    private static KeyframeSample Evaluate(SaveKeyframeFrame[] frames, bool wraps, int frameIndex, double elapsedInFrame)
    {
        var (x, y) = KeyframeEvaluator.EvaluateOffset(frames, wraps, frameIndex, elapsedInFrame);
        var c = KeyframeEvaluator.EvaluateColor(frames, wraps, frameIndex, elapsedInFrame);
        var (scaleX, scaleY) = KeyframeEvaluator.EvaluateScale(frames, wraps, frameIndex, elapsedInFrame);
        return new KeyframeSample(x, y, new ResolvedFrameColor(c.Red, c.Green, c.Blue, c.Alpha, frames[frameIndex].ColorOperation), scaleX, scaleY);
    }

    /// <summary>
    /// The scale each frame of <paramref name="chain"/> shows at the moment playback reaches it (elapsed 0), in one pass:
    /// what a per-frame thumbnail draws. A frame that is not a scale keyframe gets the value glided to there.
    /// </summary>
    public static FrameScale[] FrameStartScales(AnimationChainSave chain, FrameLengthUnit unit)
    {
        var scales = new FrameScale[chain.Frames.Count];
        if (scales.Length == 0) return scales;
        var frames = SaveKeyframeFrame.Create(chain, unit.Unit);
        bool wraps = PlaybackTimeline.GlidesAcrossLoop(chain.Loop, chain.PingPong);
        for (int i = 0; i < scales.Length; i++)
        {
            var (x, y) = KeyframeEvaluator.EvaluateScale(frames, wraps, i, 0);
            scales[i] = new FrameScale(x, y);
        }
        return scales;
    }

    /// <summary>
    /// Every frame of <paramref name="chain"/> as <see cref="Sample"/> gives it at elapsed 0, in one pass: offset, color
    /// and scale glided to the frame's start where its keyframe is off.
    /// </summary>
    public static KeyframeSample[] FrameStartSamples(AnimationChainSave chain, FrameLengthUnit unit)
    {
        var samples = new KeyframeSample[chain.Frames.Count];
        if (samples.Length == 0) return samples;
        var frames = SaveKeyframeFrame.Create(chain, unit.Unit);
        bool wraps = PlaybackTimeline.GlidesAcrossLoop(chain.Loop, chain.PingPong);
        for (int i = 0; i < samples.Length; i++) samples[i] = Evaluate(frames, wraps, i, 0);
        return samples;
    }

    /// <summary>
    /// The offset and size of <paramref name="shape"/> <paramref name="elapsedInFrame"/> seconds into frame
    /// <paramref name="frameIndex"/>, glided by the shape curves stored in the chain (see
    /// <see cref="KeyframeEvaluator.EvaluateShape(AnimationChainSave, int, double, ShapeSave, TimeMeasurementUnit)"/>).
    /// </summary>
    public static KeyframeShapeValue SampleShape(AnimationChainSave chain, FrameLengthUnit unit, int frameIndex, double elapsedInFrame, ShapeSave shape) =>
        KeyframeEvaluator.EvaluateShape(chain, frameIndex, elapsedInFrame, shape, unit.Unit);

    /// <summary>
    /// The points of <paramref name="polygon"/> <paramref name="elapsedInFrame"/> seconds into frame
    /// <paramref name="frameIndex"/>, glided by the points curves stored in the chain (see
    /// <see cref="KeyframeEvaluator.EvaluateShapePoints(AnimationChainSave, int, double, PolygonSave, TimeMeasurementUnit)"/>).
    /// </summary>
    public static IReadOnlyList<System.Numerics.Vector2> SampleShapePoints(
        AnimationChainSave chain, FrameLengthUnit unit, int frameIndex, double elapsedInFrame, PolygonSave polygon) =>
        KeyframeEvaluator.EvaluateShapePoints(chain, frameIndex, elapsedInFrame, polygon, unit.Unit);

    /// <summary>Whether any frame of <paramref name="chain"/> has a curve that glides, so playback must repaint every tick.</summary>
    public static bool IsAnimated(AnimationChainSave? chain)
    {
        if (chain is null) return false;
        foreach (var frame in chain.Frames)
        {
            if (!KeyframeCurve.Parse(frame.OffsetInterpolation, frame.OffsetEasing).IsSnap) return true;
            if (!KeyframeCurve.Parse(frame.ColorInterpolation, frame.ColorEasing).IsSnap) return true;
            if (!KeyframeCurve.Parse(frame.ScaleInterpolation, frame.ScaleEasing).IsSnap) return true;
            if (frame.ShapesSave is null) continue;
            foreach (var shape in frame.ShapesSave.Shapes.OfType<ShapeSave>())
            {
                var adapter = SaveKeyframeShape.Create(shape);
                if (!adapter.OffsetCurve.IsSnap || !adapter.SizeCurve.IsSnap || !adapter.PointsCurve.IsSnap) return true;
            }
        }
        return false;
    }
}
