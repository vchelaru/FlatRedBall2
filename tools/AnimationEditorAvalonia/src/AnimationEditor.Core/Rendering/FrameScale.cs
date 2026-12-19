using FlatRedBall2.AnimationEditorCommon;
using System;

namespace AnimationEditor.Core.Rendering;

/// <summary>
/// A frame's display scale around its center (#2314), already sampled through <c>KeyframeSampler</c>. Thumbnails treat it
/// like offset: it changes the sprite's footprint, and the footprint is fitted into the thumbnail box, never clipped.
/// <c>default</c> is a zero scale, which draws nothing; use <see cref="One"/> for an unscaled frame.
/// </summary>
public readonly record struct FrameScale(float X, float Y)
{
    public static readonly FrameScale One = new(1f, 1f);

    public bool IsOne => X == 1f && Y == 1f;

    /// <summary>
    /// The size <paramref name="frame"/> shows at: its region (<paramref name="regionWidth"/> by
    /// <paramref name="regionHeight"/>), turned by a diagonal flip, times the magnitude of the scale. A negative scale
    /// mirrors without changing the size.
    /// </summary>
    public (float Width, float Height) Footprint(AnimationFrameSave frame, float regionWidth, float regionHeight)
    {
        var (width, height) = FrameDisplayValues.DisplayedSize(frame, regionWidth, regionHeight);
        return (width * Math.Abs(X), height * Math.Abs(Y));
    }
}
