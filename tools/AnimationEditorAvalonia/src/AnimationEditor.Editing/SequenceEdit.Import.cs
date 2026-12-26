using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>
/// Copies from another .seqj through the editor's own copy and paste, so the sources a copy needs join the library with paths
/// from this file's folder. The other file, named relative to this one or absolute, is only read. A copy that plays a sequence plays the one of that name in this file.
/// </summary>
public static partial class SequenceEdit
{
    /// <summary>
    /// Appends copies of the sequences of <paramref name="sourcePath"/> that <paramref name="pattern"/> (a name or glob) names. A
    /// taken name is refused; <paramref name="newName"/> renames a single copy.
    /// </summary>
    public static EditResult ImportSequences(SequenceDocument doc, IUndoManager undo, string sourcePath, string pattern, string? newName)
    {
        if (ReadImportSource(doc, sourcePath, "duplicate-sequence", out var from) is { } unreadable) return unreadable;
        var sourceName = Path.GetFileName(sourcePath);
        var names = SequenceSelectors.ExpandSequences(from.Save, pattern);
        if (!names.Ok) return Fail(names.Code, $"{sourceName}: {names.Error}");
        var picked = Enumerable.Range(0, from.Save.Sequences.Count).Where(i => names.Targets!.Contains(from.Save.Sequences[i].Name)).ToList();

        if (!SequenceClipboard.TryRead(from.CopySequences(picked), out var content, out var error) || content is null)
            return Fail(EditErrorCode.Refused, error ?? "Could not copy the sequence.");
        var copies = content.Sequences;
        var played = Played(copies.SelectMany(s => s.Tracks)).Except(names.Targets!).ToList();
        if (MissingTargets(doc, sourcePath, played) is { } missing) return missing;

        var used = doc.Save.Sequences.Select(s => s.Name).ToList();
        if (newName is not null)
        {
            if (copies.Count > 1)
                return Fail(EditErrorCode.InvalidValue, $"name is for a single sequence, but '{pattern}' matches {copies.Count} sequences.");
            newName = newName.Trim();
            if (CheckNewName(newName, used, "sequence") is { } bad) return bad;
            copies[0].Name = newName;
        }
        // A paste trims names and numbers a taken one.
        var taken = copies.Select(s => s.Name.Trim()).Intersect(used).ToList();
        if (taken.Count > 0)
            return Fail(EditErrorCode.DuplicateName,
                $"The file already has sequences named {Quoted(taken)}; rename them, or import one sequence at a time with name=<new name>.");

        undo.SealCoalescing();
        var sources = doc.Save.Sources.ToList();
        var pasted = doc.PasteSequences(undo, content, doc.Save.Sequences.Count);
        if (pasted.Errors.Count > 0) return Fail(pasted.Names.Count == 0 ? EditErrorCode.WouldCycle : EditErrorCode.Refused, pasted.Errors[0]);
        return Imported(doc, from, sources, played, [.. pasted.Names]);
    }

