using System.Text.Json;
using AnimationEditor.Editing;

namespace AnimationEditor.Cli;

/// <summary>Two sequence files compared.</summary>
internal sealed class SequenceComparison(IReadOnlyList<SequenceChange> changes) : IComparison
{
    public bool Same => changes.Count == 0;

    public static SequenceComparison? Load(string before, string after, out string? error)
    {
        var (old, @new) = (SequenceFileReader.Read(before), SequenceFileReader.Read(after));
        error = old.Error ?? @new.Error;
        return error is null ? new(SequenceCompare.Run(old.Document!, @new.Document!)) : null;
    }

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
