using System;
using System.Collections.Generic;
using System.Numerics;
using FlatRedBall2.Animation;

namespace FlatRedBall2.AnimationEditorCommon;

/// <summary>
/// One frame as the keyframe evaluator sees it. Color channels are already resolved through
/// <see cref="EffectiveFrameColor"/> (inherited nulls filled in), so a keyframe's channels can be
/// read directly. Implemented by <see cref="AnimationFrameBase"/>, the engine's frame type, and the
/// editor's save-frame adapter.
/// </summary>
public interface IKeyframeFrame
{
    /// <summary>How long the frame is displayed in seconds, the same unit as the <c>elapsedInFrame</c> passed to the evaluator.</summary>
    double DurationSeconds { get; }

    /// <summary>The frame's own X offset. Ignored when <see cref="SkipOffsetKeyframe"/> is set.</summary>
    float RelativeX { get; }

    /// <summary>The frame's own Y offset. Ignored when <see cref="SkipOffsetKeyframe"/> is set.</summary>
    float RelativeY { get; }

    /// <summary>Resolved red channel, or <c>null</c> if no frame so far set it.</summary>
    int? Red { get; }

    /// <summary>Resolved green channel, or <c>null</c> if no frame so far set it.</summary>
    int? Green { get; }

    /// <summary>Resolved blue channel, or <c>null</c> if no frame so far set it.</summary>
    int? Blue { get; }

    /// <summary>Resolved alpha channel, or <c>null</c> if no frame so far set it.</summary>
    int? Alpha { get; }

    /// <summary>Resolved color operation; only used to pick the identity value for an unset channel.</summary>
    ColorOperation? ColorOperation { get; }

    /// <summary>When <c>true</c> the frame is not an offset keyframe: its own offset and curve are ignored.</summary>
    bool SkipOffsetKeyframe { get; }

    /// <summary>When <c>true</c> the frame is not a color keyframe: its own channels and curve are ignored.</summary>
    bool SkipColorKeyframe { get; }

    /// <summary>The curve from this frame's offset to the next offset keyframe's.</summary>
    KeyframeCurve OffsetCurve { get; }

    /// <summary>The curve from this frame's color to the next color keyframe's.</summary>
    KeyframeCurve ColorCurve { get; }

    /// <summary>The frame's own horizontal scale multiplier (1 is unscaled). Ignored when <see cref="SkipScaleKeyframe"/> is set.</summary>
    float ScaleX { get; }

    /// <summary>The frame's own vertical scale multiplier (1 is unscaled). Ignored when <see cref="SkipScaleKeyframe"/> is set.</summary>
    float ScaleY { get; }

    /// <summary>When <c>true</c> the frame is not a scale keyframe: its own scale and curve are ignored.</summary>
    bool SkipScaleKeyframe { get; }

    /// <summary>The curve from this frame's scale to the next scale keyframe's.</summary>
    KeyframeCurve ScaleCurve { get; }

    /// <summary>The frame's shapes, for shape keyframe interpolation. Empty when it has none.</summary>
    IReadOnlyList<IKeyframeShape> KeyframeShapes { get; }
}

/// <summary>The color channels at one instant of playback; <c>null</c> means no frame ever set the channel.</summary>
public readonly record struct KeyframeColor(int? Red, int? Green, int? Blue, int? Alpha);

/// <summary>
/// Evaluates per-frame keyframe interpolation (#1478). Every frame is a keyframe unless it opts out
/// per group; a keyframe's curve runs to the next keyframe of the same group, spanning the summed
/// frame lengths in between. Groups (Offset: <c>RelativeX/Y</c>; Scale: <c>ScaleX/Y</c>; Color: red/green/blue/alpha) are
/// independent. The first frame is always a keyframe; a non-looping chain's last keyframe holds; a
/// looping chain's last keyframe glides back to the first. With the default (snap) curve the result is
/// exactly the frame's own value, so files without interpolation evaluate as they always did.
/// <para>
/// The evaluator only knows the forward timeline. Reverse and PingPong (#1538) play that timeline mirrored, so a
/// player maps its own time to a forward time with <see cref="PlaybackTimeline"/> and evaluates there. The
/// <see cref="AnimationChainSave"/> overloads glide across the loop point only when
/// <see cref="PlaybackTimeline.GlidesAcrossLoop"/> says so (a ping-pong turns around instead of wrapping).
/// </para>
/// </summary>
public static class KeyframeEvaluator
{
    private static bool GlidesAcrossLoop(AnimationChainSave chain) => PlaybackTimeline.GlidesAcrossLoop(chain.Loop, chain.PingPong);

