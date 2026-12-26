using AnimationEditor.Core.Logging;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Models;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Core.Sequences;

/// <summary>
/// An open <c>.seqj</c>: its saved data plus the source <c>.achx</c>/<c>.achj</c> files it uses, loaded in the
/// editor's pixel form. Every edit is one undo entry and saves the file right away, like an <c>.achx</c> tab.
/// </summary>
/// <remarks>
/// Undo snapshots the whole file as JSON. A <c>.seqj</c> is small, so this stays cheap and needs no per-edit
/// command classes; revisit if files grow large.
/// </remarks>
public sealed class SequenceDocument : ISequenceChainLookup
{
    private const string DefaultSequenceName = "Sequence";
    private const string DefaultTrackName = "Track";

    private int? _trackToSelect;

    // The state from before the gesture that is editing Save in place, or null when none is.
    private string? _gestureBefore;

    // Keyed by the source string as written in the file. A null value is a source that could not be loaded.
    private readonly Dictionary<string, AnimationChainListSave?> _sources = new(StringComparer.OrdinalIgnoreCase);

    // What each file a source was read from looked like then, so a later change to it is seen.
    private readonly Dictionary<string, Dictionary<string, FileStamp>> _stamps = new(StringComparer.OrdinalIgnoreCase);

    private readonly record struct FileStamp(bool Exists, DateTime WrittenUtc, long Length)
    {
        public static FileStamp Of(string path)
        {
            if (!File.Exists(path)) return default; // also for a path that can't be one
            var info = new FileInfo(path);
            return info.Exists ? new FileStamp(true, info.LastWriteTimeUtc, info.Length) : default;
        }
    }

    // The file as this document last read or wrote it. A file that still holds this has not changed under us.
    private DiskState _diskState;

    private SequenceDocument(string path, SequenceListSave save, DiskState diskState)
    {
        Path = new FilePath(path);
        Save = save;
        _diskState = diskState;
        SelectedSequence = save.Sequences.Count > 0 ? 0 : -1;
        SyncSources();
    }

    /// <summary>The file this document reads and saves. Changes only through <see cref="SaveAs"/>.</summary>
    public FilePath Path { get; private set; }

    // The folder the relative source paths are relative to.
    private FilePath Folder => Path.GetDirectoryContainingThis();

    /// <summary>The file's data. Replaced by undo and redo, so do not hold on to it or to anything inside it.</summary>
    public SequenceListSave Save { get; private set; }

    /// <summary>
    /// The sequence the list has selected, or -1 for none. Every edit moves it to the sequence it changed (an add,
    /// rename or delete name theirs; any other edit is found by diffing), and undo and redo move it the same way, so
    /// the list follows the history.
    /// </summary>
    public int SelectedSequence { get; set; }

    /// <summary>Seconds until sequence <paramref name="index"/> ends (<see cref="SequenceTimeline.Length"/>); 0 for an index outside the file.</summary>
    public double SequenceLength(int index) =>
        index >= 0 && index < Save.Sequences.Count
            ? SequenceTimeline.Length(Save.Sequences, Save.Sequences[index], CycleLength)
            : 0;

    /// <summary>The grey text after sequence <paramref name="index"/>'s name in the list: its track count and length (<see cref="SequenceListSummary"/>).</summary>
    public string SequenceSummary(int index) =>
        index >= 0 && index < Save.Sequences.Count
            ? SequenceListSummary.Format(Save.Sequences[index].Tracks.Count, SequenceLength(index))
            : "";

    /// <summary>
    /// Every sequence the list has selected, primary included. View state like <see cref="SelectedSequence"/>, which is
    /// the primary's index: neither is saved, and both outlive tab switches with the document.
    /// </summary>
    public SequenceSelection Selection { get; } = new();

    /// <summary>Counts the times any source file was (re)read, so a view that drew from the sources can tell they changed under it.</summary>
    public int SourcesVersion { get; private set; }

    /// <summary>Why the last save failed, or null when it succeeded.</summary>
    public string? SaveError { get; private set; }

    /// <summary>
    /// Raised with the reason each time a write of the file fails (or is paused because the file on disk could not be
    /// read), the way <c>IAppCommands.SaveFailed</c> is for an <c>.achx</c>. The window turns it into a toast.
    /// </summary>
    public event Action<string>? SaveFailed;

    /// <summary>True while the last write failed, so this document holds edits the file lacks.</summary>
    public bool HasUnsavedEdits => SaveError is not null;

    /// <summary>
    /// Says which sequences were renamed because the file gave two the same name (sequences are keyed by name, so the
    /// later one would be unreachable). The numbering is in memory only: the file is not rewritten until the next edit
    /// saves it. Null when the file had no duplicates.
    /// </summary>
    public string? DuplicateNamesNotice { get; private set; }

    /// <summary>Raised after any edit, undo, redo, source reload or reload from disk.</summary>
    public event Action? Changed;

    /// <summary>
    /// Raised, before <see cref="Changed"/>, when a sequence takes a new name (by rename, undo or redo) with the old name
    /// and the new one, so views keyed by sequence name can follow it.
    /// </summary>
    public event Action<string, string>? SequenceRenamed;

    private void NotifyRenamed(string from, string to)
    {
        Selection.Rename(from, to);
        SequenceRenamed?.Invoke(from, to);
    }

    /// <summary>
    /// Runs the write of <see cref="Path"/> (given that path). The app sets it to the hot-reload watcher's own-save
    /// guard so the file's change event is recognised as ours and does not reload the document.
    /// </summary>
    public Action<string, Action> SaveRunner { get; set; } = static (_, write) => write();

    /// <summary>
    /// Why the last <see cref="ReloadFromDisk"/> failed, or null. While set, the file on disk holds something this
    /// document could not read, so saving is paused rather than overwrite it.
    /// </summary>
    public string? StaleOnDiskReason { get; private set; }

