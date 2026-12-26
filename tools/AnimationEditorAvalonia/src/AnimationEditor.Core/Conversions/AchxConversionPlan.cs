using AnimationEditor.Core.IO;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Core.Conversions;

/// <summary>What the editor has open when a conversion is planned, which the files on disk do not say.</summary>
/// <param name="Animations">Each open <c>.achx</c>: whether its tab holds edits a save could not write, and why they still cannot be saved (null when they may be).</param>
/// <param name="Sequences">Each open <c>.seqj</c>, with a copy of what its tab holds when its file could not be given that, else null.</param>
public sealed record OpenDocuments(
    IReadOnlyDictionary<FilePath, (bool UnsavedEdits, string? CannotSave)> Animations,
    IReadOnlyDictionary<FilePath, SequenceListSave?> Sequences)
{
    public static OpenDocuments None { get; } = new(
        new Dictionary<FilePath, (bool, string?)>(), new Dictionary<FilePath, SequenceListSave?>());
}

/// <param name="Why">The reason in a few words.</param>
/// <param name="Detail">The whole reason; empty when <paramref name="Why"/> says it all.</param>
public sealed record ConversionProblem(string Why, string Detail = "");

/// <summary>
/// One <c>.achx</c> of a plan. When it converts, what the AnimationEditor reads from it equals what is read back from its
/// <c>.achj</c>, made in memory (<see cref="AnimationListComparison"/>), and <see cref="Drops"/> is the rest of it.
/// One that does not convert is left alone.
/// </summary>
/// <param name="Problem">Why the file is left alone, or null when it is converted.</param>
/// <param name="IsOpen">Its tab closes.</param>
/// <param name="SavesEdits">Its tab holds edits its file lacks, which are saved first.</param>
/// <param name="HasComments">It holds XML comments, which no save keeps.</param>
/// <param name="Content">Identifies the text of the file the plan was made from; empty when it was not looked at.</param>
public sealed record PlannedFile(
    string Source, string Target, ConversionProblem? Problem = null, int Animations = 0, int Frames = 0, bool IsOpen = false, bool SavesEdits = false,
    bool HasComments = false, string Content = "")
{
    public bool Converts => Problem is null;

    /// <summary>What the <c>.achj</c> does not keep, besides comments. <see cref="Content"/> says the same, so it is not compared.</summary>
    public IReadOnlyList<ConversionDrop> Drops { get; init; } = [];
}

/// <summary>One <c>.seqj</c> that uses a file of a plan, or that could not be read to tell.</summary>
/// <param name="Plays">The converted files it uses, as full paths; empty when it could not be read.</param>
/// <param name="Blocks">How many of its blocks play one of them.</param>
/// <param name="Problem">Why it cannot be updated, or null when it is.</param>
public sealed record PlannedSequence(
    string Path, IReadOnlyCollection<string> Plays, int Blocks, bool IsOpen = false, ConversionProblem? Problem = null)
{
    public bool Updates => Problem is null;
}

