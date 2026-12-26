using System.Text.Json;

namespace AnimationEditor.Editing;

/// <summary>Compares what two <c>.tokens.json</c> files store: tokens by path, each with its value, type and description.</summary>
public static class TokenFileCompare
{
    /// <summary>
    /// Every difference, in the new file's order with what is gone after it; null with <paramref name="error"/> when a file cannot be read.
    /// A path that is null is a file that is not there, so everything in the other one is added or removed.
    /// </summary>
    public static IReadOnlyList<ItemChange>? Run(string? before, string? after, out string? error)
    {
        if (Read(before, out error) is not { } old || Read(after, out error) is not { } @new) return null;
        var none = new Dictionary<string, string>();
        return @new.Keys.Union(old.Keys).Select(path =>
        {
            var (o, n) = (old.GetValueOrDefault(path), @new.GetValueOrDefault(path));
            var (was, now) = (o.Fields ?? none, n.Fields ?? none);
            return new ItemChange(path, n.Kind ?? o.Kind, o.Fields is null ? "added" : n.Fields is null ? "removed" : "changed", was.Keys.Union(now.Keys)
                .Select(field => new FieldChange(field, was.GetValueOrDefault(field), now.GetValueOrDefault(field))).Where(f => f.Before != f.After).ToList());
        }).Where(change => change.Fields.Count > 0).ToList();
    }

    private static Dictionary<string, (string Kind, Dictionary<string, string> Fields)>? Read(string? file, out string? error)
    {
        error = null;
        if (file is null) return [];
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var items = new Dictionary<string, (string, Dictionary<string, string>)>();
            if (json.RootElement.ValueKind == JsonValueKind.Object) { Add(json.RootElement, ""); return items; }
            error = $"Could not read {Path.GetFileName(file)}: it is not a token file.";

            // Names that start with a $ say something about the group or token they are in; the others are in the group.
            void Add(JsonElement group, string path)
            {
                var own = group.EnumerateObject().Where(p => p.Name.StartsWith('$')).ToList();
                if (own.Count > 0)
                    items[path] = (path.Length == 0 ? "file" : own.Any(p => p.Name == "$value") ? "token" : "group", own.GroupBy(p => p.Name[1..])
                        .ToDictionary(g => g.Key, g => g.Last().Value is { ValueKind: JsonValueKind.String } text ? text.GetString()! : JsonSerializer.Serialize(g.Last().Value)));
                foreach (var p in group.EnumerateObject().Where(p => !p.Name.StartsWith('$') && p.Value.ValueKind == JsonValueKind.Object))
                    Add(p.Value, path.Length == 0 ? p.Name : $"{path}.{p.Name}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { error = $"Could not read {Path.GetFileName(file)}: {ex.Message}"; }
        return null;
    }
}
