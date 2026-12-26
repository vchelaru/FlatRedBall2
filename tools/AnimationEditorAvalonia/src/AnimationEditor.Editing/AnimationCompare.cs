using System.Text.Json;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>A field two files store differently; null on the side that does not have it.</summary>
public sealed record FieldChange(string Field, string? Before, string? After)
{
    public override string ToString() => $"{Field} {Before ?? "none"} -> {After ?? "none"}";
}

/// <summary>A frame of the old file and the frame of the new one it became. One of them is null for a frame added or removed.</summary>
public sealed record FramePair(FrameRef? Before, FrameRef? After, IReadOnlyList<FieldChange> Fields)
{
    /// <summary>Where the frame is in the new file, or was in the old one when it is gone.</summary>
    public string Address => AddressOf(After ?? Before!);

    public static string AddressOf(FrameRef frame) => $"{frame.Chain.Name}/{frame.Chain.Frames.IndexOf(frame.Frame)}";
}

/// <summary>A chain that is in either file, with every frame of it. One of the chains is null when it was added or removed.</summary>
public sealed record ChainPair(string Name, AnimationChainSave? Before, AnimationChainSave? After, IReadOnlyList<FieldChange> Fields, IReadOnlyList<FramePair> Frames);

/// <summary>What differs between two animation files, in the values <c>describe</c> shows.</summary>
/// <param name="File">Differences in the file's own settings and the order of its chains.</param>
/// <param name="Chains">Every chain of the new file in its order, then the ones that are gone.</param>
/// <param name="SameData">True when the files hold the same data, also what <c>describe</c> does not show.</param>
public sealed record AnimationComparison(IReadOnlyList<FieldChange> File, IReadOnlyList<ChainPair> Chains, bool SameData);

/// <summary>
/// Compares two animation files: chains by name, frames in order. Frames at the start and the end of a chain that are the same in both
/// are matched first, so a frame added in the middle does not make every later one count as changed.
/// </summary>
public static class AnimationCompare
{
    /// <param name="only">The chain names to compare; null for all, and the order of the chains.</param>
    public static AnimationComparison Run(string oldPath, EditorAnimationFile oldFile, string newPath, EditorAnimationFile newFile, IReadOnlyCollection<string>? only = null)
    {
        var (before, after) = (oldFile.List, newFile.List);
        // Lengths in the new file's unit, so a file whose unit changed compares by how long its frames play.
        var unit = FrameLengthUnit.Of(after);
        var (oldValues, newValues) = (Values(oldPath, oldFile, unit), Values(newPath, newFile, unit));
        var file = Differences(oldValues.File, newValues.File);
        if (only is null)
        {
            var (oldOrder, newOrder) = (Shared(before, after), Shared(after, before));
            if (!oldOrder.SequenceEqual(newOrder)) file.Add(new("chain order", string.Join(", ", oldOrder), string.Join(", ", newOrder)));
        }

        var gone = before.AnimationChains.ToList();
        var chains = new List<ChainPair>();
        foreach (var chain in after.AnimationChains.Where(Wanted))
        {
            var old = gone.FirstOrDefault(c => c.Name == chain.Name);
            if (old is not null) gone.Remove(old);
            chains.Add(new(chain.Name, old, chain,
                old is null ? [] : Differences(oldValues.Chains[old], newValues.Chains[chain]),
                old is null ? chain.Frames.Select(f => new FramePair(null, new(chain, f), [])).ToList() : Pair(old, oldValues, chain, newValues)));
        }
        chains.AddRange(gone.Where(Wanted).Select(c => new ChainPair(c.Name, c, null, [], c.Frames.Select(f => new FramePair(new(c, f), null, [])).ToList())));
        return new(file, chains, before.ToJsonString() == after.ToJsonString());

        bool Wanted(AnimationChainSave chain) => only is null || only.Contains(chain.Name);
        static List<string> Shared(AnimationChainListSave of, AnimationChainListSave with) =>
            of.AnimationChains.Select(c => c.Name).Where(n => with.AnimationChains.Any(c => c.Name == n)).Distinct().ToList();
    }

