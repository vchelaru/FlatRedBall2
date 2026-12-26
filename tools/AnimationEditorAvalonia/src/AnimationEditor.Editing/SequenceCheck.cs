using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>
/// Validation of a sequence file (#1811), producing the same <see cref="CheckReport"/> as the animation check.
/// Errors, which a game would trip on: missing-source (a library source whose file is missing or unreadable, or a block
/// using a source not in the library), missing-chain, missing-reference-target, reference-cycle, duplicate-sequence-name,
/// duplicate-track-name. Warnings, which are legal but suspect: continuous-ignored (a continuous reference track whose target cannot carry across the wrap), cut-short (the next block on the track starts before
/// this one reaches its length), long-block (a block with no length of its own whose chain holds one frame longer than <see cref="LongFrameSeconds"/>), unreachable-block (the next block starts at the same time, so this one never plays), missing-texture (a source names a texture that is not there), and a source's stale-token and broken-token.
/// </summary>
public static class SequenceCheck
{
    private const double Tolerance = 1e-6;

    /// <summary>
    /// The longest a frame can be, in seconds, before a block that follows its chain's length is suspect: the longest the editor lets one be
    /// set to. A longer one, such as 9999, came from elsewhere and holds a pose until the game moves on, which a sequence would wait for.
    /// </summary>
    public static double LongFrameSeconds => (double)FrameLengthUnit.Seconds.Maximum;

    /// <summary>The code of the warning about such a block.</summary>
    internal const string LongBlock = "long-block";