    /// <summary>The absolute paths of every source in the file, whether or not it could be read.</summary>
    public IReadOnlyList<string> WatchedSourceFiles =>
        Save.Sources.Select(source => SourcePath(source).FullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>The absolute paths of every texture the loaded sources' frames use.</summary>
    public IReadOnlyList<string> WatchedTextureFiles
    {
        get
        {
            var textures = new List<string>();
            foreach (var source in Save.Sources)
            {
                if (SourceChains(source) is not { } list) continue;
                foreach (var frame in list.AnimationChains.SelectMany(chain => chain.Frames))
                    if (ResolveTexturePath(source, frame) is { } texture) textures.Add(texture);
            }
            return textures.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    /// <summary>
    /// Re-reads the file itself after it changed on disk. Keeps the selected sequence (by name, else by position) and
    /// leaves the file alone. A file that can't be read leaves the document as it is and reports why; a later
    /// successful call recovers. A file that changed ends a gesture in progress, dropping what it did.
    /// </summary>
    public SequenceReloadResult ReloadFromDisk()
    {
        SequenceListSave loaded;
        // Recorded even when the read fails, so an unchanged bad file is not retried at every tab switch.
        _diskState = DiskState.Read(Path);
        try
        {
            loaded = SequenceListSave.FromFile(Path.FullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            StaleOnDiskReason = ex.Message;
            return new SequenceReloadResult(false, ex.Message);
        }
        DuplicateNamesNotice = NumberDuplicateNames(loaded);
        // Memory equals the file again, so a failed write of edits it already holds, or that are discarded below, no longer applies.
        SaveError = null;
        StaleOnDiskReason = null;
        // During a gesture the file is compared with the state before it: what the gesture did is not in the file.
        if (loaded.ToJsonString() == (_gestureBefore ?? Save.ToJsonString())) return new SequenceReloadResult(false, null);

        string? selectedName = SelectedSequence >= 0 && SelectedSequence < Save.Sequences.Count
            ? Save.Sequences[SelectedSequence].Name
            : null;
        int previous = SelectedSequence;
        _gestureBefore = null;
        Save = loaded;
        int byName = selectedName is null ? -1 : loaded.Sequences.FindIndex(sequence => sequence.Name == selectedName);
        SelectedSequence = byName >= 0 ? byName : Math.Min(previous, loaded.Sequences.Count - 1);
        _trackToSelect = null;
        SyncSources();
        Changed?.Invoke();
        return new SequenceReloadResult(true, null);
    }

    /// <summary>
    /// Re-reads the file only when its content differs from what this document last read or wrote. For a tab coming back
    /// to the front: a file rewritten while it was away (a git pull) is picked up, while our own saves and rewrites with
    /// identical content are not mistaken for a change. A file gone from disk reports <see cref="SequenceReloadResult.Deleted"/>
    /// and the document stays as it is, as does one that <see cref="KeepUnsavedEdits"/> keeps.
    /// </summary>
    public SequenceReloadResult ReloadIfChangedOnDisk()
    {
        var now = DiskState.Read(Path);
        if (now.WriteTimeUtc is null) return new SequenceReloadResult(false, null, Deleted: true);
        if (KeepUnsavedEdits()) return new SequenceReloadResult(false, null);
        if (now.Hash is not null && _diskState.Hash is not null && now.Hash.AsSpan().SequenceEqual(_diskState.Hash))
            return new SequenceReloadResult(false, null);
        return ReloadFromDisk();
    }

    /// <summary>
    /// Whether this document holds edits its file lacks, so a change of the file must not replace it: only
    /// <see cref="ReloadFromDisk"/> drops them. Raises <see cref="SaveFailed"/> when the file did change, since saving is
    /// then refused.
    /// </summary>
    public bool KeepUnsavedEdits()
    {
        if (!HasUnsavedEdits) return false;
        if (SaveRefusal() is { } refusal) SaveFailed?.Invoke(refusal);
        return true;
    }

    // Why writing the file now would destroy what something else wrote there, or null. A change after a save that worked
    // is not one: the live reload takes it.
    private string? SaveRefusal()
    {
        if (HasUnsavedEdits && _diskState.HasChanged(Path)) return SaveTarget.ChangedOnDiskMessage(Path.FullPath);
        return StaleOnDiskReason is { } reason ? SaveTarget.UnreadableOnDiskMessage(Path.FullPath, reason) : null;
    }

    /// <summary>Reads <paramref name="path"/> and loads its sources. A source that can't be read is kept and flagged.</summary>
    /// <exception cref="System.Text.Json.JsonException">The file is not a valid <c>.seqj</c>.</exception>
    public static SequenceDocument Load(string path)
    {
        // Hashed before the read: a write in between makes the next catch-up read once more, never miss.
        var diskState = DiskState.Read(new FilePath(path));
        var save = SequenceListSave.FromFile(path);
        var notice = NumberDuplicateNames(save);
        AppLog.Event("file", $"Opened {path}");
        return new SequenceDocument(path, save, diskState) { DuplicateNamesNotice = notice };
    }

    /// <summary>
    /// Gives each sequence whose name an earlier one already has (exactly; names differing by case are two sequences) the next
    /// free numbered name, so every sequence can be reached by name. Returns what was renamed as a sentence, or null.
    /// </summary>
    private static string? NumberDuplicateNames(SequenceListSave save)
    {
        var seen = new HashSet<string>();
        var renames = new List<string>();
        foreach (var sequence in save.Sequences)
        {
            if (seen.Add(sequence.Name)) continue;
            string original = sequence.Name;
            // Counted against every name in the file, so the number never lands on a sequence further down.
            sequence.Name = NameGenerator.Unique(save.Sequences.Select(other => other.Name).Concat(seen), original);
            seen.Add(sequence.Name);
            renames.Add($"'{original}' as '{sequence.Name}'");
        }
        return renames.Count == 0
            ? null
            : $"This file has sequences with the same name, which can't be told apart. Shown as {string.Join(", ", renames)}; the file keeps its names until you edit it.";
    }

    /// <summary>
    /// Re-reads every source whose file (or, for a UV source, a texture its pixels come from) changed since it was loaded (or could not be read and now can), and raises
    /// <see cref="Changed"/> when any did. Returns whether any did.
    /// </summary>
    public bool ReloadChangedSources()
    {
        if (!SyncSources()) return false;
        Changed?.Invoke();
        return true;
    }

    /// <summary>True when <paramref name="source"/> is missing or could not be read.</summary>
    public bool IsSourceMissing(string source) => SourceChains(source) is null;

    /// <summary>The chains of <paramref name="source"/>, with pixel coordinates, or null when it is missing.</summary>
    public AnimationChainListSave? SourceChains(string source) =>
        _sources.TryGetValue(source, out var list) ? list : null;

    /// <summary>
    /// Adds the <c>.achx</c>/<c>.achj</c> files at <paramref name="absolutePaths"/> as sources, in one undo entry, stored
    /// relative to this file. Returns a message for each file refused: a file of another type (a <c>.seqj</c> included)
    /// or one that already is a source. The rest are still added.
    /// </summary>
    public IReadOnlyList<string> AddSources(IUndoManager undo, IEnumerable<string> absolutePaths)
    {
        var errors = new List<string>();
        var taken = Save.Sources.Select(SourcePath).ToHashSet();
        var added = new List<FilePath>();
        foreach (var file in absolutePaths.Select(path => new FilePath(path)))
        {
            if (file.Extension is not ("achx" or "achj"))
                errors.Add($"{file.NoPath} can't be a source. Only .achx and .achj files can.");
            else if (!taken.Add(file))
                errors.Add($"{file.NoPath} is already in the library.");
            else
                added.Add(file);
        }
        if (added.Count == 0) return errors;

        string description = SequenceLabel.OneOrMany("Add", "Source", added.Select(file => file.NoPath).ToList());
        var folder = Path.GetDirectoryContainingThis();
        Edit(undo, description, save => save.Sources.AddRange(added.Select(file => file.RelativeTo(folder))));
        return errors;
    }

    /// <summary>
    /// Removes <paramref name="source"/> from the library. Returns why it was refused (a chain on the timeline still
    /// uses it), or null.
    /// </summary>
    public string? RemoveSource(IUndoManager undo, string source)
    {
        int uses = Save.Sequences.SelectMany(s => s.Tracks).SelectMany(t => t.Chains)
            .Count(reference => string.Equals(reference.Source, source, StringComparison.OrdinalIgnoreCase));
        if (uses > 0)
            return $"{source} is used by {Plural.Format(uses, "chain")} on the timeline. Remove those first.";
        Edit(undo, SequenceLabel.Named("Remove", "Source", new FilePath(source).NoPath), save => save.Sources.Remove(source));
        return null;
    }

    /// <summary>
    /// The absolute path of <paramref name="frame"/>'s texture. A relative texture name resolves against
    /// <paramref name="source"/>'s folder, since each source can sit in a different folder from this file.
    /// </summary>
    public string? ResolveTexturePath(string source, AnimationFrameSave frame)
    {
        if (string.IsNullOrEmpty(frame.TextureName)) return null;
        if (System.IO.Path.IsPathRooted(frame.TextureName)) return new FilePath(frame.TextureName).FullPath;
        string sourceFolder = SourcePath(source).GetDirectoryContainingThis().FullPath;
        return new FilePath(System.IO.Path.Combine(sourceFolder, frame.TextureName)).FullPath;
    }

    /// <summary>
    /// Adds an empty sequence. Without <paramref name="requestedName"/> the name is one no other sequence uses; a given name
    /// is used as is (the caller checks it is free). Returns the name.
    /// </summary>
    public string AddSequence(IUndoManager undo, string? requestedName = null)
    {
        string name = requestedName ?? NameGenerator.Unique(Save.Sequences.Select(s => s.Name), DefaultSequenceName);
        Edit(undo, SequenceLabel.Named("Add", "Sequence", name), save => save.Sequences.Add(new SequenceSave { Name = name }),
            selectBefore: SelectedSequence, selectAfter: Save.Sequences.Count);
        return name;
    }

    /// <summary>
    /// The indices of the sequences the list has selected, in selection order, primary included; just
    /// <see cref="SelectedSequence"/> when the selection holds nothing, and empty when nothing is selected. Delete,
    /// duplicate, copy and paste act on these.
    /// </summary>
    public IReadOnlyList<int> SelectedIndices
    {
        get
        {
            var indices = Selection.Names.Select(name => Save.Sequences.FindIndex(s => s.Name == name)).Where(index => index >= 0).ToList();
            if (indices.Count > 0) return indices;
            return SelectedSequence >= 0 && SelectedSequence < Save.Sequences.Count ? new[] { SelectedSequence } : Array.Empty<int>();
        }
    }

    // The valid, distinct indices in document order: the order a block of sequences is copied, pasted and inserted in.
    private List<int> InDocumentOrder(IEnumerable<int> indices) =>
        indices.Where(index => index >= 0 && index < Save.Sequences.Count).Distinct().OrderBy(index => index).ToList();

    // The selection an edit starts from: the given sequences in the order given, the primary kept when among them.
    private SequenceSelectionState SelectionOf(IEnumerable<int> indices)
    {
        var names = indices.Where(index => index >= 0 && index < Save.Sequences.Count).Distinct().Select(index => Save.Sequences[index].Name).ToList();
        return new SequenceSelectionState(names, Selection.Primary is { } primary && names.Contains(primary) ? primary : names.FirstOrDefault());
    }

    /// <summary>
    /// Inserts a deep copy of each given sequence, as one block in document order right after the last of them, each with
    /// the next free name, and selects the copies (the first is the primary), as one undo entry. A copy plays the copy of a
    /// sequence duplicated with it. Undo selects the originals again. Nothing is made, and the error says why, when a copy
    /// would play itself.
    /// </summary>
    public SequencePasteResult DuplicateSequences(IUndoManager undo, IReadOnlyList<int> indices, IReadOnlyList<string>? givenNames = null)
    {
        var ordered = InDocumentOrder(indices);
        if (ordered.Count == 0) return new SequencePasteResult(Array.Empty<string>(), Array.Empty<string>());
        var used = Save.Sequences.Select(s => s.Name).ToList();
        var names = new List<string>();
        foreach (int index in ordered)
        {
            string name = givenNames is not null && names.Count < givenNames.Count
                ? givenNames[names.Count]
                : NameGenerator.ForCopy(used, Save.Sequences[index].Name);
            names.Add(name);
            used.Add(name);
        }
        int insertAt = ordered[^1] + 1;
        string description = SequenceLabel.OneOrMany("Duplicate", "Sequence", ordered.Select(index => Save.Sequences[index].Name).ToList());
        var before = SelectionOf(indices);
        bool made = Edit(undo, description, save => save.Sequences.InsertRange(insertAt, Renamed(ordered.Select(index => save.Sequences[index]).ToList(), names)),
            stateBefore: before, stateAfter: new SequenceSelectionState(names, names[0]));
        return made
            ? new SequencePasteResult(names, Array.Empty<string>())
            : new SequencePasteResult(Array.Empty<string>(), new[] { $"Can't duplicate to {string.Join(", ", names.Select(n => $"\"{n}\""))}: that would make the sequences play each other in a loop." });
    }

    /// <summary>
    /// The clipboard text for the given sequences, in document order whatever order they are given in (see
    /// <see cref="SequenceClipboard"/>).
    /// </summary>
    public string CopySequences(IReadOnlyList<int> indices)
    {
        var ordered = InDocumentOrder(indices);
        if (ordered.Count == 0) throw new ArgumentException("There is no sequence to copy.", nameof(indices));
        return SequenceClipboard.Write(ordered.Select(index => Save.Sequences[index]).ToList(), Path.GetDirectoryContainingThis().FullPath);
    }

    /// <summary>
    /// Pastes copied sequences as one block, in the order copied, after the last selected sequence (at the end when none is
    /// selected), each with a free name, and selects the pasted set (the first is the primary). A pasted sequence plays the
    /// pasted copy of a sequence copied with it. The sources they use join this file's source list when not already there,
    /// all as one undo entry.
    /// </summary>
    /// <param name="insertAtSlot">Where the block goes instead, 0 to the number of sequences.</param>
    public SequencePasteResult PasteSequences(IUndoManager undo, SequenceClipboardContent content, int? insertAtSlot = null)
    {
        if (content.Sequences.Count == 0) return new SequencePasteResult(Array.Empty<string>(), Array.Empty<string>());
        var selected = SelectedIndices;
        int insertAt = insertAtSlot ?? (selected.Count > 0 ? selected.Max() : Save.Sequences.Count - 1) + 1;
        var used = Save.Sequences.Select(s => s.Name).ToList();
        var names = new List<string>();
        foreach (var sequence in content.Sequences)
        {
            string name = NameGenerator.ForCopy(used, string.IsNullOrWhiteSpace(sequence.Name) ? DefaultSequenceName : sequence.Name.Trim());
            names.Add(name);
            used.Add(name);
        }
        string description = SequenceLabel.OneOrMany("Paste", "Sequence", names);
        var errors = new List<string>();
        var folder = Path.GetDirectoryContainingThis();
        if (ClosesCycle(save => save.Sequences.InsertRange(insertAt, Renamed(content.Sequences, names))))
            return new SequencePasteResult(Array.Empty<string>(),
                new[] { $"Can't paste {string.Join(", ", names.Select(n => $"\"{n}\""))}: that would make the sequences play each other in a loop." });
        var before = SelectionOf(selected);
        Edit(undo, description, save =>
        {
            var pasted = Renamed(content.Sequences, names);
            MergeSources(save, pasted.SelectMany(sequence => sequence.Tracks).SelectMany(track => track.Chains), folder, errors);
            save.Sequences.InsertRange(insertAt, pasted);
        }, stateBefore: before, stateAfter: new SequenceSelectionState(names, names[0]));
        return new SequencePasteResult(names, errors);
    }

    /// <summary>
    /// Deep copies of <paramref name="sequences"/> named <paramref name="names"/>. A reference to a sequence copied in the
    /// same operation plays its copy, at every level; a reference to any other sequence keeps its target.
    /// </summary>
    private static List<SequenceSave> Renamed(IReadOnlyList<SequenceSave> sequences, IReadOnlyList<string> names)
    {
        var copies = sequences.Select(SequenceClipboard.Clone).ToList();
        var newName = new Dictionary<string, string>();
        for (int i = 0; i < copies.Count; i++)
        {
            newName.TryAdd(copies[i].Name, names[i]);
            copies[i].Name = names[i];
        }
        foreach (var reference in copies.SelectMany(copy => copy.Tracks).SelectMany(track => track.References ?? []))
            if (newName.TryGetValue(reference.Sequence, out var renamed))
                reference.Sequence = renamed;
        return copies;
    }

    /// <summary>The clipboard text for the given chains of <paramref name="sequence"/>, in document order (see <see cref="TimelineClipboard"/>).</summary>
    public string CopyChains(int sequence, IReadOnlyList<TimelineChainId> chains)
    {
        var tracks = Save.Sequences[sequence].Tracks;
        var ordered = chains.Distinct().OrderBy(id => id.Track).ThenBy(id => id.Chain).ToList();
        return TimelineClipboard.WriteChains(
            ordered.Select(id => new CopiedChain(tracks[id.Track].Chains[id.Chain], tracks[id.Track], id.Track)).ToList(),
            Path.GetDirectoryContainingThis().FullPath);
    }

    /// <summary>The clipboard text for the given tracks of <paramref name="sequence"/>, top lane first.</summary>
    public string CopyTracks(int sequence, IReadOnlyList<int> tracks) =>
        TimelineClipboard.WriteTracks(tracks.Distinct().OrderBy(track => track).Select(track => Save.Sequences[sequence].Tracks[track]).ToList(),
            Path.GetDirectoryContainingThis().FullPath);

    /// <summary>
    /// Pastes copied chains into <paramref name="sequence"/>, the earliest at <paramref name="time"/> seconds and the rest keeping
    /// their distance from it. Which track each lands on depends on <paramref name="selectedTrack"/>:
    /// with none, every chain goes back to the track it came from, found by name (a track the sequence lacks is made on top, in
    /// front, with the copied track's visibility); with one, the first copied chain's track (the topmost lane copied
    /// from) is that track and each other copied track keeps its lane distance from it, a lane the sequence does not have
    /// yet being made at the end, one per copied track, with that track's settings. An envelope without track information
    /// puts everything on the selected track, else on the track named like the first chain's, else on a new one. The sources
    /// the chains use join this file's source list when not already there, all as one undo entry.
    /// </summary>
    public TimelinePasteResult PasteChains(IUndoManager undo, int sequence, TimelineClipboardContent content, int? selectedTrack, double time)
    {
        if (content.Chains.Count == 0) return TimelinePasteResult.Empty;
        var tracks = Save.Sequences[sequence].Tracks;
        bool legacy = content.SourceTracks.Count == 0;
        // An envelope with no track information is one track, the first chain's; every chain is on it.
        var sourceTracks = legacy
            ? new[] { new CopiedTrack(string.IsNullOrWhiteSpace(content.TrackName) ? DefaultTrackName : content.TrackName, 0, true) }
            : content.SourceTracks;
        int ChainTrack(int chain) => legacy ? 0 : content.ChainTracks[chain];

        // For each source track: the existing track it lands on, or null for one to be made.
        var landing = new int?[sourceTracks.Count];
        int? anchor = selectedTrack is { } selected && selected >= 0 && selected < tracks.Count ? selected : null;
        for (int i = 0; i < sourceTracks.Count; i++)
        {
            if (anchor is { } start)
            {
                int lane = start + sourceTracks[i].Lane - sourceTracks[0].Lane;
                landing[i] = lane < tracks.Count ? lane : null;
            }
            else
            {
                int byName = tracks.FindIndex(track => track.Name == sourceTracks[i].Name);
                landing[i] = byName >= 0 ? byName : null;
            }
        }
        // A track plays chains or a sequence, never both (the file would not load).
        var playsSequence = landing.OfType<int>().Distinct().Where(lane => tracks[lane].References is not null).ToList();
        if (playsSequence.Count > 0)
        {
            return TimelinePasteResult.Empty with
            {
                Errors = playsSequence.Select(lane =>
                    $"Can't paste chains on track \"{tracks[lane].Name}\": it plays a sequence. Select a track that plays chains.").ToList(),
            };
        }
        string firstName = landing[ChainTrack(0)] is { } existing ? tracks[existing].Name : sourceTracks[ChainTrack(0)].Name;
        string description = content.Chains.Count == 1
            ? $"Paste '{content.Chains[0].Chain}' on '{firstName}'"
            : SequenceLabel.Counted("Paste", content.Chains.Count, "Chain");

        var errors = new List<string>();
        var made = new List<TimelineChainId>();
        var folder = Path.GetDirectoryContainingThis();
        Edit(undo, description, save =>
        {
            var destination = save.Sequences[sequence].Tracks;
            var target = new int[sourceTracks.Count];
            // Without a selected track, a missing track is a new track like any other: it goes on top (index 0, in front),
            // in the copied lane order, which moves every existing track down by the number made. With a selected track the
            // copied lanes continue below it, so lanes past the last track are made at the end to keep their distances.
            bool atFront = anchor is null;
            int madeAtFront = 0;
            int shift = atFront ? landing.Count(lane => lane is null) : 0;
            for (int i = 0; i < sourceTracks.Count; i++)
            {
                if (landing[i] is { } index)
                {
                    target[i] = index + shift;
                    continue;
                }
                var source = sourceTracks[i];
                var newTrack = new SequenceTrackSave
                {
                    Name = NameGenerator.Unique(destination.Select(t => t.Name), source.Name),
                    Visible = source.Visible,
                    Continuous = source.Continuous,
                };
                if (atFront)
                {
                    destination.Insert(madeAtFront, newTrack);
                    target[i] = madeAtFront++;
                }
                else
                {
                    destination.Add(newTrack);
                    target[i] = destination.Count - 1;
                }
            }
            var pasted = TimelineClipboard.CloneChains(content.Chains);
            MergeSources(save, pasted, folder, errors);
            for (int i = 0; i < pasted.Count; i++)
            {
                pasted[i].Start += Math.Max(0, time);
                var chains = destination[target[ChainTrack(i)]].Chains;
                chains.Add(pasted[i]);
                made.Add(new TimelineChainId(target[ChainTrack(i)], chains.Count - 1));
            }
        });
        return new TimelinePasteResult(made, Array.Empty<int>(), errors);
    }

    /// <summary>
    /// Pastes copied tracks into <paramref name="sequence"/> directly in front of track <paramref name="selectedTrack"/> (the
    /// topmost selected one; on top, in front of every track, when it is null or not a track), in copied order, each with a free
    /// name. Their sources join this file's source list as <see cref="PasteChains"/> does, all as one undo entry.
    /// </summary>
    public TimelinePasteResult PasteTracks(IUndoManager undo, int sequence, TimelineClipboardContent content, int? selectedTrack, int? insertAtSlot = null)
    {
        if (content.Tracks.Count == 0) return TimelinePasteResult.Empty;
        string host = Save.Sequences[sequence].Name;
        var cycling = content.Tracks.Where(track => (track.References ?? []).Any(r => SequenceReferences.WouldCycle(Save.Sequences, host, r.Sequence))).ToList();
        if (cycling.Count > 0)
        {
            return TimelinePasteResult.Empty with
            {
                Errors = cycling.Select(track => $"Can't paste track \"{track.Name}\": \"{host}\" would play itself through \"{track.References!.First(r => SequenceReferences.WouldCycle(Save.Sequences, host, r.Sequence)).Sequence}\".").ToList(),
            };
        }
        var tracks = Save.Sequences[sequence].Tracks;
        int insertAt = insertAtSlot ?? (selectedTrack is { } selected && selected >= 0 && selected < tracks.Count ? selected : 0);
        var used = tracks.Select(t => t.Name).ToList();
        var names = new List<string>();
        foreach (var track in content.Tracks)
        {
            string name = NameGenerator.ForCopy(used, string.IsNullOrWhiteSpace(track.Name) ? DefaultTrackName : track.Name.Trim());
            names.Add(name);
            used.Add(name);
        }
        string description = SequenceLabel.OneOrMany("Paste", "Track", names);
        var errors = new List<string>();
        var folder = Path.GetDirectoryContainingThis();
        Edit(undo, description, save =>
        {
            var pasted = TimelineClipboard.CloneTracks(content.Tracks);
            for (int i = 0; i < pasted.Count; i++) pasted[i].Name = names[i];
            MergeSources(save, pasted.SelectMany(track => track.Chains), folder, errors);
            save.Sequences[sequence].Tracks.InsertRange(insertAt, pasted);
        }, trackBefore: selectedTrack, trackAfter: insertAt);
        return new TimelinePasteResult(Array.Empty<TimelineChainId>(), Enumerable.Range(insertAt, names.Count).ToList(), errors);
    }

    /// <summary>
    /// Copies the given chains onto the tracks they are on, shifted so the earliest copy starts at the latest end of the
    /// selection (a missing chain counts as <see cref="TimelineLayout.MissingLength"/> long): they land right after what was
    /// selected and keep their distances from each other. One undo entry.
    /// </summary>
    public TimelinePasteResult DuplicateChains(IUndoManager undo, int sequence, IReadOnlyList<TimelineChainId> chains)
    {
        var ids = chains.Distinct().OrderBy(id => id.Track).ThenBy(id => id.Chain).ToList();
        if (ids.Count == 0) return TimelinePasteResult.Empty;
        var tracks = Save.Sequences[sequence].Tracks;
        var blocks = TimelineLayout.Blocks(Save.Sequences[sequence], CycleLength);
        var selected = ids.Select(id => blocks.First(block => block.Track == id.Track && block.Chain == id.Chain)).ToList();
        double shift = TimelineDuplicate.Shift(selected);
        string description = ids.Count == 1
            ? $"Duplicate '{tracks[ids[0].Track].Chains[ids[0].Chain].Chain}'"
            : SequenceLabel.Counted("Duplicate", ids.Count, "Chain");
        // Copies are appended to their track in order, so each lands after the chains the track has now and the copies before it.
        var appended = new Dictionary<int, int>();
        var made = new List<TimelineChainId>();
        foreach (var id in ids)
        {
            int already = appended.GetValueOrDefault(id.Track);
            made.Add(new TimelineChainId(id.Track, tracks[id.Track].Chains.Count + already));
            appended[id.Track] = already + 1;
        }
        Edit(undo, description, save =>
        {
            var destination = save.Sequences[sequence].Tracks;
            foreach (var id in ids)
            {
                var copy = TimelineClipboard.CloneChains(new[] { destination[id.Track].Chains[id.Chain] })[0];
                copy.Start += shift;
                destination[id.Track].Chains.Add(copy);
            }
        });
        return new TimelinePasteResult(made, Array.Empty<int>(), Array.Empty<string>());
    }

    /// <summary>Copies the given tracks, with their chains, as a block directly in front of the topmost of them (their relative order kept), each with a free name. One undo entry. Refused, with the reason as an error, when a track plays a sequence that plays this one.</summary>
    public TimelinePasteResult DuplicateTracks(IUndoManager undo, int sequence, IReadOnlyList<int> tracks)
    {
        var indices = tracks.Distinct().OrderBy(track => track).ToList();
        if (indices.Count == 0) return TimelinePasteResult.Empty;
        var existing = Save.Sequences[sequence].Tracks;
        int insertAt = indices[0];
        var used = existing.Select(t => t.Name).ToList();
        var names = new List<string>();
        foreach (int index in indices)
        {
            string name = NameGenerator.ForCopy(used, existing[index].Name);
            names.Add(name);
            used.Add(name);
        }
        string description = SequenceLabel.OneOrMany("Duplicate", "Track", indices.Select(index => existing[index].Name).ToList());
        bool made = Edit(undo, description, save =>
        {
            var destination = save.Sequences[sequence].Tracks;
            var copies = TimelineClipboard.CloneTracks(indices.Select(index => destination[index]).ToList());
            for (int i = 0; i < copies.Count; i++) copies[i].Name = names[i];
            destination.InsertRange(insertAt, copies);
        }, trackBefore: indices[0], trackAfter: insertAt);
        if (!made)
        {
            return TimelinePasteResult.Empty with
            {
                Errors = new[] { $"Can't duplicate {string.Join(", ", indices.Select(index => $"\"{existing[index].Name}\""))}: that would make the sequences play each other in a loop." },
            };
        }
        return new TimelinePasteResult(Array.Empty<TimelineChainId>(), Enumerable.Range(insertAt, names.Count).ToList(), Array.Empty<string>());
    }

