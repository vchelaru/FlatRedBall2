using System;
using System.Collections.Generic;
using System.Linq;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Utilities;

/// <summary>A kind of data a chain can carry beyond its name, textures and frame rects. See <see cref="ChainData"/>.</summary>
public enum ChainDataKind
{
    Flip,
    SpriteOffset,
    /// <summary>A frame scale other than 1 (#2314).</summary>
    SpriteScale,
    /// <summary>Trimmed-atlas original size and trim offset (#2266).</summary>
    Trim,
    Color,
    CollisionShape,
    Event,
    Keyframe,
    FrameLength,
    /// <summary>A length that rounds to no length at all in whole milliseconds. Shorter rounding is accepted.</summary>
    FrameLengthUnderAMillisecond,
    LoopOff,
    PingPong,
    Reverse,
    /// <summary>A frame or shape field bound to a design token (#2255). The baked value is still stored.</summary>
    TokenBinding,
}

/// <summary>
/// The one list of what a format other than .achx/.achj can fail to store. The .tsx save and the exporters each pass the
/// kinds they do store, so a kind added here is reported by every format until that format says it stores it.
/// </summary>
public static class ChainData
{
    private static readonly (ChainDataKind Kind, string Message, Carries IsIn)[] Kinds =
    [
        (ChainDataKind.Flip, "flip", AnyFrame(f => f.FlipHorizontal || f.FlipVertical || f.FlipDiagonal)),
        (ChainDataKind.SpriteOffset, "sprite offset", AnyFrame(f => f.RelativeX != 0f || f.RelativeY != 0f)),
        (ChainDataKind.SpriteScale, "sprite scale", AnyFrame(f => f.ScaleX != 1f || f.ScaleY != 1f)),
        (ChainDataKind.Trim, "atlas trim", AnyFrame(f => f.OriginalWidth is not null || f.OriginalHeight is not null
            || f.TrimX is not null || f.TrimY is not null)),
        (ChainDataKind.Color, "color", AnyFrame(f => f.Red is not null || f.Green is not null || f.Blue is not null
            || f.Alpha is not null || f.ColorOperation is not null)),
        (ChainDataKind.CollisionShape, "collision shape", AnyFrame(f => f.ShapesSave?.Shapes.Count > 0)),
        (ChainDataKind.Event, "event", AnyFrame(f => f.Events.Count > 0)),
        (ChainDataKind.Keyframe, "keyframe", AnyFrame(f => f.SkipOffsetKeyframe || f.SkipColorKeyframe
            || f.OffsetInterpolation is not null || f.OffsetEasing is not null
            || f.ColorInterpolation is not null || f.ColorEasing is not null
            || f.SkipScaleKeyframe || f.ScaleInterpolation is not null || f.ScaleEasing is not null)),
        (ChainDataKind.FrameLength, "frame length", AnyFrame(f => f.FrameLength != 0f)),
        (ChainDataKind.FrameLengthUnderAMillisecond, "frame length under a millisecond",
            (_, frames, unit) => frames.Any(f => f.FrameLength != 0f && unit.ToMilliseconds(f.FrameLength) == 0)),
        (ChainDataKind.LoopOff, "loop off", (chain, _, _) => !chain.Loop),
        (ChainDataKind.PingPong, "ping-pong", (chain, _, _) => chain.PingPong),
        (ChainDataKind.Reverse, "reverse", (chain, _, _) => chain.Reverse),
        (ChainDataKind.TokenBinding, "token binding", AnyFrame(f => f.TokenReferences.Count > 0
            || f.ShapesSave?.Shapes.OfType<ShapeSave>().Any(s => s.TokenReferences.Count > 0) == true)),
    ];

    private delegate bool Carries(AnimationChainSave chain, IEnumerable<AnimationFrameSave> frames, FrameLengthUnit unit);

    private static Carries AnyFrame(Func<AnimationFrameSave, bool> carries) => (_, frames, _) => frames.Any(carries);

    /// <summary>
    /// What <paramref name="chains"/> carry that a format storing only <paramref name="stored"/> drops, each kind once.
    /// <paramref name="skipped"/> frames, which the format left out and reported whole, do not count.
    /// </summary>
    public static IReadOnlyList<ChainDataKind> Dropped(
        IReadOnlyList<AnimationChainSave> chains, TimeMeasurementUnit unit, IReadOnlySet<AnimationFrameSave> skipped,
        params ChainDataKind[] stored) =>
        Kinds.Where(k => !stored.Contains(k.Kind)
                && chains.Any(c => k.IsIn(c, c.Frames.Where(f => !skipped.Contains(f)), new FrameLengthUnit(unit))))
            .Select(k => k.Kind).ToList();

    /// <summary>The kinds as a warning names them: <c>flip, sprite offset</c>.</summary>
    public static string Describe(IReadOnlyList<ChainDataKind> kinds) =>
        string.Join(", ", Kinds.Where(k => kinds.Contains(k.Kind)).Select(k => k.Message));
}