    /// <summary>
    /// Copies the tracks of <paramref name="sourcePath"/> that <paramref name="track"/> (a track address or selector within one
    /// sequence) names into sequence <paramref name="to"/> as one block at zero-based <paramref name="index"/> (default 0, the
    /// front). A taken name is refused; <paramref name="newName"/> renames a single copy.
    /// </summary>
    public static EditResult ImportTracks(
        SequenceDocument doc, IUndoManager undo, string sourcePath, string track, string to, string? newName, int? index)
    {
        var dest = SequenceAddress.ResolveSequence(doc.Save, to);
        if (!dest.Ok) return FromAddress(dest);
        var owner = doc.Save.Sequences[dest.Value!.Sequence];
        if (index is { } i && (i < 0 || i > owner.Tracks.Count)) return OutOfRange(i, owner.Tracks.Count + 1, "track slot");
        if (ReadImportSource(doc, sourcePath, "duplicate-track", out var from) is { } unreadable) return unreadable;
        var sourceName = Path.GetFileName(sourcePath);
        var addresses = SequenceSelectors.ExpandTracks(from.Save, track);
        if (!addresses.Ok) return Fail(addresses.Code, $"{sourceName}: {addresses.Error}");
        var picked = addresses.Targets!.Select(a => SequenceAddress.ResolveTrack(from.Save, a).Value!).ToList();
        if (picked.Select(a => a.Sequence).Distinct().Count() > 1)
            return Fail(EditErrorCode.InvalidValue, $"'{track}' matches tracks of several sequences; import from one sequence at a time.");

        if (!TimelineClipboard.TryRead(from.CopyTracks(picked[0].Sequence, [.. picked.Select(a => a.Track)]), out var content, out var error) || content is null)
            return Fail(EditErrorCode.Refused, error ?? "Could not copy the track.");
        var played = Played(content.Tracks).ToList();
        if (MissingTargets(doc, sourcePath, played) is { } missing) return missing;

        var used = owner.Tracks.Select(t => t.Name).ToList();
        if (newName is not null)
        {
            if (content.Tracks.Count > 1)
                return Fail(EditErrorCode.InvalidValue, $"name is for a single track, but '{track}' matches {content.Tracks.Count} tracks.");
            newName = newName.Trim();
            if (CheckNewName(newName, used, "track") is { } bad) return bad;
            content.Tracks[0].Name = newName;
        }
        var taken = content.Tracks.Select(t => t.Name.Trim()).Intersect(used).ToList();
        if (taken.Count > 0)
            return Fail(EditErrorCode.DuplicateName,
                $"'{owner.Name}' already has tracks named {Quoted(taken)}; rename them, or import one track at a time with name=<new name>.");

        undo.SealCoalescing();
        var sources = doc.Save.Sources.ToList();
        var pasted = doc.PasteTracks(undo, dest.Value.Sequence, content, null, index ?? 0);
        if (pasted.Errors.Count > 0) return Fail(pasted.Tracks.Count == 0 ? EditErrorCode.WouldCycle : EditErrorCode.Refused, pasted.Errors[0]);
        var tracks = doc.Save.Sequences[dest.Value.Sequence].Tracks;
        return Imported(doc, from, sources, played, [.. pasted.Tracks.Select(t => $"{owner.Name}/{tracks[t].Name}")]);
    }

    /// <summary>
    /// Copies the chain blocks of <paramref name="sourcePath"/> that <paramref name="block"/> (a block address or selector within
    /// one track) names to the end of the block list of track <paramref name="to"/>. They keep their starts, or with
    /// <paramref name="start"/> the earliest goes there and the rest keep their distance from it.
    /// </summary>
    public static EditResult ImportBlocks(SequenceDocument doc, IUndoManager undo, string sourcePath, string block, string to, double? start)
    {
        if (start is { } given && CheckStart(given) is { } badStart) return badStart;
        var dest = SequenceAddress.ResolveTrack(doc.Save, to);
        if (!dest.Ok) return FromAddress(dest);
        var (sequence, lane) = (dest.Value!.Sequence, dest.Value.Track);
        var address = $"{doc.Save.Sequences[sequence].Name}/{doc.Save.Sequences[sequence].Tracks[lane].Name}";
        if (doc.Save.Sequences[sequence].Tracks[lane].References is not null)
            return Fail(EditErrorCode.WrongTrackKind, $"Track '{address}' plays sequences, so it cannot take a chain block.");
        if (ReadImportSource(doc, sourcePath, "duplicate-block", out var from) is { } unreadable) return unreadable;
        var addresses = SequenceSelectors.ExpandBlocks(from.Save, block);
        if (!addresses.Ok) return Fail(addresses.Code, $"{Path.GetFileName(sourcePath)}: {addresses.Error}");
        var picked = addresses.Targets!.Select(a => SequenceAddress.ResolveBlock(from.Save, a).Value!).ToList();
        if (picked.Select(a => (a.Sequence, a.Track)).Distinct().Count() > 1)
            return Fail(EditErrorCode.InvalidValue, $"'{block}' matches blocks of several tracks; import from one track at a time.");
        var source = from.Save.Sequences[picked[0].Sequence].Tracks[picked[0].Track];
        if (source.References is { } clips)
            return Fail(EditErrorCode.WrongTrackKind,
                $"'{block}' is a clip that plays sequence '{clips[picked[0].Block].Sequence}'. Use import-track for its whole track, or add-block with sequence for one clip.");

        var chains = picked.Select(a => new TimelineChainId(a.Track, a.Block)).ToList();
        if (!TimelineClipboard.TryRead(from.CopyChains(picked[0].Sequence, chains), out var content, out var error) || content is null)
            return Fail(EditErrorCode.Refused, error ?? "Could not copy the block.");
        undo.SealCoalescing();
        var sources = doc.Save.Sources.ToList();
        var pasted = doc.PasteChains(undo, sequence, content, lane, start ?? picked.Min(a => source.Chains[a.Block].Start));
        return pasted.Errors.Count > 0
            ? Fail(EditErrorCode.Refused, pasted.Errors[0])
            : Imported(doc, from, sources, [], [.. pasted.Chains.Select(c => $"{address}/{c.Chain}")]);
    }