    /// <summary>
    /// Points each pasted reference at its source as <paramref name="save"/> writes it, and lists a source the file does not
    /// have yet. The references' sources arrive as absolute paths. A source already listed (in any case) is reused, a file that
    /// can't be a source (another type, or this file) is kept as a reference the library shows as missing and reported once in
    /// <paramref name="errors"/>. Shared by every paste, so they agree on what a pasted source becomes.
    /// </summary>
    private void MergeSources(SequenceListSave save, IEnumerable<SequenceChainReferenceSave> references, FilePath folder, List<string> errors)
    {
        // Each source as this file writes it, keyed by where it points.
        var listed = new Dictionary<FilePath, string>();
        foreach (string source in save.Sources)
            listed.TryAdd(SourcePath(source), source);
        var refused = new HashSet<FilePath>();
        foreach (var reference in references.Where(reference => reference.Source.Length > 0))
        {
            var file = new FilePath(SequenceClipboard.AbsolutePath(folder.FullPath, reference.Source));
            if (!listed.TryGetValue(file, out string? written))
            {
                written = file.RelativeTo(folder);
                if (file.Extension is not ("achx" or "achj") || file == Path)
                {
                    if (refused.Add(file)) errors.Add($"{file.NoPath} can't be a source. Only .achx and .achj files can.");
                }
                else
                {
                    save.Sources.Add(written);
                    listed[file] = written;
                }
            }
            reference.Source = written;
        }
    }

