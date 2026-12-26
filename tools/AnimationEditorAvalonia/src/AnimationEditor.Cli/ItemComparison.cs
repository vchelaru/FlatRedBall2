using System.Text.Json;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Editing;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Cli;

/// <summary>Two sequence files or two token files compared.</summary>
internal sealed class ItemComparison(IReadOnlyList<ItemChange> changes) : IComparison
{
    public bool Same => changes.Count == 0;

    public bool SameData => Same;

    public IReadOnlyList<string> Warnings => [];

    /// <summary>What differs, a line each.</summary>
    public IReadOnlyList<ItemChange> Changes => changes;

    /// <summary>A file that is null is not there, so everything in the other one is added or removed.</summary>
    public static ItemComparison? LoadSequences(string? before, string? after, out string? error)
    {
        static SequenceFileReader.ReadResult Read(string? path) => path is null ? new(new SequenceListSave(), null) : SequenceFileReader.Read(path);
        var (old, @new) = (Read(before), Read(after));
        error = old.Error ?? @new.Error;
        return error is null ? new(SequenceCompare.Run(old.Document!, @new.Document!)) : null;
    }

    public static bool IsTokenFile(string path) => path.EndsWith(TokenFileFinder.Extension, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc cref="LoadSequences"/>
    public static ItemComparison? LoadTokens(string? before, string? after, out string? error) =>
        TokenFileCompare.Run(before, after, out error) is { } changes ? new(changes) : null;

    public void WriteText(TextWriter o)
    {
        foreach (var change in changes) o.WriteLine(change);
        if (Same) o.WriteLine("No differences.");
    }

    public void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteBoolean("same", Same);
        w.WriteStartArray("changes");
        foreach (var change in changes)
        {
            w.WriteStartObject();
            w.WriteString("kind", change.Kind);
            if (change.Address.Length > 0) w.WriteString("address", change.Address);
            w.WriteString("change", change.Change);
            FileComparison.WriteFields(w, "fields", change.Fields);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }
}
