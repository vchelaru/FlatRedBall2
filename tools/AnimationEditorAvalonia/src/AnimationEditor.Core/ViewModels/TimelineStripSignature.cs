using System;
using System.Linq;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.ViewModels;

/// <summary>
/// Value signature of everything the timeline strip's cells are built from: the source chain's
/// identity plus, per frame, its width driver (<see cref="AnimationFrameSave.FrameLength"/>) and
/// thumbnail signature. Two equal signatures yield an identical strip — same cell count, widths,
/// and thumbnails — so <c>RefreshTimelineStrip</c> can skip the clear-and-rebuild and only move
/// the playhead/highlight. A scrub that crosses a frame boundary changes only the selection, not
/// the structure, so the signature stays equal and the costly rebuild (per-frame Skia thumbnail
/// regeneration plus playhead-VM teardown) is skipped (#452).
/// </summary>
public sealed class TimelineStripSignature : IEquatable<TimelineStripSignature>
{
    // Reference identity, not value identity: selecting a different chain object rebuilds even
    // when frame data matches. Held only for comparison — never dereferenced.
    private readonly object? _chain;
    private readonly (float FrameLength, ThumbnailSource Thumbnail, string Events)[] _frames;

    private TimelineStripSignature(object? chain, (float, ThumbnailSource, string)[] frames)
    {
        _chain = chain;
        _frames = frames;
    }

    /// <param name="unit">The chain's frame-length unit, which the sampled frame scales glide in.</param>
    public static TimelineStripSignature From(AnimationChainSave? chain, FrameLengthUnit unit)
    {
        if (chain is null)
            return new TimelineStripSignature(null, Array.Empty<(float, ThumbnailSource, string)>());

        // Resolve every frame's effective (sticky) color in one O(n) pass so a color edit on frame
        // N shows up in the signature of frames N…(next frame that re-sets that channel) — that's how
        // the strip knows to rebuild the downstream cells the edit re-tints, not just the edited one.
        var colors = EffectiveFrameColor.ResolveAll(chain.Frames);
        var scales = KeyframeSampler.FrameStartScales(chain, unit);
        var frames = new (float, ThumbnailSource, string)[chain.Frames.Count];
        for (int i = 0; i < chain.Frames.Count; i++)
        {
            var frame = chain.Frames[i];
            frames[i] = (frame.FrameLength, ThumbnailSource.FromFrame(frame, colors[i], scales[i]), string.Join('\u001f',frame.Events.Select(e => e.Name)));
        }
        return new TimelineStripSignature(chain, frames);
    }

    public bool Equals(TimelineStripSignature? other)
    {
        if (other is null) return false;
        if (!ReferenceEquals(_chain, other._chain)) return false;
        if (_frames.Length != other._frames.Length) return false;
        for (int i = 0; i < _frames.Length; i++)
            if (!_frames[i].Equals(other._frames[i])) return false;
        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as TimelineStripSignature);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_chain);
        foreach (var frame in _frames)
            hash.Add(frame);
        return hash.ToHashCode();
    }
}