    /// <summary>
    /// Renames the sequence at <paramref name="index"/>. Returns why it was refused, or null. Undo and redo select the
    /// renamed sequence; the rename itself does too, unless <paramref name="keepSelection"/> is set, for a rename
    /// committed by a click on another row, which must stay selected.
    /// </summary>
    public string? RenameSequence(IUndoManager undo, int index, string name, bool keepSelection = false)
    {
        name = name.Trim();
        string oldName = Save.Sequences[index].Name;
        if (name.Length == 0) return "A sequence needs a name.";
        if (name == oldName) return null;
        if (Save.Sequences.Where((_, i) => i != index).Any(s => s.Name == name))
            return $"A sequence named \"{name}\" already exists.";
        void Rename(SequenceListSave save)
        {
            save.Sequences[index].Name = name;
            // Tracks that play it follow the rename, so the reference does not go dangling.
            foreach (var playing in save.Sequences.SelectMany(s => s.Tracks).SelectMany(t => t.References ?? []).Where(r => r.Sequence == oldName))
                playing.Sequence = name;
        }
        // A reference already naming the new name (left dangling by an edit outside the editor) would start playing it.
        if (ClosesCycle(Rename))
            return $"Can't rename \"{oldName}\" to \"{name}\": that would make the sequences play each other in a loop.";
        Edit(undo, SequenceLabel.Renamed("Sequence", oldName, name), Rename, selectBefore: index, selectAfter: index, selectOnDo: !keepSelection, renamed: (oldName, name));
        return null;
    }

    /// <summary>
    /// Deletes the given sequences as one undo entry. The survivor that takes the first deleted one's place is selected
    /// (the last one when they were at the end; nothing when none is left); undo puts every sequence back at its position
    /// with the selection it had.
    /// </summary>
    public void DeleteSequences(IUndoManager undo, IReadOnlyList<int> indices)
    {
        var doomed = InDocumentOrder(indices);
        if (doomed.Count == 0) return;
        var survivors = Save.Sequences.Where((_, index) => !doomed.Contains(index)).Select(s => s.Name).ToList();
        int next = Math.Min(doomed[0], survivors.Count - 1);
        var after = next < 0
            ? new SequenceSelectionState(Array.Empty<string>(), null)
            : new SequenceSelectionState(new[] { survivors[next] }, survivors[next]);
        string description = SequenceLabel.OneOrMany("Delete", "Sequence", doomed.Select(index => Save.Sequences[index].Name).ToList());
        var before = SelectionOf(indices);
        // Highest index first, so earlier removals do not move the ones still to go.
        Edit(undo, description, save => doomed.AsEnumerable().Reverse().ToList().ForEach(save.Sequences.RemoveAt),
            stateBefore: before, stateAfter: after);
    }

    /// <summary>
    /// Moves the given sequences as one block to the gap <paramref name="slot"/> (0 above the first row, the sequence
    /// count below the last), keeping their relative order, as one undo entry. The selection and its primary stay (the
    /// document's selected index follows the primary by name); undo puts back the order and the selection. Returns
    /// false, with no undo entry, when the drop changes nothing. See <see cref="SequenceReorder"/>.
    /// </summary>
    public bool MoveSequences(IUndoManager undo, IReadOnlyList<int> indices, int slot)
    {
        if (SequenceReorder.Plan(Save.Sequences.Count, indices, slot) is not { } plan) return false;
        var moved = InDocumentOrder(indices);
        string description = SequenceLabel.OneOrMany("Move", "Sequence", moved.Select(index => Save.Sequences[index].Name).ToList());
        var after = SelectionOf(indices);
        Edit(undo, description, save =>
        {
            var reordered = plan.Order.Select(old => save.Sequences[old]).ToList();
            save.Sequences.Clear();
            save.Sequences.AddRange(reordered);
        }, stateBefore: Selection.State, stateAfter: after);
        return true;
    }

