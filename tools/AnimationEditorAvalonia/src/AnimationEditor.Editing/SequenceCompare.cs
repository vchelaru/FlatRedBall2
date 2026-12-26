using System.Text.Json.Nodes;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>Compares what two sequence files store: sequences and tracks by name, blocks in order.</summary>
public static class SequenceCompare
{
    private static readonly string[] Lists = ["sources", "sequences", "tracks", "chains", "references"];

    /// <summary>Every difference, in the new file's order with what is gone after it; empty when the files hold the same data. A sequence that was added or removed is followed by its tracks and blocks.</summary>
    public static IReadOnlyList<ItemChange> Run(SequenceListSave before, SequenceListSave after)
    {
        // The stored form, so a field added to it is compared too.
        var (oldFile, newFile) = ((JsonObject)JsonNode.Parse(before.ToJsonString())!, (JsonObject)JsonNode.Parse(after.ToJsonString())!);
        var changes = new List<ItemChange>();
        void Changed(string address, string kind, List<FieldChange> fields) { if (fields.Count > 0) changes.Add(new(address, kind, "changed", fields)); }

        var file = Fields(oldFile, newFile);
        file.AddRange(before.Sources.Except(after.Sources).Select(s => new FieldChange("source", s, null)));
        file.AddRange(after.Sources.Except(before.Sources).Select(s => new FieldChange("source", null, s)));
        file.AddRange(Order("source order", before.Sources, after.Sources));
        file.AddRange(Order("sequence order", Names(oldFile, "sequences"), Names(newFile, "sequences")));
        Changed("", "file", file);

        ByName(oldFile, newFile, "sequences", "", "sequence", (oldSequence, newSequence, address) => InSequence(address, () =>
        {
            var fields = Fields(oldSequence, newSequence);
            fields.AddRange(Order("track order", Names(oldSequence, "tracks"), Names(newSequence, "tracks")));
            Changed(address, "sequence", fields);
            ByName(oldSequence, newSequence, "tracks", address + "/", "track", (oldTrack, newTrack, track) =>
            {
                Changed(track, "track", Fields(oldTrack, newTrack));
                foreach (var list in new[] { "chains", "references" })
                {
                    var (o, n) = (Items(oldTrack, list), Items(newTrack, list));
                    foreach (var (i, j) in AnimationCompare.Align(o.Count, n.Count, (i, j) => Fields(o[i], n[j]).Count == 0))
                    {
                        if (i is { } gone && j is null) changes.Add(new($"{track}/{gone}", "block", "removed", Fields(o[gone], [])));
                        else if (i is null && j is { } added) changes.Add(new($"{track}/{added}", "block", "added", Fields([], n[added])));
                        else Changed($"{track}/{j}", "block", Fields(o[i!.Value], n[j!.Value]));
                    }
                }
            });
        }), (sequence, address, change) => InSequence(address, () => WholeSequence(sequence, address, change)));
        return changes;

        void InSequence(string name, Action compare)
        {
            int first = changes.Count;
            compare();
            for (int i = first; i < changes.Count; i++) changes[i] = changes[i] with { Sequence = name };
        }

        void WholeSequence(JsonObject sequence, string address, string change)
        {
            List<FieldChange> Held(JsonObject item) => change == "added" ? Fields([], item) : Fields(item, []);
            changes.Add(new(address, "sequence", change, Held(sequence)));
            foreach (var track in Items(sequence, "tracks"))
            {
                var at = $"{address}/{Name(track)}";
                changes.Add(new(at, "track", change, Held(track)));
                changes.AddRange(Items(track, "chains").Concat(Items(track, "references")).Select((block, i) => new ItemChange($"{at}/{i}", "block", change, Held(block))));
            }
        }

        void ByName(JsonObject old, JsonObject @new, string list, string prefix, string kind, Action<JsonObject, JsonObject, string> compare,
            Action<JsonObject, string, string>? whole = null)
        {
            whole ??= (_, address, change) => changes.Add(new(address, kind, change, []));
            var gone = Items(old, list);
            foreach (var item in Items(@new, list))
            {
                var address = prefix + Name(item);
                if (gone.Find(g => Name(g) == Name(item)) is not { } match) { whole(item, address, "added"); continue; }
                gone.Remove(match);
                compare(match, item, address);
            }
            foreach (var item in gone) whole(item, prefix + Name(item), "removed");
        }
    }

    private static List<JsonObject> Items(JsonObject of, string list) => (of[list] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];

    private static string Name(JsonObject item) => item["name"]?.GetValue<string>() ?? "";

    private static List<string> Names(JsonObject of, string list) => Items(of, list).Select(Name).ToList();

    private static List<FieldChange> Fields(JsonObject before, JsonObject after) => before.Select(p => p.Key).Union(after.Select(p => p.Key))
        .Where(key => key != "name" && !Lists.Contains(key))
        .Select(key => new FieldChange(key, Text(before[key]), Text(after[key]))).Where(f => f.Before != f.After).ToList();

    private static string? Text(JsonNode? value) => value is JsonValue v && v.TryGetValue(out string? text) ? text : value?.ToJsonString();

    private static IEnumerable<FieldChange> Order(string field, IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        var (o, n) = (before.Where(after.Contains).ToList(), after.Where(before.Contains).ToList());
        if (o.Count == n.Count && !o.SequenceEqual(n)) yield return new(field, string.Join(", ", o), string.Join(", ", n));
    }
}