    private static List<FramePair> Pair(AnimationChainSave old, FileValues oldValues, AnimationChainSave chain, FileValues newValues)
    {
        List<FieldChange> Changes(int o, int n) => Differences(oldValues.Frames[old.Frames[o]], newValues.Frames[chain.Frames[n]]);

        int most = Math.Min(old.Frames.Count, chain.Frames.Count), start = 0, end = 0;
        while (start < most && Changes(start, start).Count == 0) start++;
        while (end < most - start && Changes(old.Frames.Count - 1 - end, chain.Frames.Count - 1 - end).Count == 0) end++;

        var pairs = new List<FramePair>();
        for (int i = 0; i < Math.Max(old.Frames.Count, chain.Frames.Count) - end; i++)
        {
            FrameRef? o = i < old.Frames.Count - end ? new(old, old.Frames[i]) : null, n = i < chain.Frames.Count - end ? new(chain, chain.Frames[i]) : null;
            pairs.Add(new(o, n, o is null || n is null ? [] : Changes(i, i)));
        }
        for (int i = end; i > 0; i--) pairs.Add(new(new(old, old.Frames[^i]), new(chain, chain.Frames[^i]), []));
        return pairs;
    }

    /// <param name="Item">The shape (<c>rect/Hurt</c>) or event (<c>event/0</c>) the field is of; null for the file's, chain's or frame's own.</param>
    private readonly record struct Key(string? Item, string Field)
    {
        public override string ToString() => Item is null ? Field : $"{Item}.{Field}";
    }

    private sealed record FileValues(
        IReadOnlyDictionary<Key, string> File, IReadOnlyDictionary<AnimationChainSave, Dictionary<Key, string>> Chains,
        IReadOnlyDictionary<AnimationFrameSave, Dictionary<Key, string>> Frames);

    // Read from what describe --json writes, so a field added there is compared too.
    private static FileValues Values(string path, EditorAnimationFile source, FrameLengthUnit unit)
    {
        var doc = source.List;
        using var json = JsonDocument.Parse(EditJson.Render(w => AnimationDescriber.WriteJson(w, doc, path)));
        var file = new Dictionary<Key, string>();
        file[new(null, "coordinateType")] = source.OnDiskCoordinateType.ToString();
        Add(file, "unit", json.RootElement.GetProperty("unit"));
        if (json.RootElement.TryGetProperty("tokenFiles", out var tokenFiles))
            foreach (var tokens in tokenFiles.EnumerateArray()) Add(file, $"tokenFile.{tokens.GetProperty("alias").GetString()}", tokens.GetProperty("path"));

        var chains = new Dictionary<AnimationChainSave, Dictionary<Key, string>>(ReferenceEqualityComparer.Instance);
        var frames = new Dictionary<AnimationFrameSave, Dictionary<Key, string>>(ReferenceEqualityComparer.Instance);
        foreach (var (chain, element) in doc.AnimationChains.Zip(json.RootElement.GetProperty("chains").EnumerateArray()))
        {
            // The chain's length follows from its frames.
            chains[chain] = [];
            foreach (var p in element.EnumerateObject().Where(p => p.Name is not ("name" or "length" or "frames"))) Add(chains[chain], p.Name, p.Value);
            foreach (var (frame, values) in chain.Frames.Zip(element.GetProperty("frames").EnumerateArray()))
            {
                var fields = frames[frame] = FrameValues(values);
                fields[new(null, "length")] = AnimationDescriber.Num(unit.Convert(frame.FrameLength, FrameLengthUnit.Of(doc)));
                if (!source.UnsizedRegions.TryGetValue(frame, out var uv)) continue;
                foreach (var part in RegionParts) fields.Remove(part);
                fields[WholeRegion] = $"UV {AnimationDescriber.Num(uv.Left)},{AnimationDescriber.Num(uv.Top)},{AnimationDescriber.Num(uv.Right)},{AnimationDescriber.Num(uv.Bottom)}";
            }
        }
        return new(file, chains, frames);
    }

