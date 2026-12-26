using System.Globalization;
using System.Text.Json;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>A field two files store differently; null on the side that does not have it.</summary>
public sealed record FieldChange(string Field, string? Before, string? After)
{
    /// <summary>The shape, event or group of fields it belongs to: <c>rect/Hurt</c>, <c>offset</c>, <c>length</c>.</summary>
    public string Subject { get; init; } = Field.Split('.')[0];

    /// <summary>True when a whole shape or event was added or removed.</summary>
    public bool WholeItem { get; init; }

    /// <summary>True for a texture path that changed and leads to the same picture.</summary>
    public bool SamePicture { get; init; }

    public override string ToString() => $"{Field} {Before ?? "none"} -> {After ?? "none"}" + (SamePicture ? " (the path changed, the picture is the same)" : "");

    /// <summary>The change in few words, for a label: a whole shape is only <c>added</c> or <c>removed</c>, and numbers have at most three decimals.</summary>
    public string Short
    {
        get
        {
            if (WholeItem) return $"{Field} {(Before is null ? "added" : "removed")}";
            var (before, after) = (Rounded(Before), Rounded(After));
            return before == after ? ToString() : $"{Field} {before} -> {after}";

            static string Rounded(string? value) => value is null ? "none"
                : value.Contains('.') && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number.ToString("0.###", CultureInfo.InvariantCulture) : value;
        }
    }
}

/// <summary>A frame of the old file and the frame of the new one it became. One of them is null for a frame added or removed.</summary>
public sealed record FramePair(FrameRef? Before, FrameRef? After, IReadOnlyList<FieldChange> Fields)
{
    /// <summary>Where the frame is in the new file, or was in the old one when it is gone.</summary>
    public string Address => AddressOf(After ?? Before!);

    public static string AddressOf(FrameRef frame) => $"{frame.Chain.Name}/{frame.Chain.Frames.IndexOf(frame.Frame)}";
}

/// <summary>A chain that is in either file, with every frame of it. One of the chains is null when it was added or removed.</summary>
public sealed record ChainPair(string Name, AnimationChainSave? Before, AnimationChainSave? After, IReadOnlyList<FieldChange> Fields, IReadOnlyList<FramePair> Frames)
{
    /// <summary>True when the chain has another name in the new file. No file says so: the caller does, or it is told from the frames.</summary>
    public bool Renamed => Before is not null && After is not null && Before.Name != After.Name;

    /// <summary>True for a rename told from the pictures only, because the frames differ in something else.</summary>
    public bool Guessed { get; init; }
}

/// <summary>What differs between two animation files, in the values <c>describe</c> shows.</summary>
/// <param name="File">Differences in the file's own settings and the order of its chains.</param>
/// <param name="Chains">Every chain of the new file in its order, then the ones that are gone.</param>
/// <param name="SameData">True when the files hold the same data, also what <c>describe</c> does not show.</param>
public sealed record AnimationComparison(IReadOnlyList<FieldChange> File, IReadOnlyList<ChainPair> Chains, bool SameData)
{
    /// <summary>Old and new chain names that could be renames of each other in more than one way, so none is taken for one.</summary>
    public IReadOnlyList<(IReadOnlyList<string> Before, IReadOnlyList<string> After)> Unclear { get; init; } = [];
}