    /// <summary>
    /// The offset to display <paramref name="elapsedInFrame"/> into frame <paramref name="frameIndex"/>
    /// of an editor-side chain. Frames with no length use 0.1 (the editor's playback default).
    /// </summary>
    public static (float X, float Y) EvaluateOffset(AnimationChainSave chain, int frameIndex, double elapsedInFrame, TimeMeasurementUnit unit = TimeMeasurementUnit.Second)
        => EvaluateOffset(SaveKeyframeFrame.Create(chain, unit), GlidesAcrossLoop(chain), frameIndex, elapsedInFrame);

    /// <summary>The color channels to display, same contract as <see cref="EvaluateOffset(AnimationChainSave, int, double, TimeMeasurementUnit)"/>.</summary>
    public static KeyframeColor EvaluateColor(AnimationChainSave chain, int frameIndex, double elapsedInFrame, TimeMeasurementUnit unit = TimeMeasurementUnit.Second)
        => EvaluateColor(SaveKeyframeFrame.Create(chain, unit), GlidesAcrossLoop(chain), frameIndex, elapsedInFrame);

    /// <summary>The scale multipliers to display, same contract as <see cref="EvaluateOffset(AnimationChainSave, int, double, TimeMeasurementUnit)"/>.</summary>
    public static (float X, float Y) EvaluateScale(AnimationChainSave chain, int frameIndex, double elapsedInFrame, TimeMeasurementUnit unit = TimeMeasurementUnit.Second)
        => EvaluateScale(SaveKeyframeFrame.Create(chain, unit), GlidesAcrossLoop(chain), frameIndex, elapsedInFrame);