    public static CheckReport Run(SequenceListSave save, string path)
    {
        var sources = new SequenceSources(save, path);
        var issues = new List<CheckIssue>();

        foreach (var source in save.Sources)
        {
            if (sources.Chains(source) is null)
                issues.Add(new(CheckSeverity.Error, "missing-source",
                    sources.Exists(source) ? $"Source '{source}' could not be read." : $"Source '{source}' not found."));
            else
                foreach (var texture in CheckReport.MissingTextures(sources.Chains(source)!, sources.FullPath(source)))
                    issues.Add(new(CheckSeverity.Warning, "missing-texture", $"Source '{source}': texture '{texture}' not found."));
        }

        foreach (var group in save.Sequences.GroupBy(s => s.Name).Where(g => g.Count() > 1))
            issues.Add(new(CheckSeverity.Error, "duplicate-sequence-name", $"{group.Count()} sequences are named '{group.Key}'."));

        issues.AddRange(TokenCheck.OfSources(save, sources));

        var unlisted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sequence in save.Sequences)
        {
            foreach (var group in sequence.Tracks.GroupBy(t => t.Name).Where(g => g.Count() > 1))
                issues.Add(new(CheckSeverity.Error, "duplicate-track-name",
                    $"{group.Count()} tracks of '{sequence.Name}' are named '{group.Key}'."));

            foreach (var track in sequence.Tracks)
            {
                if (track.References is { } clips)
                {
                    var first = SequenceTimeline.OrderedClips(track).FirstOrDefault();
                    for (int c = 0; c < clips.Count; c++)
                    {
                        var clip = clips[c];
                        var where = $"{sequence.Name}/{track.Name}/{c}";
                        var label = clips.Count == 1 ? $"Track '{sequence.Name}/{track.Name}'" : $"Clip {where}";
                        if (SequenceReferences.Find(save.Sequences, clip.Sequence) is null)
                            issues.Add(new(CheckSeverity.Error, "missing-reference-target",
                                $"{label} plays '{clip.Sequence}', which does not exist."));
                        else if (SequenceReferences.WouldCycle(save.Sequences, sequence.Name, clip.Sequence))
                            issues.Add(new(CheckSeverity.Error, "reference-cycle",
                                $"{label} plays '{clip.Sequence}', which plays '{sequence.Name}' back."));
                        else
                        {
                            var target = SequenceReferences.Find(save.Sequences, clip.Sequence)!;
                            double targetLength = SequenceTimeline.Length(save.Sequences, target, sources.CycleLength);
                            double full = SequenceTimeline.FullLength(clip.Length, targetLength);
                            double played = SequenceTimeline.PlayedLength(clip.Start, full, SequenceTimeline.NextStart(track, clip));
                            if (played <= Tolerance && full > Tolerance)
                                issues.Add(new(CheckSeverity.Warning, "unreachable-block", $"{where} never plays: the next clip on the track starts at the same time."));
                            else if (played < full - Tolerance * Math.Max(1, full))
                                issues.Add(new(CheckSeverity.Warning, "cut-short", $"{where} is cut short: it plays {Num(played)} of {Num(full)} seconds."));
                            if (ReferenceEquals(clip, first) && track.Continuous && ContinuousIgnoredReason(save, sequence, track, clip, sources) is { } reason)
                                issues.Add(new(CheckSeverity.Warning, "continuous-ignored",
                                    $"Track '{sequence.Name}/{track.Name}' is continuous but {reason}, so '{clip.Sequence}' restarts at each wrap."));
                        }
                    }
                    continue;
                }

                for (int b = 0; b < track.Chains.Count; b++)
                {
                    var block = track.Chains[b];
                    var where = $"{sequence.Name}/{track.Name}/{b}";
                    if (!sources.IsListed(block.Source))
                    {
                        if (unlisted.Add(block.Source))
                            issues.Add(new(CheckSeverity.Error, "missing-source",
                                $"{where} uses source '{block.Source}', which is not in the sources list."));
                        continue;
                    }
                    if (sources.Chains(block.Source) is null) continue; // the source error above covers it
                    if (!sources.HasChain(block))
                    {
                        var hint = NameHints.For(block.Chain, sources.Chains(block.Source)!.AnimationChains.Select(c => c.Name), "chains");
                        issues.Add(new(CheckSeverity.Error, "missing-chain", $"{where}: source '{block.Source}' has no chain '{block.Chain}'.{hint}"));
                        continue;
                    }

                    double? cycle = sources.CycleLength(block);
                    double full = SequenceTimeline.ChainLength(block.Length, cycle);
                    double played = SequenceTimeline.PlayedLength(track, block, cycle);
                    if (played <= Tolerance && full > Tolerance)
                        issues.Add(new(CheckSeverity.Warning, "unreachable-block", $"{where} never plays: the next block on the track starts at the same time."));
                    else if (played < full - Tolerance * Math.Max(1, full))
                        issues.Add(new(CheckSeverity.Warning, "cut-short", $"{where} is cut short: it plays {Num(played)} of {Num(full)} seconds."));
                    else if (block.Length is null && sources.LongestFrame(block) is { } longest && longest.Seconds > LongFrameSeconds)
                        issues.Add(new(CheckSeverity.Warning, LongBlock,
                            $"{where} lasts {Num(full)} seconds: it has no length of its own, and frame {block.Chain}/{longest.Index} is {Num(longest.Seconds)} seconds long. Give the block one with length= (add-block or set-block-length)."));
                }
            }
        }
        return new CheckReport(issues);
    }

    // Why a continuous reference track does not carry its first clip's target across the wrap (see SequenceTimeline.ReferenceCarryOver), or null when it does.
    private static string? ContinuousIgnoredReason(SequenceListSave save, SequenceSave holder, SequenceTrackSave track, SequenceReferenceSave clip, SequenceSources sources)
    {
        var target = SequenceReferences.Find(save.Sequences, clip.Sequence)!;
        double targetLength = SequenceTimeline.Length(save.Sequences, target, sources.CycleLength);
        double holderLength = SequenceTimeline.Length(save.Sequences, holder, sources.CycleLength);
        if (!holder.Loop) return $"'{holder.Name}' does not loop";
        if (!target.Loop) return $"'{target.Name}' does not loop";
        if (clip.Start > Tolerance) return $"the clip starts at {Num(clip.Start)}, not 0";
        if (targetLength <= 0) return null;
        double TargetLengthOf(SequenceReferenceSave other) =>
            SequenceReferences.Find(save.Sequences, other.Sequence) is { } found && !SequenceReferences.WouldCycle(save.Sequences, holder.Name, other.Sequence)
                ? SequenceTimeline.Length(save.Sequences, found, sources.CycleLength) : 0;
        double endTime = SequenceTimeline.LastInstant(holderLength);
        var atWrap = SequenceTimeline.ActiveClipAt(track, endTime, TargetLengthOf);
        if (atWrap is not null && atWrap.Sequence == clip.Sequence) return null;
        if (atWrap is not null)
            return $"'{atWrap.Sequence}', not '{clip.Sequence}', is playing when '{holder.Name}' ends at {Num(holderLength)}";
        double end = clip.Start + SequenceTimeline.PlayedLength(clip.Start, SequenceTimeline.FullLength(clip.Length, targetLength), SequenceTimeline.NextStart(track, clip));
        return $"the clip ends at {Num(end)}, before '{holder.Name}' ends at {Num(holderLength)} (set the clip length to {Num(holderLength)})";
    }

    internal static string Num(double value) => Math.Round(value, 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
}