/// <summary>
/// Everything Convert to .achj will do, built without writing anything (#2135). <see cref="AchxConversion.Run"/> runs it
/// and compares what happened with it.
/// </summary>
/// <param name="SearchedFolder">The folder searched, subfolders included, for the sequences that use the files.</param>
public sealed record AchxConversionPlan(
    string SearchedFolder, IReadOnlyList<PlannedFile> Files, IReadOnlyList<PlannedSequence> Sequences)
{
    public const string TargetExtension = ".achj";

    /// <summary>Leaves out the sequences of other checkouts (worktrees, clones, submodules) inside <see cref="SearchedFolder"/>, except one that holds a converted file.</summary>
    public bool SkipsCheckouts { get; private init; }

    /// <summary>The search for the sequences, or null when no file converts, so none were looked for.</summary>
    public ProjectFileSearch? SequenceSearch { get; private init; }

    public IEnumerable<PlannedFile> Converted => Files.Where(file => file.Converts);
    public IEnumerable<PlannedFile> Skipped => Files.Where(file => !file.Converts);
    public IEnumerable<PlannedSequence> Updated => Sequences.Where(sequence => sequence.Updates);
    public IEnumerable<PlannedSequence> NotUpdated => Sequences.Where(sequence => !sequence.Updates);

    /// <summary>Whether running <paramref name="other"/> is what running this plan is.</summary>
    public bool SameAs(AchxConversionPlan other) =>
        SearchedFolder == other.SearchedFolder && Files.Select(Key).SequenceEqual(other.Files.Select(Key)) && Sequences.Select(Key).SequenceEqual(other.Sequences.Select(Key));

    private static PlannedFile Key(PlannedFile file) => file with { Drops = [] };

    private static (string, string, int, bool, ConversionProblem?) Key(PlannedSequence sequence) =>
        (sequence.Path, string.Join('|', sequence.Plays.Order(StringComparer.Ordinal)), sequence.Blocks, sequence.IsOpen, sequence.Problem);

    /// <param name="before">An earlier plan; a file that is as it was then is not checked again.</param>
    /// <param name="skipCheckouts"><see cref="SkipsCheckouts"/>.</param>
    public static AchxConversionPlan Build(
        IEnumerable<string> sources, string searchedFolder, OpenDocuments open, AchxConversionPlan? before = null, bool skipCheckouts = false)
    {
        var check = new AchxElementCheck();
        var known = (before?.Files ?? []).ToDictionary(file => file.Source);
        var files = sources.AsParallel().AsOrdered().Select(source => PlanFile(source, open, check, known.GetValueOrDefault(source))).ToList();
        var converting = files.Where(file => file.Converts).Select(file => file.Source).ToList();
        var search = converting.Count == 0 ? null : SearchSequences(searchedFolder, skipCheckouts, skipCheckouts ? converting : []);
        return new AchxConversionPlan(searchedFolder, files, search is null ? [] : FindSequences(search.Files, converting, open))
        {
            SkipsCheckouts = skipCheckouts,
            SequenceSearch = search,
        };
    }

    private static PlannedFile PlanFile(string source, OpenDocuments open, AchxElementCheck check, PlannedFile? before)
    {
        string target = Path.ChangeExtension(source, TargetExtension);
        bool isOpen = open.Animations.TryGetValue(new FilePath(source), out var tab);
        var skipped = new PlannedFile(source, target, IsOpen: isOpen);

        if (File.Exists(target)) return skipped with { Problem = new($"{Path.GetFileName(target)} exists") };
        if (tab.UnsavedEdits && (tab.CannotSave ?? WriteProtection(source)) is { } reason)
            return skipped with { Problem = new("Unsaved edits can't be saved", reason) };
        try
        {
            string text = File.ReadAllText(source);
            string content = ContentOf(text);
            if (before is not null && before.Content == content && before.IsOpen == isOpen && before.SavesEdits == tab.UnsavedEdits) return before;
            skipped = skipped with { Content = content };

            var list = AnimationFileLoader.Parse(text, new FilePath(source));
            var document = XDocument.Parse(text);
            var loss = ConversionLoss.ToAchj(document, list, check);
            if (loss.Difference is { } difference)
                return skipped with { Problem = new($"Not exact: {difference.Where}", "The .achj would not hold the same data there.") };
            return new PlannedFile(source, target, null, list.AnimationChains.Count,
                list.AnimationChains.Sum(chain => chain.Frames.Count), isOpen, tab.UnsavedEdits, AchxElementCheck.HasComments(document), content)
            {
                Drops = loss.Drops,
            };
        }
        catch (Exception ex)
        {
            return skipped with { Problem = new("Can't be read", ex.Message) };
        }
    }

    internal static string ContentOf(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>The sequences on disk now, where this plan looked, that use one of <paramref name="animationFiles"/> or could not be read to tell.</summary>
    internal List<PlannedSequence> FindSequencesNow(IReadOnlyCollection<string> animationFiles)
    {
        if (animationFiles.Count == 0) return [];
        // The command-line tool runs a plan as soon as it is built, so the files it found are still those there are. In the editor
        // the plan waits for the user.
        var files = SkipsCheckouts ? SequenceSearch!.Files : SearchSequences(SearchedFolder, false, []).Files;
        return FindSequences(files, animationFiles, OpenDocuments.None);
    }

    private static ProjectFileSearch SearchSequences(string folder, bool skipCheckouts, IEnumerable<string> around) =>
        ProjectFileSearch.Under(folder, AchxFolderScanner.IsSequencePath, skipCheckouts, around);

    /// <summary>
    /// Those of <paramref name="sequenceFiles"/> that use one of <paramref name="animationFiles"/>, and those that could not be
    /// read to tell.
    /// </summary>
    private static List<PlannedSequence> FindSequences(IReadOnlyList<string> sequenceFiles, IEnumerable<string> animationFiles, OpenDocuments open)
    {
        var wanted = SequenceSourcePaths.FileSet(animationFiles);
        var found = new List<PlannedSequence>();
        foreach (var path in sequenceFiles)
        {
            bool isOpen = open.Sequences.TryGetValue(new FilePath(path), out var unsaved);
            SequenceListSave sequences;
            try
            {
                sequences = unsaved ?? SequenceListSave.FromFile(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                found.Add(new PlannedSequence(path, [], 0, isOpen, new("Can't be read", $"What it plays is not known. {ex.Message}")));
                continue;
            }

            var (plays, blocks) = SequenceSourcePaths.Using(sequences, new FilePath(path).GetDirectoryContainingThis(), wanted);
            if (plays.Count == 0) continue;
            found.Add(new PlannedSequence(path, plays, blocks, isOpen,
                unsaved is not null ? new("Edits can't be saved", "Its tab holds edits that its file does not.")
                : WriteProtection(path) is { } reason ? new("Read-only", reason) : null));
        }
        return found;
    }

    /// <summary>Why a file cannot be replaced, as far as that shows without trying, or null.</summary>
    internal static string? WriteProtection(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return "The file is read-only.";
        return !OperatingSystem.IsWindows() && (File.GetUnixFileMode(Path.GetDirectoryName(path)!) & UnixFileMode.UserWrite) == 0
            ? "Its folder is read-only."
            : null;
    }
}
