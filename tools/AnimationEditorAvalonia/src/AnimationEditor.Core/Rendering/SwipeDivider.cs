using System;

namespace AnimationEditor.Core.Rendering;

/// <summary>A screen-space clip rectangle (half-open: Left/Top inclusive, Right/Bottom exclusive).</summary>
public readonly record struct SwipeClip(float Left, float Top, float Right, float Bottom);

/// <summary>
/// Geometry of the PNG diff view's before/after swipe divider (#2262). The divider is a vertical
/// line at a fraction of the viewport width, fixed in screen space so panning and zooming move both
/// images under it together. The previous revision (before) shows left of it, the selected one
/// (after) right of it.
/// </summary>
public static class SwipeDivider
{
    /// <summary>How far, in viewport pixels, a press may land from the divider and still grab it.</summary>
    public const float GrabTolerance = 6f;

    /// <summary>Divider x in viewport pixels for <paramref name="fraction"/> (clamped to 0..1).</summary>
    public static float DividerX(float fraction, float width) => Math.Clamp(fraction, 0f, 1f) * width;

    /// <summary>Clip rects for the before (left) and after (right) images.</summary>
    public static (SwipeClip Before, SwipeClip After) Clips(float fraction, float width, float height)
    {
        float x = DividerX(fraction, width);
        return (new SwipeClip(0f, 0f, x, height), new SwipeClip(x, 0f, width, height));
    }

    /// <summary>Divider fraction that puts the divider under <paramref name="pointerX"/>, clamped to the viewport.</summary>
    public static float FractionAt(float pointerX, float width) =>
        width <= 0f ? 0.5f : Math.Clamp(pointerX / width, 0f, 1f);

    /// <summary>True when <paramref name="pointerX"/> is within <see cref="GrabTolerance"/> of the divider.</summary>
    public static bool IsOnDivider(float pointerX, float fraction, float width) =>
        MathF.Abs(pointerX - DividerX(fraction, width)) <= GrabTolerance;
}