/// <summary>
/// Compares two animation files: chains by name, then the ones left over by their frames, for a chain that was renamed; frames in order. Frames at the start and the end of a chain that are the same in both
/// are matched first, so a frame added in the middle does not make every later one count as changed.
/// </summary>
public static class AnimationCompare
{
    /// <param name="pictureOf">Identifies what a frame shows of its texture: equal for equal pixels, empty when there are none to see, null when it cannot be read.</param>
    /// <param name="imageOf">Identifies the whole image a frame's texture path leads to: equal for equal images, null when it cannot be read.</param>
    /// <param name="only">The chain names to compare; null for all, and the order of the chains.</param>
    /// <param name="renamed">Old and new chain names known to be renames. One is ignored when the old name is not only in the old file, or the new one not only in the new file.</param>
    public static AnimationComparison Run(string oldPath, EditorAnimationFile oldFile, string newPath, EditorAnimationFile newFile,
        Func<FrameRef, string?> pictureOf, Func<FrameRef, string?> imageOf, IReadOnlyCollection<string>? only = null, IReadOnlyList<(string Old, string New)>? renamed = null)
    {
        bool SameImage(FrameRef o, FrameRef n) => imageOf(o) is { } image && image == imageOf(n);
        var (before, after) = (oldFile.List, newFile.List);
        // Lengths in the new file's unit, so a file whose unit changed compares by how long its frames play.
        var unit = FrameLengthUnit.Of(after);
        var (oldValues, newValues) = (Values(oldPath, oldFile, unit), Values(newPath, newFile, unit));
        var file = Differences(oldValues.File, newValues.File);
        var (renames, unclear) = Renames(before, oldValues, after, newValues, pictureOf, SameImage, renamed ?? []);
        if (only is null)
        {
            var (oldNames, names) = (before.AnimationChains.Select(c => renames.FirstOrDefault(r => r.Value.Old == c).Key?.Name ?? c.Name).ToList(), after.AnimationChains.Select(c => c.Name).ToList());
            var (oldOrder, newOrder) = (oldNames.Where(names.Contains).Distinct().ToList(), names.Where(oldNames.Contains).Distinct().ToList());
            if (!oldOrder.SequenceEqual(newOrder)) file.Add(new("chain order", string.Join(", ", oldOrder), string.Join(", ", newOrder)));
        }

        var gone = before.AnimationChains.ToList();
        gone.RemoveAll(c => renames.Values.Any(r => r.Old == c));
        var chains = new List<ChainPair>();
        foreach (var chain in after.AnimationChains)
        {
            var rename = renames.GetValueOrDefault(chain);
            var old = rename.Old ?? gone.FirstOrDefault(c => c.Name == chain.Name);
            if (old is not null) gone.Remove(old);
            if (!Wanted(chain) && !(old is not null && Wanted(old))) continue;
            chains.Add(new(chain.Name, old, chain,
                old is null ? [] : Differences(oldValues.Chains[old], newValues.Chains[chain]),
                old is null ? chain.Frames.Select(f => new FramePair(null, new(chain, f), [])).ToList() : Pair(old, oldValues, chain, newValues, SameImage)) { Guessed = rename.Guessed });
        }
        chains.AddRange(gone.Where(Wanted).Select(c => new ChainPair(c.Name, c, null, [], c.Frames.Select(f => new FramePair(new(c, f), null, [])).ToList())));
        // Every frame of a sheet that moved has the new path, which is one change.
        file.AddRange(chains.SelectMany(c => c.Frames).Where(p => p is { Before: { } o, After: { } n } && o.Frame.TextureName != n.Frame.TextureName && p.Fields.All(f => f.Field != Texture.Field))
            .Select(p => (Before: p.Before!.Frame.TextureName, After: p.After!.Frame.TextureName)).Distinct()
            .Select(path => new FieldChange(Texture.Field, path.Before, path.After) { SamePicture = true }));
        return new(file, chains, before.ToJsonString() == after.ToJsonString())
        {
            Unclear = unclear.Where(u => only is null || u.Before.Concat(u.After).Any(only.Contains)).ToList(),
        };

        bool Wanted(AnimationChainSave chain) => only is null || only.Contains(chain.Name);
    }

    // For each new chain that was renamed, the old one: those the caller names, then the chains only one file names, matched when their
    // frames are the same in everything, then (a guess) when they show the same pictures in the same order. More than one fit on either side is no match.
    private static (Dictionary<AnimationChainSave, (AnimationChainSave Old, bool Guessed)> Renames, List<(IReadOnlyList<string> Before, IReadOnlyList<string> After)> Unclear) Renames(
        AnimationChainListSave before, FileValues oldValues, AnimationChainListSave after, FileValues newValues,
        Func<FrameRef, string?> pictureOf, Func<FrameRef, FrameRef, bool> sameImage, IReadOnlyList<(string Old, string New)> known)
    {
        static List<AnimationChainSave> OnlyIn(AnimationChainListSave of, AnimationChainListSave other) =>
            of.AnimationChains.Where(c => c.Frames.Count > 0 && other.AnimationChains.All(o => o.Name != c.Name)).ToList();
        static AnimationChainSave? OnlyOne(AnimationChainListSave of, AnimationChainListSave other, string name) =>
            other.AnimationChains.Exists(c => c.Name == name) ? null : of.AnimationChains.Find(c => c.Name == name);
        var (gone, added) = (OnlyIn(before, after), OnlyIn(after, before));
        var renames = new Dictionary<AnimationChainSave, (AnimationChainSave Old, bool Guessed)>(ReferenceEqualityComparer.Instance);
        var unclear = new List<(IReadOnlyList<string>, IReadOnlyList<string>)>();
        foreach (var (oldName, newName) in known)
            if (OnlyOne(before, after, oldName) is { } old && OnlyOne(after, before, newName) is { } now) renames[now] = (old, false);
        gone.RemoveAll(c => renames.Values.Any(r => r.Old == c));
        added.RemoveAll(renames.ContainsKey);

        // The new path of each old one that leads to the same image, so a sheet that moved does not make a sure rename a guess.
        static Dictionary<string, FrameRef> ByTexture(AnimationChainListSave list) => list.AnimationChains.SelectMany(c => c.Frames, (c, f) => new FrameRef(c, f))
            .Where(f => !string.IsNullOrEmpty(f.Frame.TextureName)).DistinctBy(f => f.Frame.TextureName).ToDictionary(f => f.Frame.TextureName);
        var moved = new Dictionary<string, string>();
        if (gone.Count > 0 && added.Count > 0)
        {
            var (oldTextures, newTextures) = (ByTexture(before), ByTexture(after));
            foreach (var (path, frame) in oldTextures.Where(t => !newTextures.ContainsKey(t.Key)))
                if (newTextures.FirstOrDefault(t => !oldTextures.ContainsKey(t.Key) && sameImage(frame, t.Value)).Key is { } now) moved[path] = now;
        }
        foreach (bool guess in new[] { false, true })
        {
            if (gone.Count == 0 || added.Count == 0) break;
            string? Frames(AnimationChainSave chain, FileValues values) => guess ? Pictures(chain)
                : string.Join("\n", chain.Frames.Select(f => string.Join("|", values.Frames[f].Select(v => $"{v.Key}={(v.Key == Texture ? moved.GetValueOrDefault(v.Value, v.Value) : v.Value)}").Order(StringComparer.Ordinal))));
            var byFrames = added.ToLookup(c => Frames(c, newValues));
            foreach (var old in gone.GroupBy(c => Frames(c, oldValues)).Where(g => g.Key is not null).ToList())
            {
                var fits = byFrames[old.Key].ToList();
                if (fits.Count == 0) continue;
                if (old.Count() == 1 && fits.Count == 1) renames[fits[0]] = (old.First(), guess);
                else if (guess) unclear.Add((old.Select(c => c.Name).ToList(), fits.Select(c => c.Name).ToList()));
            }
            gone.RemoveAll(c => renames.Values.Any(r => r.Old == c));
            added.RemoveAll(renames.ContainsKey);
        }
        return (renames, unclear);

        // Null when a picture cannot be read, or there is none to see in any frame: that says nothing about which chain it was.
        string? Pictures(AnimationChainSave chain)
        {
            var pictures = chain.Frames.Select(f => pictureOf(new(chain, f))).ToList();
            return pictures.Contains(null) || pictures.All(p => p!.Length == 0) ? null
                : string.Join("\n", chain.Frames.Zip(pictures, (f, p) => p!.Length == 0 ? "" : $"{p} {f.FlipHorizontal} {f.FlipVertical} {f.FlipDiagonal}"));
        }
    }