    /// <summary>
    /// Orders the sequences by name, ignoring case (a stable sort, as the ANIMATIONS tree's Sort Animations Alphabetically), as one
    /// undo entry. The selection and its primary stay (by name); undo puts back the order and the selection. Returns false, with
    /// no undo entry, when they are already in that order.
    /// </summary>
    public bool SortSequences(IUndoManager undo)
    {
        static List<SequenceSave> Sorted(SequenceListSave save) =>
            save.Sequences.OrderBy(sequence => sequence.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        if (Sorted(Save).Select(s => s.Name).SequenceEqual(Save.Sequences.Select(s => s.Name))) return false;
        var selection = SelectionOf(SelectedIndices);
        Edit(undo, "Sort Sequences Alphabetically", save =>
        {
            var sorted = Sorted(save);
            save.Sequences.Clear();
            save.Sequences.AddRange(sorted);
        }, stateBefore: selection, stateAfter: selection);
        return true;
    }

    /// <summary>
    /// Moves the library sources at <paramref name="indices"/> (into <see cref="SequenceListSave.Sources"/>) to gap
    /// <paramref name="slot"/> as one block, as one undo entry. Returns false when the drop changes nothing.
    /// </summary>
    public bool MoveSources(IUndoManager undo, IReadOnlyList<int> indices, int slot)
    {
        if (SequenceReorder.Plan(Save.Sources.Count, indices, slot) is not { } plan) return false;
        var moved = indices.Where(index => index >= 0 && index < Save.Sources.Count).Distinct().OrderBy(index => index).ToList();
        string description = SequenceLabel.OneOrMany("Move", "Source", moved.Select(index => new FilePath(Save.Sources[index]).NoPath).ToList());
        Edit(undo, description, save =>
        {
            var reordered = plan.Order.Select(old => save.Sources[old]).ToList();
            save.Sources.Clear();
            save.Sources.AddRange(reordered);
        });
        return true;
    }

    /// <summary>Sets whether sequence <paramref name="index"/> restarts at 0 once it ends.</summary>
    public void SetLoop(IUndoManager undo, int index, bool loop)
    {
        string name = Save.Sequences[index].Name;
        Edit(undo, SequenceLabel.Toggled("Loop", loop, SequenceLabel.Quoted(name)), save => save.Sequences[index].Loop = loop);
    }

    /// <summary>The chain <paramref name="reference"/> points at, or null when its source or chain is missing.</summary>
    /// <summary>The unit of the frame lengths in the source file <paramref name="source"/> (seconds when it is missing).</summary>
    public FrameLengthUnit UnitOfSource(string source) => FrameLengthUnit.Of(SourceChains(source));

    /// <inheritdoc/>
    public FrameLengthUnit UnitOf(SequenceChainReferenceSave reference) => UnitOfSource(reference.Source);

    public AnimationChainSave? FindChain(SequenceChainReferenceSave reference) =>
        SourceChains(reference.Source)?.AnimationChains.FirstOrDefault(chain => chain.Name == reference.Chain);

    /// <summary>
    /// Where <paramref name="reference"/>'s chain is defined: the absolute path of its source file, or an error message
    /// when the source can't be read or has no such chain. Exactly one of the two is non-null. A reference with an
    /// empty <see cref="SequenceChainReferenceSave.Chain"/> locates just the source file.
    /// </summary>
    public (string? Path, string? Error) LocateDefinition(SequenceChainReferenceSave reference)
    {
        if (IsSourceMissing(reference.Source)) return (null, $"{reference.Source} is missing or could not be read.");
        if (reference.Chain.Length > 0 && FindChain(reference) is null) return (null, $"{reference.Source} has no chain named \"{reference.Chain}\".");
        return (SourcePath(reference.Source).FullPath, null);
    }

    /// <summary>
    /// Seconds of one playback cycle of <paramref name="reference"/>'s chain (twice its length for ping-pong), or null
    /// when the chain is missing or has no frames.
    /// </summary>
    public double? CycleLength(SequenceChainReferenceSave reference) => ChainClock.CycleLength(FindChain(reference), UnitOf(reference));

    /// <summary>
    /// The block's length in seconds as shown and edited: <see cref="SequenceChainReferenceSave.Length"/> when set, else
    /// one cycle of the chain (rounded to 1e-6 s, so summed float frame lengths show and edit as 0.5, not 0.500000007),
    /// else 0 for a missing chain.
    /// </summary>
    public double ChainLength(SequenceChainReferenceSave reference) => reference.Length ?? Math.Round(CycleLength(reference) ?? 0, 6);

    /// <summary>
    /// A reference clip's length in seconds as shown and edited: <see cref="SequenceReferenceSave.Length"/> when set, else
    /// one run of the target (0 when it is missing).
    /// </summary>
    public double ClipLength(SequenceReferenceSave reference) =>
        reference.Length ?? Math.Round(SequenceLength(Save.Sequences.FindIndex(s => s.Name == reference.Sequence)), 6);

    /// <summary>
    /// Adds <paramref name="chain"/> of <paramref name="source"/> at <paramref name="start"/> seconds on track
    /// <paramref name="track"/> of sequence <paramref name="sequence"/>, for <paramref name="length"/> seconds (null: one
    /// cycle, following the chain). A null track adds a new track named after the chain, as the first track (index 0),
    /// so it is drawn in front. The caller selects the placed chain. Returns why it was refused (the track plays a
    /// sequence), or null.
    /// </summary>
    public string? PlaceChain(IUndoManager undo, int sequence, int? track, string source, string chain, double start, double? length = null)
    {
        var reference = new SequenceChainReferenceSave { Source = source, Chain = chain, Start = Math.Max(0, start), Length = length };
        if (track is { } index)
        {
            string trackName = Save.Sequences[sequence].Tracks[index].Name;
            if (Save.Sequences[sequence].Tracks[index].References is not null)
                return $"Can't add a chain to track \"{trackName}\": it plays a sequence. Select a track that plays chains.";
            Edit(undo, $"Add '{chain}' to '{trackName}'", save => save.Sequences[sequence].Tracks[index].Chains.Add(reference));
            return null;
        }
        string name = NameGenerator.Unique(Save.Sequences[sequence].Tracks.Select(t => t.Name), chain);
        Edit(undo, SequenceLabel.Named("Add", "Track", name), save =>
        {
            var tracks = save.Sequences[sequence].Tracks;
            tracks.Insert(0, new SequenceTrackSave { Name = name, Chains = { reference } });
        });
        return null;
    }

    /// <summary>
    /// Whether sequence <paramref name="sequence"/> may play the sequence called <paramref name="target"/>: it exists and
    /// playing it would not close a cycle (itself, or a sequence that plays this one, directly or not).
    /// </summary>
    public bool CanReference(int sequence, string target) =>
        sequence >= 0 && sequence < Save.Sequences.Count && SequenceReferences.Find(Save.Sequences, target) is not null
        && !SequenceReferences.WouldCycle(Save.Sequences, Save.Sequences[sequence].Name, target);

    /// <summary>The names of the sequences sequence <paramref name="sequence"/> may play (<see cref="CanReference"/>), in file order. The menu lists exactly these.</summary>
    public IReadOnlyList<string> ReferenceCandidates(int sequence) =>
        Save.Sequences.Select(s => s.Name).Where(name => CanReference(sequence, name)).ToList();

    /// <summary>
    /// Adds a track to sequence <paramref name="sequence"/> that plays the sequence <paramref name="target"/>, in the gap
    /// <paramref name="slot"/> (as <see cref="TrackReorder.SlotAt"/> numbers them; 0 is the front, the default), named after the target,
    /// with one cycle starting at <paramref name="start"/> seconds. One undo entry; the new track
    /// is selected. Returns why it was refused (no such sequence, or it would play itself through a cycle), or null.
    /// </summary>
    public string? AddSequenceReference(IUndoManager undo, int sequence, string target, double start, int slot = 0)
    {
        slot = Math.Clamp(slot, 0, Save.Sequences[sequence].Tracks.Count);
        if (SequenceReferences.Find(Save.Sequences, target) is null) return $"There is no sequence named \"{target}\".";
        if (!CanReference(sequence, target))
            return $"\"{Save.Sequences[sequence].Name}\" cannot play \"{target}\": that would make the sequences play each other in a loop.";
        string name = NameGenerator.Unique(Save.Sequences[sequence].Tracks.Select(t => t.Name), target);
        double at = double.IsFinite(start) ? Math.Max(0, start) : 0;
        Edit(undo, SequenceLabel.Named("Add", "Reference", target), save =>
            save.Sequences[sequence].Tracks.Insert(slot, new SequenceTrackSave
            {
                Name = name,
                References = [new SequenceReferenceSave { Sequence = target, Start = at }],
            }), trackAfter: slot);
        return null;
    }

    private SequenceReferenceSave? ClipAt(int sequence, int track, int clip) =>
        Save.Sequences[sequence].Tracks[track].References is { } clips && clip >= 0 && clip < clips.Count ? clips[clip] : null;

    /// <summary>
    /// Appends a clip playing <paramref name="target"/> at <paramref name="start"/> seconds to the reference track
    /// <paramref name="track"/> of sequence <paramref name="sequence"/> (a null <paramref name="length"/> is one run of the target; its clips are in list order, <see cref="SequenceTimeline.OrderedClips"/> orders them by start). One undo entry;
    /// the clip is selected through the track. Returns why it was refused (not a reference track, no such sequence, or it
    /// would close a cycle), or null.
    /// </summary>
    public string? AddReferenceClip(IUndoManager undo, int sequence, int track, string target, double start, double? length = null)
    {
        if (Save.Sequences[sequence].Tracks[track].References is null) return "That track does not play a sequence.";
        if (SequenceReferences.Find(Save.Sequences, target) is null) return $"There is no sequence named \"{target}\".";
        if (!CanReference(sequence, target))
            return $"\"{Save.Sequences[sequence].Name}\" cannot play \"{target}\": that would make the sequences play each other in a loop.";
        double at = double.IsFinite(start) ? Math.Max(0, start) : 0;
        string name = Save.Sequences[sequence].Tracks[track].Name;
        Edit(undo, SequenceLabel.Named("Add", "Reference", target) + $" to '{name}'",
            save => save.Sequences[sequence].Tracks[track].References!.Add(new SequenceReferenceSave { Sequence = target, Start = at, Length = length }),
            trackAfter: track);
        return null;
    }

    /// <summary>Removes clip <paramref name="clip"/> (a list index) of a reference track. The track stays, possibly empty. Returns why it was refused, or null.</summary>
    public string? DeleteReferenceClip(IUndoManager undo, int sequence, int track, int clip)
    {
        if (ClipAt(sequence, track, clip) is not { } playing) return "That track has no such clip.";
        string name = Save.Sequences[sequence].Tracks[track].Name;
        Edit(undo, $"Delete '{playing.Sequence}' from '{name}'", save => save.Sequences[sequence].Tracks[track].References!.RemoveAt(clip),
            trackAfter: track);
        return null;
    }

    /// <summary>Moves clip <paramref name="clip"/> (a list index) of a reference track to <paramref name="start"/> seconds. Returns why it was refused (not a reference, negative or not a number), or null.</summary>
    public string? SetReferenceStart(IUndoManager undo, int sequence, int track, double start, int clip = 0)
    {
        if (ClipAt(sequence, track, clip) is null) return "That track does not play a sequence.";
        if (!double.IsFinite(start) || start < 0) return "Start must be 0 or more.";
        string name = Save.Sequences[sequence].Tracks[track].Name;
        Edit(undo, $"Set Start of '{name}' to {Format(start)}",
            save => save.Sequences[sequence].Tracks[track].References![clip].Start = start,
            coalesceGroup: $"refstart:{sequence}:{track}:{clip}");
        return null;
    }

    /// <summary>Sets clip <paramref name="clip"/>'s length in seconds. Returns why it was refused (not a reference, zero, negative or not a number), or null.</summary>
    public string? SetReferenceLength(IUndoManager undo, int sequence, int track, double length, int clip = 0)
    {
        if (ClipAt(sequence, track, clip) is null) return "That track does not play a sequence.";
        if (!double.IsFinite(length) || length <= 0) return LengthRefusal;
        string name = Save.Sequences[sequence].Tracks[track].Name;
        Edit(undo, $"Set Length of '{name}' to {Format(length)}",
            save => save.Sequences[sequence].Tracks[track].References![clip].Length = length,
            coalesceGroup: $"reflength:{sequence}:{track}:{clip}");
        return null;
    }

    /// <summary>
    /// Unsets clip <paramref name="clip"/>'s length, so it plays one run of its target and follows edits to it. Does nothing
    /// when it is already unset. Returns why it was refused (not a reference), or null.
    /// </summary>
    public string? ClearReferenceLength(IUndoManager undo, int sequence, int track, int clip = 0)
    {
        if (ClipAt(sequence, track, clip) is not { } reference) return "That track does not play a sequence.";
        if (reference.Length is null) return null;
        string name = Save.Sequences[sequence].Tracks[track].Name;
        Edit(undo, $"Clear Length of '{name}'", save => save.Sequences[sequence].Tracks[track].References![clip].Length = null);
        return null;
    }

    private const string LengthRefusal = "Length must be above 0.";

    /// <summary>
    /// Adds an empty track as the first track of sequence <paramref name="sequence"/> (index 0, so it is drawn in front of
    /// the rest), named <c>Track</c> (or <c>Track 2</c>, and so on, when that is taken), and selects it. Returns the name.
    /// A given <paramref name="requestedName"/> is used as is (the caller checks it is free) and <paramref name="slot"/>
    /// puts the track at that index instead of the front.
    /// </summary>
    public string AddTrack(IUndoManager undo, int sequence, string? requestedName = null, int slot = 0)
    {
        string name = requestedName ?? NameGenerator.Unique(Save.Sequences[sequence].Tracks.Select(t => t.Name), DefaultTrackName);
        slot = Math.Clamp(slot, 0, Save.Sequences[sequence].Tracks.Count);
        Edit(undo, SequenceLabel.Named("Add", "Track", name), save =>
        {
            var tracks = save.Sequences[sequence].Tracks;
            tracks.Insert(slot, new SequenceTrackSave { Name = name });
        }, trackAfter: slot);
        return name;
    }

    /// <summary>Removes chain reference <paramref name="chain"/> (an index into the track's list) from its track.</summary>
    public void DeleteChain(IUndoManager undo, int sequence, int track, int chain)
    {
        var owner = Save.Sequences[sequence].Tracks[track];
        Edit(undo, $"Remove '{owner.Chains[chain].Chain}' from '{owner.Name}'",
            save => save.Sequences[sequence].Tracks[track].Chains.RemoveAt(chain));
    }

    /// <summary>Removes the given chain references, wherever they sit, as one undo entry.</summary>
    public void DeleteChains(IUndoManager undo, int sequence, IReadOnlyList<TimelineChainId> chains)
    {
        var distinct = chains.Distinct().ToList();
        if (distinct.Count == 0) return;
        if (distinct.Count == 1)
        {
            DeleteChain(undo, sequence, distinct[0].Track, distinct[0].Chain);
            return;
        }
        Edit(undo, SequenceLabel.Counted("Remove", distinct.Count, "Chain"), save =>
        {
            var tracks = save.Sequences[sequence].Tracks;
            // Highest index first, so earlier removals do not move the ones still to go.
            foreach (var id in distinct.OrderByDescending(id => id.Chain))
                tracks[id.Track].Chains.RemoveAt(id.Chain);
        });
    }

    /// <summary>Removes the given tracks with their chains as one undo entry.</summary>
    public void DeleteTracks(IUndoManager undo, int sequence, IReadOnlyList<int> tracks)
    {
        var distinct = tracks.Distinct().ToList();
        if (distinct.Count == 0) return;
        if (distinct.Count == 1)
        {
            DeleteTrack(undo, sequence, distinct[0]);
            return;
        }
        Edit(undo, SequenceLabel.Counted("Delete", distinct.Count, "Track"), save =>
        {
            foreach (int track in distinct.OrderByDescending(track => track))
                save.Sequences[sequence].Tracks.RemoveAt(track);
        });
    }

    public void DeleteTrack(IUndoManager undo, int sequence, int track) =>
        Edit(undo, SequenceLabel.Named("Delete", "Track", Save.Sequences[sequence].Tracks[track].Name),
            save => save.Sequences[sequence].Tracks.RemoveAt(track));

    /// <summary>
    /// Renames a track. Returns why it was refused (empty, or another track of the sequence has the name), or null.
    /// The rename selects its sequence, unless <paramref name="keepSelection"/> is set, for a rename committed by a click
    /// on another sequence, which must stay selected (undo and redo still select the renamed one).
    /// </summary>
    public string? RenameTrack(IUndoManager undo, int sequence, int track, string name, bool keepSelection = false)
    {
        name = name.Trim();
        var tracks = Save.Sequences[sequence].Tracks;
        string oldName = tracks[track].Name;
        if (name.Length == 0) return "A track needs a name.";
        if (name == oldName) return null;
        if (tracks.Where((_, i) => i != track).Any(t => t.Name == name))
            return $"A track named \"{name}\" already exists.";
        Edit(undo, SequenceLabel.Renamed("Track", oldName, name), save => save.Sequences[sequence].Tracks[track].Name = name,
            selectOnDo: !keepSelection);
        return null;
    }

    /// <summary>
    /// Hides or shows a track: its <see cref="SequenceTrackSave.Visible"/> flag, which is saved in the file. A no-op
    /// (no undo entry) when the track already is that way.
    /// </summary>
    public void SetTrackVisible(IUndoManager undo, int sequence, int track, bool visible) =>
        Edit(undo, SequenceLabel.Named(visible ? "Show" : "Hide", "Track", Save.Sequences[sequence].Tracks[track].Name),
            save => save.Sequences[sequence].Tracks[track].Visible = visible);

    /// <summary>
    /// Sets <see cref="SequenceTrackSave.Continuous"/> on several tracks, as one undo entry; none when they all already
    /// have that value.
    /// </summary>
    public void SetTracksContinuous(IUndoManager undo, int sequence, IReadOnlyList<int> tracks, bool continuous)
    {
        var set = tracks.Distinct().OrderBy(track => track).ToList();
        if (set.Count == 0) return;
        var names = set.Select(index => Save.Sequences[sequence].Tracks[index].Name).ToList();
        string target = names.Count == 1 ? SequenceLabel.Quoted(names[0]) : SequenceLabel.Count(names.Count, "Track");
        Edit(undo, SequenceLabel.Toggled("Continuous", continuous, target), save =>
        {
            foreach (int index in set) save.Sequences[sequence].Tracks[index].Continuous = continuous;
        });
    }

    /// <summary>Shows every track of a sequence again, as one undo entry; none when all are already shown.</summary>
    public void ShowAllTracks(IUndoManager undo, int sequence) =>
        Edit(undo, "Show All Tracks", save =>
        {
            foreach (var track in save.Sequences[sequence].Tracks) track.Visible = true;
        });

    // ── Plural edits: the Inspector's fields applied to a multi-selection as ONE snapshot, so one undo entry ──

    /// <summary><see cref="SetTrackVisible"/> for several tracks, as one undo entry.</summary>
    public void SetTracksVisible(IUndoManager undo, int sequence, IReadOnlyList<int> tracks, bool visible)
    {
        var set = tracks.Distinct().OrderBy(track => track).ToList();
        if (set.Count == 0) return;
        Edit(undo, SequenceLabel.OneOrMany(visible ? "Show" : "Hide", "Track", set.Select(index => Save.Sequences[sequence].Tracks[index].Name).ToList()), save =>
        {
            foreach (int index in set) save.Sequences[sequence].Tracks[index].Visible = visible;
        });
    }

    /// <summary>
    /// <see cref="SetChainStart"/> for several chains: an absolute edit moves every chain to that start, a relative one
    /// shifts each from its own. Returns why it was refused (any chain would end up negative or not a number), or null;
    /// a refused edit changes none.
    /// </summary>
    public string? SetChainsStart(IUndoManager undo, int sequence, IReadOnlyList<TimelineChainId> chains, NumericEdit start)
    {
        var set = chains.Distinct().ToList();
        if (set.Count == 0) return null;
        var targets = set.Select(id => (id, value: (double)start.Apply((decimal)Save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain].Start))).ToList();
        if (targets.Any(t => !double.IsFinite(t.value) || t.value < 0)) return "Start must be 0 or more.";
        Edit(undo, $"Set Start of {ChainsNamed(sequence, set)}{ToText(start)}", save =>
        {
            foreach (var (id, value) in targets) save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain].Start = value;
        }, coalesceGroup: $"start:{sequence}:{ChainSetKey(set)}");
        return null;
    }

    /// <summary>
    /// <see cref="SetChainLength"/> for several chains; a relative edit ("+ 0.5") applies to each block's shown length
    /// (<see cref="ChainLength"/>). Refused (none changed) when any would end up zero, negative or not a number.
    /// </summary>
    public string? SetChainsLength(IUndoManager undo, int sequence, IReadOnlyList<TimelineChainId> chains, NumericEdit length)
    {
        var set = chains.Distinct().ToList();
        if (set.Count == 0) return null;
        var targets = set.Select(id => (id, value: (double)length.Apply((decimal)ChainLength(Save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain])))).ToList();
        if (targets.Any(t => !double.IsFinite(t.value) || t.value <= 0)) return LengthRefusal;
        Edit(undo, $"Set Length of {ChainsNamed(sequence, set)}{ToText(length)}", save =>
        {
            foreach (var (id, value) in targets) save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain].Length = value;
        }, coalesceGroup: $"length:{sequence}:{ChainSetKey(set)}");
        return null;
    }

    /// <summary>
    /// Unsets the length of every chain in <paramref name="chains"/>, so each plays one cycle of its chain and follows
    /// edits to it, in one undo entry. Chains already unset are left alone; none set adds no entry.
    /// </summary>
    public void ClearChainsLength(IUndoManager undo, int sequence, IReadOnlyList<TimelineChainId> chains)
    {
        var set = chains.Distinct().Where(id => Save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain].Length is not null).ToList();
        if (set.Count == 0) return;
        Edit(undo, $"Clear Length of {ChainsNamed(sequence, set)}", save =>
        {
            foreach (var id in set) save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain].Length = null;
        });
    }

    // An absolute edit says what it set; a relative one ("+ 4") has no single value to name.
    private static string ToText(NumericEdit edit) => edit.IsRelative ? "" : $" to {Format((double)edit.Apply(0m))}";

    private static string ChainSetKey(IEnumerable<TimelineChainId> set) =>
        string.Join(",", set.OrderBy(id => id.Track).ThenBy(id => id.Chain).Select(id => $"{id.Track}.{id.Chain}"));

    // One track by name ('Body'), several by count (3 Tracks), as the other plural labels do.
    private string TracksNamed(int sequence, IReadOnlyList<int> set) => set.Count == 1
        ? SequenceLabel.Quoted(Save.Sequences[sequence].Tracks[set[0]].Name)
        : SequenceLabel.Count(set.Count, "Track");

    private string ChainsNamed(int sequence, IReadOnlyList<TimelineChainId> set) => set.Count == 1
        ? SequenceLabel.Quoted(Save.Sequences[sequence].Tracks[set[0].Track].Chains[set[0].Chain].Chain)
        : SequenceLabel.Count(set.Count, "Chain");

    /// <summary>
    /// Moves track <paramref name="from"/> of sequence <paramref name="sequence"/> to the gap <paramref name="slot"/>
    /// (0 above the first lane, the track count below the last) as one undo entry. Lane order is draw order (the top
    /// lane is in front, the bottom lane at the back), so nothing but the list order changes. Returns the track's new index, or null when the drop
    /// changes nothing.
    /// </summary>
    public int? MoveTrack(IUndoManager undo, int sequence, int from, int slot)
    {
        var tracks = Save.Sequences[sequence].Tracks;
        if (TrackReorder.TargetLane(from, slot) is not { } to) return null;
        Edit(undo, SequenceLabel.Named("Move", "Track", tracks[from].Name), save =>
        {
            var target = save.Sequences[sequence].Tracks;
            var moved = target[from];
            target.RemoveAt(from);
            target.Insert(to, moved);
        }, trackBefore: from, trackAfter: to);
        return to;
    }

    /// <summary>
    /// The track a track move, or its undo or redo, left selected, or null when the last change names none. Reading it
    /// clears it, so the timeline takes it once on the refresh that follows.
    /// </summary>
    public int? TakeTrackSelection()
    {
        int? track = _trackToSelect;
        _trackToSelect = null;
        return track;
    }

    /// <summary>Moves a chain to <paramref name="start"/> seconds. Returns why it was refused (negative or not a number), or null.</summary>
    public string? SetChainStart(IUndoManager undo, int sequence, int track, int chain, double start)
    {
        if (!double.IsFinite(start) || start < 0) return "Start must be 0 or more.";
        string name = Save.Sequences[sequence].Tracks[track].Chains[chain].Chain;
        Edit(undo, $"Set Start of '{name}' to {Format(start)}",
            save => save.Sequences[sequence].Tracks[track].Chains[chain].Start = start,
            coalesceGroup: $"start:{sequence}:{track}:{chain}");
        return null;
    }

    /// <summary>
    /// Sets the block's length in seconds (<see cref="SequenceChainReferenceSave.Length"/>), so its end no longer follows
    /// the chain. Returns why it was refused (zero, negative or not a number), or null.
    /// </summary>
    public string? SetChainLength(IUndoManager undo, int sequence, int track, int chain, double length)
    {
        if (!double.IsFinite(length) || length <= 0) return LengthRefusal;
        string name = Save.Sequences[sequence].Tracks[track].Chains[chain].Chain;
        Edit(undo, $"Set Length of '{name}' to {Format(length)}",
            save => save.Sequences[sequence].Tracks[track].Chains[chain].Length = length,
            coalesceGroup: $"length:{sequence}:{track}:{chain}");
        return null;
    }

    private static string Format(double value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Starts a gesture that edits <see cref="Save"/> in place on every pointer move (a drag). Returns the state to pass
    /// to <see cref="CommitGesture"/> or <see cref="CancelGesture"/> when it ends. Any edit, undo, redo, save or reload that
    /// runs meanwhile ends the gesture first, as if cancelled; <see cref="Save"/> is then a new object, and a commit or
    /// cancel of the ended gesture does nothing.
    /// </summary>
    public string BeginGesture() => _gestureBefore = Save.ToJsonString();

    /// <summary>
    /// Records everything since <paramref name="before"/> as one undo entry and saves. Does nothing when nothing changed. A
    /// gesture that left chains on a track that plays a sequence is cancelled instead.
    /// </summary>
    public void CommitGesture(IUndoManager undo, string description, string before)
    {
        if (!ReferenceEquals(before, _gestureBefore)) return;
        if (HasTrackWithReferenceAndChains(Save))
        {
            CancelGesture();
            return;
        }
        _gestureBefore = null;
        string after = Save.ToJsonString();
        if (after == before) return;
        int? changed = ChangedSequence(before, after);
        undo.Execute(new SnapshotCommand(this, description, before, after, changed, changed));
    }

    /// <summary>Puts <see cref="Save"/> back as it was at <paramref name="before"/>, with no undo entry and without writing the file.</summary>
    public void CancelGesture(string before)
    {
        if (ReferenceEquals(before, _gestureBefore)) CancelGesture();
    }

    private void CancelGesture()
    {
        if (_gestureBefore is not { } before) return;
        _gestureBefore = null;
        Save = SequenceListSave.FromJsonString(before);
        Changed?.Invoke();
    }

    /// <summary>
    /// Writes the document to <paramref name="newPath"/> and makes that its file from now on: <see cref="Path"/> changes,
    /// every later save goes there, and the old file is left exactly as it was. Sources are stored relative to the file, so
    /// the relative ones are rewritten to keep pointing at the same files; the undo history stays valid (each entry
    /// remembers the folder it was taken in). Returns why it was refused (not a <c>.seqj</c>; a source that no relative path
    /// reaches from the new folder, which is another drive; a write that failed), or null. A refusal changes nothing.
    /// </summary>
    public string? SaveAs(string newPath)
    {
        CancelGesture();
        var target = new FilePath(newPath);
        if (target.Extension != "seqj")
            return IO.SaveTarget.WrongTypeMessage(newPath, "a .seqj");
        if (target == Path)
        {
            SaveToDisk();
            return SaveError;
        }

        var copy = SequenceListSave.FromJsonString(Save.ToJsonString());
        var unreachable = SequenceSourcePaths.Rebase(copy, Folder, target.GetDirectoryContainingThis());
        if (unreachable.Count > 0)
            return $"Can't save there: {new FilePath(unreachable[0]).NoPath} is on a different drive, so {target.NoPath} could not point to it. " +
                   "Pick a folder on the same drive as the sources.";
        try
        {
            SaveRunner(target.FullPath, () =>
            {
                Directory.CreateDirectory(target.GetDirectoryContainingThis().FullPath);
                copy.Save(target.FullPath);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Could not save {target.NoPath}: {ex.Message}";
        }

        Path = target;
        Save = copy;
        _diskState = DiskState.Read(target);
        SaveError = null;
        StaleOnDiskReason = null;
        // The source strings changed, so the loaded sources are looked up under their new spelling.
        _sources.Clear();
        _stamps.Clear();
        SyncSources();
        Changed?.Invoke();
        return null;
    }

    /// <summary>
    /// Swaps the library source <paramref name="source"/> (as written in the file) for the file at
    /// <paramref name="newAbsolutePath"/>, in place in <see cref="SequenceListSave.Sources"/>, and points every chain
    /// reference that used it at the new file, in one undo entry. A chain the new file lacks stays on the timeline, flagged
    /// missing. Returns why it was refused (not an <c>.achx</c>/<c>.achj</c>; the file is already another source, since
    /// merging two sources is not offered; the source is not in the library), or null.
    /// </summary>
    public string? ReplaceSource(IUndoManager undo, string source, string newAbsolutePath)
    {
        int index = Save.Sources.FindIndex(listed => string.Equals(listed, source, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return $"{source} is not in the library.";
        var file = new FilePath(newAbsolutePath);
        if (file.Extension is not ("achx" or "achj"))
            return $"{file.NoPath} can't be a source. Only .achx and .achj files can.";
        string old = Save.Sources[index];
        if (file == SourcePath(old)) return null;
        for (int other = 0; other < Save.Sources.Count; other++)
            if (other != index && SourcePath(Save.Sources[other]) == file)
                return $"{file.NoPath} is already in the library, so it can't replace {new FilePath(old).NoPath}. Pick a different file.";

        string written = file.RelativeTo(Folder);
        var selection = SelectionOf(SelectedIndices);
        Edit(undo, $"{SequenceLabel.Named("Replace", "Source", new FilePath(old).NoPath)} with '{file.NoPath}'", save =>
        {
            save.Sources[index] = written;
            foreach (var reference in save.Sequences.SelectMany(sequence => sequence.Tracks).SelectMany(track => track.Chains))
                if (string.Equals(reference.Source, old, StringComparison.OrdinalIgnoreCase)) reference.Source = written;
        }, stateBefore: selection, stateAfter: selection);
        return null;
    }

    /// <summary>Whether the file holds something other than what this document last read or wrote.</summary>
    public bool HasChangedOnDisk => _diskState.HasChanged(Path);

    // Each conversion of sources: the files it converted and their new extension. A snapshot remembers how many it has.
    private readonly List<(IReadOnlyCollection<string> Files, string Extension)> _conversions = new();

    /// <summary>
    /// Gives the sources that are one of <paramref name="files"/> the extension <paramref name="extension"/> after those were
    /// converted, and has <paramref name="write"/> put the result (given with <see cref="Path"/>) in the file. Not an edit:
    /// the converted files are gone, so there is no undo entry, and undoing an earlier edit keeps the new sources.
    /// Returns why it was refused or failed, and then nothing changed, or null.
    /// </summary>
    public string? ChangeSourceExtension(IReadOnlyCollection<string> files, string extension, Func<SequenceListSave, string, string?> write)
    {
        CancelGesture();
        if ((SaveError ?? SaveRefusal()) is { } refusal) return refusal;
        var copy = SequenceListSave.FromJsonString(Save.ToJsonString());
        SequenceSourcePaths.ChangeExtension(copy, Folder, files, extension);
        string? error = null;
        try
        {
            SaveRunner(Path.FullPath, () =>
            {
                error = write(copy, Path.FullPath);
                if (error is null) _diskState = DiskState.Read(Path);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
        }
        if (error is not null) return error;

        Save = copy;
        _conversions.Add((files, extension));
        SyncSources();
        Changed?.Invoke();
        return null;
    }

    /// <summary>
    /// Points the chain references at <paramref name="chains"/> (track and chain index in sequence <paramref name="sequence"/>)
    /// at the chain called <paramref name="chainName"/> of their own source, in one undo entry. Relinks a reference whose
    /// chain was renamed or removed in its source. Returns why it was refused (an empty name, a source that is missing, a
    /// source with no such chain), or null.
    /// </summary>
    public string? RelinkChains(IUndoManager undo, int sequence, IReadOnlyList<TimelineChainId> chains, string chainName)
    {
        if (chainName.Length == 0) return "A chain needs a name.";
        var tracks = Save.Sequences[sequence].Tracks;
        var references = chains.Distinct().Select(id => (Id: id, Reference: tracks[id.Track].Chains[id.Chain])).ToList();
        foreach (var (_, reference) in references)
        {
            if (IsSourceMissing(reference.Source)) return $"{reference.Source} is missing or could not be read.";
            if (SourceChains(reference.Source)!.AnimationChains.All(chain => chain.Name != chainName))
                return $"{reference.Source} has no chain named \"{chainName}\".";
        }
        var changing = references.Where(item => item.Reference.Chain != chainName).ToList();
        if (changing.Count == 0) return null;
        string description = $"{SequenceLabel.OneOrMany("Relink", "Chain", changing.Select(item => item.Reference.Chain).ToList())} to '{chainName}'";
        Edit(undo, description, save =>
        {
            foreach (var (id, _) in changing)
                save.Sequences[sequence].Tracks[id.Track].Chains[id.Chain].Chain = chainName;
        });
        return null;
    }

    /// <summary>
    /// Points one chain block at <paramref name="chain"/> of <paramref name="source"/> (a library entry), keeping its start
    /// and length. The caller has checked the source and chain exist.
    /// </summary>
    public void SetChainTarget(IUndoManager undo, int sequence, int track, int block, string source, string chain)
    {
        var reference = Save.Sequences[sequence].Tracks[track].Chains[block];
        if (reference.Source == source && reference.Chain == chain) return;
        Edit(undo, $"Set Chain of '{reference.Chain}' to '{chain}'", save =>
        {
            var target = save.Sequences[sequence].Tracks[track].Chains[block];
            target.Source = source;
            target.Chain = chain;
        });
    }

    /// <summary>Writes the file. A failure is reported through <see cref="SaveError"/>, not thrown.</summary>
    public void SaveToDisk()
    {
        CancelGesture();
        if (SaveRefusal() is { } refusal)
        {
            SaveError = refusal;
            AppLog.Event("file", $"Save refused {Path.FullPath}: {refusal}");
            SaveFailed?.Invoke(refusal);
            return;
        }
        try
        {
            SaveRunner(Path.FullPath, () =>
            {
                Save.Save(Path.FullPath);
                _diskState = DiskState.Read(Path);
            });
            SaveError = null;
            AppLog.Event("file", $"Saved {Path.FullPath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveError = ex.Message;
            AppLog.Event("file", $"Save failed {Path.FullPath}: {ex.Message}");
            SaveFailed?.Invoke(ex.Message);
        }
    }

    // See KeepSelection.
    private bool _keepSelection;

    /// <summary>
    /// Runs <paramref name="edit"/> without selecting the sequence it changes, for an edit committed by a click on another
    /// sequence, which must stay selected. Undo and redo still select the changed one.
    /// </summary>
    public void KeepSelection(Action edit)
    {
        _keepSelection = true;
        try { edit(); }
        finally { _keepSelection = false; }
    }

    /// <summary>
    /// Applies <paramref name="mutate"/> to a copy of the file and runs the result as one undo entry. False when the edit was
    /// dropped because the result may not be written (see the checks inside); an edit that changes nothing is not dropped.
    /// </summary>
    private bool Edit(IUndoManager undo, string description, Action<SequenceListSave> mutate, int? selectBefore = null, int? selectAfter = null,
        int? trackBefore = null, int? trackAfter = null, bool selectOnDo = true, (string From, string To)? renamed = null,
        SequenceSelectionState? stateBefore = null, SequenceSelectionState? stateAfter = null, string? coalesceGroup = null)
    {
        CancelGesture();
        string before = Save.ToJsonString();
        var copy = SequenceListSave.FromJsonString(before);
        mutate(copy);
        // An edit that would close a new cycle (a paste into another file) is dropped; the edits that can do this say why.
        // A cycle the file already held (edited outside the editor) does not block other edits.
        if (AddsCycle(copy)) return false;
        // A track holding both a reference and chains makes a file that does not load, so such an edit is dropped too.
        if (HasTrackWithReferenceAndChains(copy)) return false;
        string after = copy.ToJsonString();
        if (after == before) return true;
        // An edit that names no sequence selects the one it changed, so every edit, present and future, is followed.
        if (selectBefore is null && selectAfter is null && stateBefore is null && stateAfter is null && ChangedSequence(before, after) is { } changed)
            selectBefore = selectAfter = changed;
        undo.Execute(new SnapshotCommand(this, description, before, after, selectBefore, selectAfter, trackBefore, trackAfter, selectOnDo && !_keepSelection, renamed,
            stateBefore, stateAfter, coalesceGroup));
        return true;
    }

    /// <summary>Whether <paramref name="mutate"/>, applied to a copy of the file, would close a cycle the file does not already hold.</summary>
    private bool ClosesCycle(Action<SequenceListSave> mutate)
    {
        var copy = SequenceListSave.FromJsonString(Save.ToJsonString());
        mutate(copy);
        return AddsCycle(copy);
    }

    private static bool HasTrackWithReferenceAndChains(SequenceListSave save) =>
        save.Sequences.Any(sequence => sequence.Tracks.Any(track => track.References is not null && track.Chains.Count > 0));

    private bool AddsCycle(SequenceListSave copy) =>
        SequenceReferences.CyclicReferenceCount(copy.Sequences) > SequenceReferences.CyclicReferenceCount(Save.Sequences);

    /// <summary>
    /// The index of the first sequence that differs between two snapshots, or null when none does (a sources-only
    /// edit) or the sequence count changed (an add or delete says which sequence it selects itself).
    /// </summary>
    private static int? ChangedSequence(string before, string after)
    {
        var was = JsonNode.Parse(before)!["sequences"]!.AsArray();
        var now = JsonNode.Parse(after)!["sequences"]!.AsArray();
        if (was.Count != now.Count) return null;
        for (int i = 0; i < was.Count; i++)
            if (!JsonNode.DeepEquals(was[i], now[i])) return i;
        return null;
    }

    // snapshotFolder is the folder the snapshot's relative sources were written for; a Save As since then moved the file.
    // conversions is how many conversions of sources the snapshot has; the later ones are applied to it.
    private void Restore(string json, int? selectedSequence = null, int? selectedTrack = null, SequenceSelectionState? selection = null,
        FilePath? snapshotFolder = null, int? conversions = null)
    {
        _gestureBefore = null;
        Save = SequenceListSave.FromJsonString(json);
        if (snapshotFolder is not null) SequenceSourcePaths.Rebase(Save, snapshotFolder, Folder);
        foreach (var (files, extension) in _conversions.Skip(conversions ?? _conversions.Count))
            SequenceSourcePaths.ChangeExtension(Save, Folder, files, extension);
        if (selection is not null)
        {
            // A whole selection to put back (a multi-sequence edit, or its undo): the primary says which one is SelectedSequence.
            Selection.Restore(selection);
            SelectedSequence = Selection.Primary is { } primary ? Save.Sequences.FindIndex(s => s.Name == primary) : -1;
        }
        else if (selectedSequence is { } selected)
        {
            SelectedSequence = selected;
        }
        // Names that are gone drop out of the selection and the primary is always in it, whatever the edit was.
        Selection.Reconcile(Save.Sequences.Select(s => s.Name).ToList(), Math.Min(SelectedSequence, Save.Sequences.Count - 1));
        _trackToSelect = selectedTrack;
        SyncSources();
        SaveToDisk();
        Changed?.Invoke();
    }

    private FilePath SourcePath(string source) =>
        new(System.IO.Path.Combine(Path.GetDirectoryContainingThis().FullPath, source));

    /// <summary>Reads every source in the file whose own files are new or differ from when it was last read. Returns whether any was read.</summary>
    private bool SyncSources()
    {
        bool any = false;
        foreach (var source in Save.Sources)
        {
            string full = SourcePath(source).FullPath;
            if (_stamps.TryGetValue(source, out var known) && known.All(file => FileStamp.Of(file.Key) == file.Value)) continue;
            var stamps = new Dictionary<string, FileStamp> { [full] = FileStamp.Of(full) };
            _sources[source] = TryLoad(full, texture => stamps[texture] = FileStamp.Of(texture));
            _stamps[source] = stamps;
            any = true;
        }
        if (any) SourcesVersion++;
        return any;
    }

    private static AnimationChainListSave? TryLoad(string absolutePath, Action<string> readingTexture)
    {
        try
        {
            return AnimationFileLoader.Load(absolutePath, readingTexture).List;
        }
        catch (Exception ex)
        {
            // Unreadable sources are flagged, not fatal: the sequence file still opens and keeps the reference.
            AppLog.Event("error", $"[Sequence] source {absolutePath} not loaded: {ex.Message}");
            return null;
        }
    }

    // selectBefore and selectAfter are the selected sequence once undone and once done; null leaves the selection alone.
    // trackBefore and trackAfter are the same for the selected track; null when the edit names none. selectOnDo false
    // leaves the selection alone the first time the edit runs (redo still applies selectAfter).
    private sealed class SnapshotCommand(SequenceDocument document, string description, string before, string after,
        int? selectBefore = null, int? selectAfter = null, int? trackBefore = null, int? trackAfter = null, bool selectOnDo = true,
        (string From, string To)? renamed = null, SequenceSelectionState? stateBefore = null, SequenceSelectionState? stateAfter = null,
        string? coalesceGroup = null, FilePath? beforeFolder = null, FilePath? afterFolder = null, int? beforeConversions = null) : IUndoableCommand
    {
        public string Description => description;

        public bool EditsAnimations => false;

        // The snapshots hold sources relative to the file's folder at the time; a Save As to another folder since then is
        // undone by rewriting them on restore (SequenceSourcePaths.Rebase).
        private readonly FilePath _beforeFolder = beforeFolder ?? document.Folder;
        private readonly FilePath _afterFolder = afterFolder ?? document.Folder;
        private FilePath BeforeFolder => _beforeFolder;

        private readonly int _beforeConversions = beforeConversions ?? document._conversions.Count;
        private readonly int _afterConversions = document._conversions.Count;

        // Only ever merges with another snapshot of the same document: the undo stack is shared by every tab.
        public string? CoalesceGroup => coalesceGroup is null ? null : $"{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(document)}:{coalesceGroup}";

        // The merged entry undoes to where the first one started and redoes to where this one ended.
        public IUndoableCommand? CoalesceWith(IUndoableCommand previous) => previous is not SnapshotCommand first ? this
            : first.Before == after && first.BeforeFolder == _afterFolder ? null
            : new SnapshotCommand(document, description, first.Before, after, first.SelectBefore, selectAfter, first.TrackBefore, trackAfter,
                selectOnDo, renamed, first.StateBefore, stateAfter, coalesceGroup, first.BeforeFolder, _afterFolder, first._beforeConversions);

        private string Before => before;
        private int? SelectBefore => selectBefore;
        private int? TrackBefore => trackBefore;
        private SequenceSelectionState? StateBefore => stateBefore;

        public bool Do()
        {
            if (renamed is { } names) document.NotifyRenamed(names.From, names.To);
            document.Restore(after, selectOnDo ? selectAfter : null, trackAfter, stateAfter, _afterFolder, _afterConversions);
            return true;
        }

        public void Redo()
        {
            if (renamed is { } names) document.NotifyRenamed(names.From, names.To);
            document.Restore(after, selectAfter, trackAfter, stateAfter, _afterFolder, _afterConversions);
        }

        public void Undo()
        {
            if (renamed is { } names) document.NotifyRenamed(names.To, names.From);
            document.Restore(before, selectBefore, trackBefore, stateBefore, _beforeFolder, _beforeConversions);
        }
    }
}
