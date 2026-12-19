using System;
using System.Collections.Generic;
using System.Linq;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Export;

/// <summary>An animation to export. Its offset and color glide by the curves stored on its frames, as in the preview.</summary>
public sealed record ExportSourceChain(AnimationChainSave Chain, FrameLengthUnit Unit);

/// <summary>
/// One animation's contribution to a composed frame: its current frame at its (possibly glided) offset, color and
/// scale. The scale is around the frame's center and does not apply to <paramref name="Shapes"/>.
/// </summary>
public sealed record ExportLayer(
    AnimationChainSave Chain, AnimationFrameSave Frame, float OffsetX, float OffsetY, ResolvedFrameColor Color,
    IReadOnlyList<ExportShape>? Shapes = null, float ScaleX = 1f, float ScaleY = 1f);

/// <summary>A composed frame: the layers to draw back to front, shown for <see cref="DelayTicks"/> (the format's delay unit).</summary>
public sealed record ExportTimelineFrame(IReadOnlyList<ExportLayer> Layers, int DelayTicks);

/// <summary>
/// Turns the selected animations into the composed frames of an animated image. The result runs as
/// long as the longest animation; shorter looping animations cycle until then and non-looping ones
/// hold their last frame, matching the group preview.
/// </summary>
public static class ExportTimelinePlanner
{
    /// <summary>Returns an empty list when no animation has a frame.</summary>
    public static IReadOnlyList<ExportTimelineFrame> Plan(
        IReadOnlyList<ExportSourceChain> sources, int frameRate, int ticksPerSecond, int minTicks)
    {
        var playable = sources.Where(s => s.Chain.Frames.Count > 0).ToList();
        if (playable.Count == 0) return Array.Empty<ExportTimelineFrame>();

        double duration = playable.Max(s => ChainClock.TotalLength(s.Chain, s.Unit));
        return Plan(duration, time => playable.Select(source =>
        {
            var chain = source.Chain;
            var (index, elapsed) = ChainClock.Locate(chain, time, source.Unit);
            var sample = KeyframeSampler.Sample(chain, source.Unit, index, elapsed);
            return new ExportLayer(chain, chain.Frames[index], sample.OffsetX, sample.OffsetY, sample.Color,
                ScaleX: sample.ScaleX, ScaleY: sample.ScaleY);
        }).ToList(), frameRate, ticksPerSecond, minTicks);
    }

    /// <summary>
    /// Samples <paramref name="layersAt"/> (seconds to the layers shown then, back to front) every <c>1 / frameRate</c>
    /// seconds for <paramref name="duration"/>; identical consecutive steps become one longer frame.
    /// </summary>
    public static IReadOnlyList<ExportTimelineFrame> Plan(
        double duration, Func<double, IReadOnlyList<ExportLayer>> layersAt, int frameRate, int ticksPerSecond, int minTicks)
    {
        int[] delays = ExportTiming.PlanDelays(duration, frameRate, ticksPerSecond, minTicks);

        var frames = new List<ExportTimelineFrame>();
        IReadOnlyList<ExportLayer>? previous = null;
        for (int step = 0; step < delays.Length; step++)
        {
            var layers = layersAt((double)step / frameRate);
            if (previous is not null && SameLayers(previous, layers))
            {
                var last = frames[^1];
                frames[^1] = last with { DelayTicks = last.DelayTicks + delays[step] };
            }
            else
            {
                frames.Add(new ExportTimelineFrame(layers, delays[step]));
            }
            previous = layers;
        }
        return frames;
    }

    private static bool SameLayers(IReadOnlyList<ExportLayer> a, IReadOnlyList<ExportLayer> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (!ReferenceEquals(a[i].Frame, b[i].Frame) || a[i].OffsetX != b[i].OffsetX || a[i].OffsetY != b[i].OffsetY
                || a[i].Color != b[i].Color || a[i].ScaleX != b[i].ScaleX || a[i].ScaleY != b[i].ScaleY)
                return false;
        }
        return true;
    }
}