    private static EditResult? ReadImportSource(SequenceDocument doc, string sourcePath, string insideOneFile, out SequenceDocument from)
    {
        from = null!;
        sourcePath = Path.GetFullPath(Path.Combine(doc.Path.GetDirectoryContainingThis().FullPath, sourcePath));
        if (!SequenceFileReader.IsSequenceFile(sourcePath)) return Fail(EditErrorCode.UnsupportedFile, $"from must be a .seqj file: {sourcePath}");
        if (!File.Exists(sourcePath)) return Fail(EditErrorCode.NotFound, $"File not found: {sourcePath}");
        if (new FilePath(sourcePath) == doc.Path)
            return Fail(EditErrorCode.Refused, $"{Path.GetFileName(sourcePath)} is the file being edited; use {insideOneFile} to copy inside one file.");
        try
        {
            from = SequenceDocument.Load(sourcePath);
            return null;
        }
        catch (Exception ex)
        {
            return Fail(EditErrorCode.IoFailed, $"Could not open {Path.GetFileName(sourcePath)}: {ex.Message}");
        }
    }

    private static IEnumerable<string> Played(IEnumerable<SequenceTrackSave> tracks) =>
        tracks.SelectMany(t => t.References ?? []).Select(r => r.Sequence).Distinct();

    private static EditResult? MissingTargets(SequenceDocument doc, string sourcePath, IReadOnlyList<string> played)
    {
        var missing = played.Where(name => doc.Save.Sequences.All(s => s.Name != name)).ToList();
        return missing.Count == 0
            ? null
            : Fail(EditErrorCode.NotFound,
                $"The copy plays {Quoted(missing)}, which this file does not have. Import {(missing.Count == 1 ? "it" : "them")} first: import-sequence \"{missing[0]}\" from=\"{sourcePath}\".");
    }

    /// <summary>The result of an import, saying which sources it listed and which played sequences are not the ones it was copied with.</summary>
    private static EditResult Imported(SequenceDocument doc, SequenceDocument from, IReadOnlyList<string> sourcesBefore, IReadOnlyList<string> played, string[] changed)
    {
        var other = played.Where(name => Text(doc, name) != Text(from, name)).ToList();
        return Ok(changed) with
        {
            Warnings = [.. other.Select(name => $"The copy plays '{name}' of this file, which is not the same as '{name}' in {from.Path.NoPath}.")],
            Notes = [.. doc.Save.Sources.Except(sourcesBefore).Select(source => $"Added source {source}.")],
        };

        static string Text(SequenceDocument document, string name)
        {
            int index = document.Save.Sequences.FindIndex(s => s.Name == name);
            return index < 0 ? "" : document.CopySequences([index]);
        }
    }

    private static string Quoted(IEnumerable<string> names) => string.Join(", ", names.Select(n => $"'{n}'"));
}