    /// <summary>
    /// The offset to display <paramref name="elapsedInFrame"/> into frame <paramref name="frameIndex"/>.
    /// An empty list yields (0, 0); an out-of-range index clamps. Back curves (Anticipate, Overshoot)
    /// swing past the start/end values and the result is not clamped.
    /// </summary>
    public static (float X, float Y) EvaluateOffset<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame)
        where TFrame : IKeyframeFrame
    {
        if (frames.Count == 0) return (0f, 0f);
        frameIndex = Math.Clamp(frameIndex, 0, frames.Count - 1);

        FindSegment(frames, loop, frameIndex, elapsedInFrame, static f => f.SkipOffsetKeyframe,
            out int start, out int end, out float t);

        // Snap holds even at t == 1: the next keyframe takes over only when playback moves onto its frame.
        var from = frames[start];
        if (end < 0 || from.OffsetCurve.IsSnap) return (from.RelativeX, from.RelativeY);

        float eased = from.OffsetCurve.Evaluate(t);
        var to = frames[end];
        return (Lerp(from.RelativeX, to.RelativeX, eased), Lerp(from.RelativeY, to.RelativeY, eased));
    }

    /// <summary>
    /// The scale multipliers to display, same contract as
    /// <see cref="EvaluateOffset{TFrame}(IReadOnlyList{TFrame}, bool, int, double)"/> over the scale group. An empty
    /// list yields (1, 1). Back curves can swing past the endpoints, below zero included.
    /// </summary>
    public static (float X, float Y) EvaluateScale<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame)
        where TFrame : IKeyframeFrame
    {
        if (frames.Count == 0) return (1f, 1f);
        frameIndex = Math.Clamp(frameIndex, 0, frames.Count - 1);

        FindSegment(frames, loop, frameIndex, elapsedInFrame, static f => f.SkipScaleKeyframe,
            out int start, out int end, out float t);

        var from = frames[start];
        if (end < 0 || from.ScaleCurve.IsSnap) return (from.ScaleX, from.ScaleY);

        float eased = from.ScaleCurve.Evaluate(t);
        var to = frames[end];
        return (Lerp(from.ScaleX, to.ScaleX, eased), Lerp(from.ScaleY, to.ScaleY, eased));
    }

    /// <summary>
    /// The color channels to display, same contract as
    /// <see cref="EvaluateOffset{TFrame}(IReadOnlyList{TFrame}, bool, int, double)"/>. Each channel
    /// glides independently; a channel unset at one end counts as the operation's identity (255, or 0
    /// for Add) and a channel unset at both stays <c>null</c>. Results round away from zero. Back
    /// curves (Anticipate, Overshoot) swing past the end values, and the result is returned unclamped
    /// (channels can go below 0 or above 255); the renderer clamps at draw time.
    /// </summary>
    public static KeyframeColor EvaluateColor<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame)
        where TFrame : IKeyframeFrame
    {
        if (frames.Count == 0) return default;
        frameIndex = Math.Clamp(frameIndex, 0, frames.Count - 1);

        FindSegment(frames, loop, frameIndex, elapsedInFrame, static f => f.SkipColorKeyframe,
            out int start, out int end, out float t);

        var from = frames[start];
        if (end < 0 || from.ColorCurve.IsSnap)
            return new KeyframeColor(from.Red, from.Green, from.Blue, from.Alpha);

        float eased = from.ColorCurve.Evaluate(t);
        var to = frames[end];
        int fromIdentity = EffectiveFrameColor.ChannelDefault(from.ColorOperation);
        int toIdentity = EffectiveFrameColor.ChannelDefault(to.ColorOperation);
        return new KeyframeColor(
            LerpChannel(from.Red, to.Red, fromIdentity, toIdentity, eased),
            LerpChannel(from.Green, to.Green, fromIdentity, toIdentity, eased),
            LerpChannel(from.Blue, to.Blue, fromIdentity, toIdentity, eased),
            LerpChannel(from.Alpha, to.Alpha, 255, 255, eased));
    }

    // Locates the keyframe segment containing frameIndex: `start` is the controlling keyframe, `end` the
    // keyframe it glides to (-1 = nothing to glide to, hold `start`), `t` the linear progress through it.
    private static void FindSegment<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame,
        Func<TFrame, bool> isSkipped, out int start, out int end, out float t)
        where TFrame : IKeyframeFrame
    {
        start = frameIndex;
        while (start > 0 && isSkipped(frames[start])) start--;

        end = frameIndex + 1;
        while (end < frames.Count && isSkipped(frames[end])) end++;
        if (end >= frames.Count)
            end = loop ? 0 : -1;

        t = 0f;
        // Nothing to glide to: a non-looping chain's last keyframe, or a looping chain with one keyframe.
        if (end < 0 || end == start) { end = -1; return; }
        t = Progress(frames, start, end, frameIndex, elapsedInFrame);
    }

    // ---- Shapes (#1478) -------------------------------------------------------------------------

    /// <summary>
    /// The offset and size of <paramref name="shape"/> (a shape of frame <paramref name="frameIndex"/>)
    /// <paramref name="elapsedInFrame"/> into that frame. Shapes match across frames by name and kind: a
    /// glide runs to the next keyframe of the same group among the following frames that hold the name,
    /// and stops where the name is missing, duplicated, or changes kind. A shape with no name, or whose
    /// name is duplicated in its own frame, snaps. Offset and size are independent groups, each with its
    /// own skip flag and curve; the first frame of a run of frames holding the name is always a keyframe.
    /// A shape that is not in the frame returns its own values. Back curves swing past the endpoints.
    /// </summary>
    public static KeyframeShapeValue EvaluateShape(AnimationChainSave chain, int frameIndex, double elapsedInFrame, ShapeSave shape, TimeMeasurementUnit unit = TimeMeasurementUnit.Second)
    {
        var frames = SaveKeyframeFrame.Create(chain, unit);
        frameIndex = Math.Clamp(frameIndex, 0, Math.Max(frames.Length - 1, 0));
        var adapter = SaveKeyframeShape.Create(shape);
        if (frames.Length > 0)
            foreach (var candidate in frames[frameIndex].KeyframeShapes)
                if (candidate is SaveKeyframeShape saved && ReferenceEquals(saved.Source, shape))
                {
                    adapter = saved;
                    break;
                }
        return EvaluateShape(frames, GlidesAcrossLoop(chain), frameIndex, elapsedInFrame, adapter);
    }

    /// <summary>
    /// Same contract as <see cref="EvaluateShape(AnimationChainSave, int, double, ShapeSave, TimeMeasurementUnit)"/> over any frame
    /// list. <paramref name="shape"/> is looked up in frame <paramref name="frameIndex"/> by name and kind.
    /// </summary>
    public static KeyframeShapeValue EvaluateShape<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame, IKeyframeShape shape)
        where TFrame : IKeyframeFrame
    {
        var own = new KeyframeShapeValue(shape.X, shape.Y, shape.SizeX, shape.SizeY);
        if (frames.Count == 0) return own;
        frameIndex = Math.Clamp(frameIndex, 0, frames.Count - 1);
        if (!TryMatch(frames[frameIndex], shape.Name, shape.Kind, out var current)) return own;

        FindShapeSegment(frames, loop, frameIndex, elapsedInFrame, current, static s => s.SkipOffsetKeyframe,
            out var offsetFrom, out var offsetTo, out float offsetT);
        FindShapeSegment(frames, loop, frameIndex, elapsedInFrame, current, static s => s.SkipSizeKeyframe,
            out var sizeFrom, out var sizeTo, out float sizeT);

        float x = offsetFrom.X, y = offsetFrom.Y;
        if (offsetTo is not null && !offsetFrom.OffsetCurve.IsSnap)
        {
            float eased = offsetFrom.OffsetCurve.Evaluate(offsetT);
            x = Lerp(offsetFrom.X, offsetTo.X, eased);
            y = Lerp(offsetFrom.Y, offsetTo.Y, eased);
        }

        float sizeX = sizeFrom.SizeX, sizeY = sizeFrom.SizeY;
        if (sizeTo is not null && !sizeFrom.SizeCurve.IsSnap)
        {
            float eased = sizeFrom.SizeCurve.Evaluate(sizeT);
            sizeX = Lerp(sizeFrom.SizeX, sizeTo.SizeX, eased);
            sizeY = Lerp(sizeFrom.SizeY, sizeTo.SizeY, eased);
        }

        return new KeyframeShapeValue(x, y, sizeX, sizeY);
    }

    /// <summary>
    /// The points of <paramref name="polygon"/> (a polygon of frame <paramref name="frameIndex"/>)
    /// <paramref name="elapsedInFrame"/> into that frame (#1484). Points are their own keyframe group, matched across
    /// frames like <see cref="EvaluateShape(AnimationChainSave, int, double, ShapeSave, TimeMeasurementUnit)"/> (by name and kind, the first
    /// frame of a run is always a keyframe). Point i glides to point i of the next points keyframe; when the counts
    /// differ the glide snaps and the earlier keyframe's points hold until the next frame plays. Back curves swing past
    /// the endpoints. A polygon that is not in the frame returns its own points.
    /// </summary>
    public static IReadOnlyList<Vector2> EvaluateShapePoints(AnimationChainSave chain, int frameIndex, double elapsedInFrame, PolygonSave polygon, TimeMeasurementUnit unit = TimeMeasurementUnit.Second)
    {
        var frames = SaveKeyframeFrame.Create(chain, unit);
        frameIndex = Math.Clamp(frameIndex, 0, Math.Max(frames.Length - 1, 0));
        var adapter = SaveKeyframeShape.Create(polygon);
        if (frames.Length > 0)
            foreach (var candidate in frames[frameIndex].KeyframeShapes)
                if (candidate is SaveKeyframeShape saved && ReferenceEquals(saved.Source, polygon))
                {
                    adapter = saved;
                    break;
                }
        return EvaluateShapePoints(frames, GlidesAcrossLoop(chain), frameIndex, elapsedInFrame, adapter);
    }

    /// <summary>
    /// Same contract as <see cref="EvaluateShapePoints(AnimationChainSave, int, double, PolygonSave, TimeMeasurementUnit)"/> over any frame
    /// list. Returns the keyframe's own list (no copy) whenever nothing glides.
    /// </summary>
    public static IReadOnlyList<Vector2> EvaluateShapePoints<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame, IKeyframeShape shape)
        where TFrame : IKeyframeFrame
    {
        var own = shape.Points;
        if (frames.Count == 0) return own;
        frameIndex = Math.Clamp(frameIndex, 0, frames.Count - 1);
        if (!TryMatch(frames[frameIndex], shape.Name, shape.Kind, out var current)) return own;

        FindShapeSegment(frames, loop, frameIndex, elapsedInFrame, current, static s => s.SkipPointsKeyframe,
            out var from, out var to, out float t);

        var fromPoints = from.Points;
        if (to is null || from.PointsCurve.IsSnap) return fromPoints;
        var toPoints = to.Points;
        if (fromPoints.Count != toPoints.Count) return fromPoints;

        float eased = from.PointsCurve.Evaluate(t);
        var result = new Vector2[fromPoints.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = new Vector2(Lerp(fromPoints[i].X, toPoints[i].X, eased), Lerp(fromPoints[i].Y, toPoints[i].Y, eased));
        return result;
    }

    /// <summary>
    /// Whether <paramref name="shape"/> of frame <paramref name="frameIndex"/> is the first frame of a run
    /// of frames that hold its name (the previous frame lacks it, or it is frame 0). Such a shape is always a
    /// keyframe, whatever its skip flags say.
    /// </summary>
    public static bool IsShapeRunStart(AnimationChainSave chain, int frameIndex, ShapeSave shape)
    {
        if (frameIndex <= 0 || frameIndex >= chain.Frames.Count) return true;
        return !TryMatch(SaveKeyframeFrame.Create(chain)[frameIndex - 1], shape.Name, SaveKeyframeShape.KindOf(shape), out _);
    }

    /// <summary>
    /// The one shape in <paramref name="frame"/> with this name, when exactly one has it and it is of the given
    /// kind. False for an empty name, a name held twice (ambiguous), or one of another kind: such a shape snaps.
    /// </summary>
    public static bool TryMatch(IKeyframeFrame frame, string name, KeyframeShapeKind kind, out IKeyframeShape match)
    {
        match = null!;
        if (string.IsNullOrEmpty(name)) return false;
        var shapes = frame.KeyframeShapes;
        IKeyframeShape? found = null;
        for (int i = 0; i < shapes.Count; i++)
        {
            if (shapes[i].Name != name) continue;
            if (found is not null) return false; // duplicate name in one frame: ambiguous
            found = shapes[i];
        }
        if (found is null || found.Kind != kind) return false;
        match = found;
        return true;
    }

    // Shape counterpart of FindSegment: `from` is the controlling keyframe of `current`'s name, `to` the
    // keyframe it glides to (null = hold `from`), `t` the linear progress. The segment only crosses frames
    // that hold the name; the walk back and forward both stop at the first frame that does not.
    private static void FindShapeSegment<TFrame>(
        IReadOnlyList<TFrame> frames, bool loop, int frameIndex, double elapsedInFrame,
        IKeyframeShape current, Func<IKeyframeShape, bool> isSkipped,
        out IKeyframeShape from, out IKeyframeShape? to, out float t)
        where TFrame : IKeyframeFrame
    {
        string name = current.Name;
        var kind = current.Kind;

        int start = frameIndex;
        from = current;
        while (start > 0 && isSkipped(from) && TryMatch(frames[start - 1], name, kind, out var previous))
        {
            start--;
            from = previous;
        }

        int end = -1;
        to = null;
        for (int i = start + 1; ; i++)
        {
            bool wrapped = false;
            if (i >= frames.Count)
            {
                if (!loop) break;
                i = 0;
                wrapped = true;
            }
            if (!TryMatch(frames[i], name, kind, out var next)) break;
            // Frame 0 is the first frame of a run, so it is a keyframe whatever its flag says.
            if (wrapped || !isSkipped(next))
            {
                end = i;
                to = next;
                break;
            }
        }

        t = 0f;
        // Nothing to glide to: the name stops, a non-looping chain ends, or a looping run holds one keyframe.
        if (end < 0 || end == start) { to = null; return; }
        t = Progress(frames, start, end, frameIndex, elapsedInFrame);
    }

    // Linear progress through the segment from `start` to `end` (end == 0 means the loop wrap, which
    // spans through the last frame), at `elapsedInFrame` into `frameIndex`.
    private static float Progress<TFrame>(IReadOnlyList<TFrame> frames, int start, int end, int frameIndex, double elapsedInFrame)
        where TFrame : IKeyframeFrame
    {
        int segmentEnd = end == 0 ? frames.Count : end;
        double duration = 0, position = elapsedInFrame;
        for (int i = start; i < segmentEnd; i++)
        {
            double length = frames[i].DurationSeconds;
            duration += length;
            if (i < frameIndex) position += length;
        }
        return duration > 0 ? (float)Math.Clamp(position / duration, 0.0, 1.0) : 0f;
    }

    // Endpoints are exact (KeyframeCurve.Evaluate returns exactly 0 and 1 there); anything else, including
    // Back-curve swings below 0 or above 1, is the raw interpolation. Clamping is the renderers' job.
    private static float Lerp(float from, float to, float eased)
        => eased == 0f ? from : eased == 1f ? to : from + (to - from) * eased;

    private static int? LerpChannel(int? from, int? to, int fromIdentity, int toIdentity, float eased)
    {
        if (from is null && to is null) return null;
        if (eased == 0f) return from;
        int a = from ?? fromIdentity, b = to ?? toIdentity;
        if (eased == 1f) return b;
        return (int)Math.Round(a + (b - a) * (double)eased, MidpointRounding.AwayFromZero);
    }
}
