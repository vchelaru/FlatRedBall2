using System.Text.Json;
using AnimationEditor.Core.IO;
using AnimationEditor.Editing;

namespace AnimationEditor.Cli;

/// <summary>Every animation and sequence file of two folders and their subfolders, matched by the path inside the folder.</summary>
internal sealed class FolderComparison : IComparison
{
    /// <param name="Change"><c>added</c>, <c>removed</c>, <c>changed</c>, <c>same</c>, or <c>failed</c> with the reason in <paramref name="Note"/>.</param>
    private sealed record Entry(string File, string Change, IComparison? Comparison = null, string? Note = null);

    private readonly List<Entry> _entries;

    private FolderComparison(List<Entry> entries) => _entries = entries;

    public bool Same => _entries.All(e => e.Change == "same");

    /// <summary>True when a file could not be compared.</summary>
    public bool Failed => _entries.Any(e => e.Change == "failed");

    public static FolderComparison Load(string before, string after)
    {
        var (old, @new) = (FilesOf(before, after), FilesOf(after, before));
        return new(old.Keys.Union(@new.Keys, StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)
            .Select(file => !old.TryGetValue(file, out var o) ? new Entry(file, "added") : !@new.TryGetValue(file, out var n) ? new Entry(file, "removed") : Compare(file, o, n)).ToList());
    }

    // An old copy is often kept inside the folder it is compared with, and is not part of it.
    private static Dictionary<string, string> FilesOf(string folder, string other)
    {
        folder = Path.GetFullPath(folder);
        var inOther = Path.TrimEndingDirectorySeparator(Path.GetFullPath(other)) + Path.DirectorySeparatorChar;
        bool holdsOther = inOther.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        return ProjectFileSearch.Under(folder, f => Path.GetExtension(f).ToLowerInvariant() is ".achx" or ".achj" or ".seqj" or ".tsx").Files
            .Where(f => !holdsOther || !f.StartsWith(inOther, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(f => Path.GetRelativePath(folder, f).Replace('\\', '/'), StringComparer.OrdinalIgnoreCase);
    }

    private static Entry Compare(string file, string before, string after)
    {
        if (file.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase))
            return File.ReadAllBytes(before).AsSpan().SequenceEqual(File.ReadAllBytes(after)) ? new(file, "same")
                : new(file, "changed", Note: "the file differs; diff does not say what in a .tsx.");

        IComparison? comparison = SequenceFileReader.IsSequenceFile(file)
            ? SequenceComparison.Load(before, after, out var error)
            : FileComparison.Load(before, after, null, "diff", out error);
        return comparison is null ? new(file, "failed", Note: error) : new(file, comparison.Same ? "same" : "changed", comparison);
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
            o.WriteLine($"{entry.File}:");
            var text = new StringWriter();
            entry.Comparison.WriteText(text);
            foreach (var line in text.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')) o.WriteLine($"  {line}");
        }
        int Count(string change) => _entries.Count(e => e.Change == change);
        o.WriteLine($"{Count("changed")} file(s) changed, {Count("added")} added, {Count("removed")} removed, {Count("same")} the same"
            + (Failed ? $", {Count("failed")} could not be compared." : "."));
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
            if (entry is { Change: "changed", Comparison: { } comparison })
            {
                w.WritePropertyName("diff");
                comparison.WriteJson(w);
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }
}
