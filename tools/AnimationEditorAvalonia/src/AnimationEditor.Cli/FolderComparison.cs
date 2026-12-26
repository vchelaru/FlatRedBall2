using System.Text.Json;
using AnimationEditor.Core.IO;
using AnimationEditor.Editing;

namespace AnimationEditor.Cli;

/// <summary>Every animation, sequence and token file of two folders and their subfolders, matched by the path inside the folder.</summary>
internal sealed class FolderComparison : IComparison
{
    /// <param name="Change"><c>added</c>, <c>removed</c>, <c>changed</c>, <c>same</c>, <c>partlyCompared</c> when what could be compared is the same, or <c>failed</c> with the reason in <paramref name="Note"/>.</param>
    /// <param name="Before">The full path of the old file; null when it was added.</param>
    /// <param name="After">The full path of the new file; null when it was removed.</param>
    internal sealed record Entry(string File, string Change, IComparison? Comparison = null, string? Note = null, string? Before = null, string? After = null);

    private readonly List<Entry> _entries;
    private readonly int _skippedCheckouts;

    private FolderComparison(List<Entry> entries, int skippedCheckouts) => (_entries, _skippedCheckouts) = (entries, skippedCheckouts);

    public bool Same => _entries.All(e => e.Change == "same");

    public bool SameData => Same;

    public IReadOnlyList<string> Warnings => [];

    /// <summary>True when a file could not be compared.</summary>
    public bool Failed => _entries.Any(e => e.Change == "failed");

    /// <summary>Every file of either folder, by its path inside the folder.</summary>
    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>Compares the folders, or returns null with <paramref name="error"/> when no file has a chain of <paramref name="renamed"/>.</summary>
    public static FolderComparison? Load(string before, string after, IReadOnlyList<(string Old, string New)> renamed, out string? error)
    {
        var ((old, oldSkipped), (@new, newSkipped)) = (FilesOf(before, after), FilesOf(after, before));
        var entries = old.Keys.Union(@new.Keys).Order(StringComparer.OrdinalIgnoreCase).Select(file =>
        {
            var (o, n) = (old.GetValueOrDefault(file), @new.GetValueOrDefault(file));
            return Compare(file, o, n, renamed) with { Before = o, After = n };
        }).ToList();
        error = renamed.Where(told => !entries.Any(e => e.Comparison is FileComparison file && file.HasRename(told)))
            .Select(told => $"No file has a chain '{told.Old}' only in {before} and a chain '{told.New}' only in {after}.").FirstOrDefault();
        return error is null ? new(entries, oldSkipped + newSkipped) : null;
    }

    // An old copy is often kept inside the folder it is compared with, and is not part of it.
    private static (Dictionary<string, string> Files, int SkippedCheckouts) FilesOf(string folder, string other)
    {
        folder = Path.GetFullPath(folder);
        var inOther = Path.TrimEndingDirectorySeparator(Path.GetFullPath(other)) + Path.DirectorySeparatorChar;
        bool holdsOther = inOther.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        var search = ProjectFileSearch.Under(folder, f => Path.GetExtension(f).ToLowerInvariant() is ".achx" or ".achj" or ".seqj" or ".tsx" || ItemComparison.IsTokenFile(f));
        return (search.Files.Where(f => !holdsOther || !f.StartsWith(inOther, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(f => Path.GetRelativePath(folder, f).Replace('\\', '/')), search.SkippedCheckouts);
    }

    private static Entry Compare(string file, string? before, string? after, IReadOnlyList<(string Old, string New)> renamed)
    {
        // One file that cannot be read does not keep the others from being compared.
        try { return before is null || after is null ? OneSided(file, before, after) : CompareFiles(file, before, after, renamed); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new(file, "failed", Note: ex.Message); }
    }

    // An animation file that is new or gone is only named: describe shows what is in it.
    private static Entry OneSided(string file, string? before, string? after)
    {
        string change = before is null ? "added" : "removed";
        string? error = null;
        var held = SequenceFileReader.IsSequenceFile(file) ? ItemComparison.LoadSequences(before, after, out error)
            : ItemComparison.IsTokenFile(file) ? ItemComparison.LoadTokens(before, after, out error) : null;
        return new(file, change, held, error is null ? null : $"{change}, and could not be read: {error}");
    }

    private static Entry CompareFiles(string file, string before, string after, IReadOnlyList<(string Old, string New)> renamed)
    {
        if (file.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase))
            return File.ReadAllBytes(before).AsSpan().SequenceEqual(File.ReadAllBytes(after)) ? new(file, "same")
                : new(file, "changed", Note: "the file differs; diff does not say what in a .tsx.");

        IComparison? comparison = SequenceFileReader.IsSequenceFile(file)
            ? ItemComparison.LoadSequences(before, after, out var error)
            : ItemComparison.IsTokenFile(file) ? ItemComparison.LoadTokens(before, after, out error)
            : FileComparison.Load(before, after, null, "diff", out error, renamed);
        if (comparison is null) return new(file, "failed", Note: error);
        return new(file, !comparison.Same || !comparison.SameData ? "changed" : comparison.Warnings.Count > 0 ? "partlyCompared" : "same", comparison);
    }

    public void WriteText(TextWriter o)
    {
        foreach (var entry in _entries.Where(e => e.Change != "same"))
        {
            if (entry.Comparison is null)
            {
                o.WriteLine($"{entry.File}: {(entry.Change == "failed" ? $"could not be compared: {entry.Note}" : entry.Note ?? entry.Change)}");
                continue;
            }
            bool whole = entry.Before is null || entry.After is null;
            o.WriteLine($"{entry.File}:{(whole ? $" {entry.Change}" : "")}");
            if (whole && entry.Comparison.Same) continue;
            var text = new StringWriter();
            entry.Comparison.WriteText(text);
            foreach (var line in text.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')) o.WriteLine($"  {line}");
        }
        int Count(string change) => _entries.Count(e => e.Change == change);
        o.WriteLine($"{Count("changed")} file(s) changed, {Count("added")} added, {Count("removed")} removed, {Count("same")} the same"
            + (Count("partlyCompared") is > 0 and var partly ? $", {partly} could only be compared in part" : "")
            + (Failed ? $", {Count("failed")} could not be compared" : "") + ".");
        if (_skippedCheckouts > 0) o.WriteLine($"{_skippedCheckouts} other checkout(s) inside were left out.");
    }

    public void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteBoolean("same", Same);
        w.WriteStartArray("files");
        foreach (var entry in _entries)
        {
            w.WriteStartObject();
            w.WriteString("file", entry.File);
            w.WriteString("change", entry.Change);
            if (entry.Note is not null) w.WriteString("note", entry.Note);
            if (entry is { Change: not "same", Comparison: { } comparison })
            {
                w.WritePropertyName("diff");
                comparison.WriteJson(w);
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        if (_skippedCheckouts > 0) w.WriteNumber("skippedCheckouts", _skippedCheckouts);
        w.WriteEndObject();
    }
}