    // A UV region whose texture's size can't be read is one value, and so is the region it is compared with.
    private static readonly Key WholeRegion = new(null, "region");
    private static readonly Key[] RegionParts = [new(null, "region.x"), new(null, "region.y"), new(null, "region.width"), new(null, "region.height")];

    private static IReadOnlyDictionary<Key, string> WithWholeRegion(IReadOnlyDictionary<Key, string> values) =>
        !values.ContainsKey(RegionParts[0]) ? values
        : new Dictionary<Key, string>(values.Where(v => !RegionParts.Contains(v.Key))) { [WholeRegion] = string.Join(",", RegionParts.Select(p => values[p])) };

    private static Dictionary<Key, string> FrameValues(JsonElement frame)
    {
        var values = new Dictionary<Key, string>();
        foreach (var p in frame.EnumerateObject())
        {
            if (p.Name == "index") continue;
            if (p.Name is not ("shapes" or "events")) { Add(values, p.Name, p.Value); continue; }
            int index = 0;
            foreach (var item in p.Value.EnumerateArray())
            {
                bool isEvent = p.Name == "events";
                var name = isEvent ? $"event/{index++}" : $"{item.GetProperty("type").GetString()}/{item.GetProperty("name").GetString()}";
                var key = name;
                for (int n = 2; values.Keys.Any(k => k.Item == key); n++) key = $"{name}#{n}";
                // A rectangle's width and height are its scale again.
                foreach (var field in item.EnumerateObject().Where(f => f.Name != "address" && (isEvent || f.Name is not ("type" or "name" or "width" or "height"))))
                    Add(values, field.Name, field.Value, key);
            }
        }
        return values;
    }

    private static void Add(Dictionary<Key, string> values, string name, JsonElement value, string? item = null)
    {
        if (name == "tokens")
            // What the field is bound to. The token's value is the token file's, and the field's own is compared already.
            foreach (var token in value.EnumerateArray())
                Add(values, token.TryGetProperty("property", out var property) ? $"token.{property.GetString()}" : "token", token.GetProperty("token"), item);
        else if (value.ValueKind == JsonValueKind.Object)
            foreach (var p in value.EnumerateObject()) Add(values, $"{name}.{p.Name}", p.Value, item);
        else
            values[new(item, name)] = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText().ReplaceLineEndings("").Replace(" ", "");
    }

    private static List<FieldChange> Differences(IReadOnlyDictionary<Key, string> before, IReadOnlyDictionary<Key, string> after)
    {
        if (before.ContainsKey(WholeRegion) || after.ContainsKey(WholeRegion)) (before, after) = (WithWholeRegion(before), WithWholeRegion(after));

        // A shape or event only one side has is one change, not one for each of its fields.
        var (oldItems, newItems) = (Items(before), Items(after));
        var changes = oldItems.Except(newItems).Select(i => new FieldChange(i, Whole(before, i), null))
            .Concat(newItems.Except(oldItems).Select(i => new FieldChange(i, null, Whole(after, i)))).ToList();
        var shared = before.Keys.Union(after.Keys).Where(k => k.Item is not { } item || oldItems.Contains(item) && newItems.Contains(item));
        changes.InsertRange(0, shared.Where(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k))
            .Select(k => new FieldChange(k.ToString(), before.GetValueOrDefault(k), after.GetValueOrDefault(k))));
        if (changes.Count == 0 && !oldItems.SequenceEqual(newItems))
            changes.Add(new("shape order", string.Join(", ", oldItems), string.Join(", ", newItems)));
        return changes;

        static List<string> Items(IReadOnlyDictionary<Key, string> values) => values.Keys.Select(k => k.Item).OfType<string>().Distinct().ToList();
        static string Whole(IReadOnlyDictionary<Key, string> values, string item) =>
            string.Join(" ", values.Where(v => v.Key.Item == item && !v.Key.Field.StartsWith("keyframes.")).Select(v => $"{v.Key.Field}={v.Value}"));
    }
}