    private static List<FramePair> Pair(AnimationChainSave old, FileValues oldValues, AnimationChainSave chain, FileValues newValues, Func<FrameRef, FrameRef, bool> sameImage)
    {
        List<FieldChange> Changes(int o, int n)
        {
            var changes = Differences(oldValues.Frames[old.Frames[o]], newValues.Frames[chain.Frames[n]]);
            if (changes.Find(c => c.Field == Texture.Field) is { } texture && sameImage(new(old, old.Frames[o]), new(chain, chain.Frames[n]))) changes.Remove(texture);
            return changes;
        }

        return Align(old.Frames.Count, chain.Frames.Count, (o, n) => Changes(o, n).Count == 0).Select(p => new FramePair(
            p.Old is { } o ? new(old, old.Frames[o]) : null, p.New is { } n ? new(chain, chain.Frames[n]) : null,
            p is { Old: { } i, New: { } j } ? Changes(i, j) : [])).ToList();
    }

    /// <summary>Which item of an old list became which of a new one, in order: the same ones at both ends first, then by position. Null for one added or removed.</summary>
    internal static IEnumerable<(int? Old, int? New)> Align(int oldCount, int newCount, Func<int, int, bool> same)
    {
        int most = Math.Min(oldCount, newCount), start = 0, end = 0;
        while (start < most && same(start, start)) start++;
        while (end < most - start && same(oldCount - 1 - end, newCount - 1 - end)) end++;

        for (int i = 0; i < Math.Max(oldCount, newCount) - end; i++) yield return (i < oldCount - end ? i : null, i < newCount - end ? i : null);
        for (int i = end; i > 0; i--) yield return (oldCount - i, newCount - i);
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

    private static readonly Key Texture = new(null, "texture");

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
        var changes = oldItems.Except(newItems).Select(i => new FieldChange(i, Whole(before, i), null) { Subject = i, WholeItem = true })
            .Concat(newItems.Except(oldItems).Select(i => new FieldChange(i, null, Whole(after, i)) { Subject = i, WholeItem = true })).ToList();
        var shared = before.Keys.Union(after.Keys).Where(k => k.Item is not { } item || oldItems.Contains(item) && newItems.Contains(item));
        changes.InsertRange(0, shared.Where(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k))
            .Select(k => new FieldChange(k.ToString(), before.GetValueOrDefault(k), after.GetValueOrDefault(k)) { Subject = k.Item ?? k.Field.Split('.')[0] }));
        if (changes.Count == 0 && !oldItems.SequenceEqual(newItems))
            changes.Add(new("shape order", string.Join(", ", oldItems), string.Join(", ", newItems)));
        return changes;

        static List<string> Items(IReadOnlyDictionary<Key, string> values) => values.Keys.Select(k => k.Item).OfType<string>().Distinct().ToList();
        static string Whole(IReadOnlyDictionary<Key, string> values, string item) =>
            string.Join(" ", values.Where(v => v.Key.Item == item && !v.Key.Field.StartsWith("keyframes.")).Select(v => $"{v.Key.Field}={v.Value}"));
    }
}
