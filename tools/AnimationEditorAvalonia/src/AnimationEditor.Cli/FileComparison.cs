using System.Text.Json;
using AnimationEditor.Core.Export;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Utilities;
using AnimationEditor.Editing;
using AnimationEditor.Views.Export;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Cli;

/// <summary>A frame of both files (or of one, when it was added or removed) as it is drawn when it starts, and what differs.</summary>
/// <param name="Pixels">How many pixels differ as drawn at 1x; null for an added or removed frame, and when a texture could not be read or the pictures are too large to draw.</param>
internal sealed record ComparedFrame(FramePair Pair, ExportTimelineFrame Before, ExportTimelineFrame After, int? Pixels)
{
    private const int MostFields = 4;

    public bool Differs => Pair.Before is null || Pair.After is null || Pair.Fields.Count > 0 || Pixels > 0;

    public string BeforeLabel => Pair.Before is { } frame ? $"{FramePair.AddressOf(frame)} BEFORE" : $"{Pair.Address} BEFORE: none";

    public string AfterLabel => Pair.After is not { } frame ? $"{Pair.Address} AFTER: removed"
        : $"{FramePair.AddressOf(frame)} AFTER: " + (Pair.Before is null ? "added" : Said);

    // "looks the same" would hide a length or a box that changed, since neither shows in the picture.
    private string Said
    {
        get
        {
            var said = Pair.Fields.Select(f => f.Short).ToList();
            if (said.Count > MostFields) said = [.. said.Take(MostFields - 1), $"{said.Count - MostFields + 1} more"];
            if (Pixels > 0) said.Insert(0, $"{Pixels} px changed");
            if (Pixels is null) said.Add("pixels not compared");
            return said.Count == 0 ? "looks the same" : string.Join("; ", said);
        }
    }
}

/// <summary>What <c>diff</c> prints about two files or folders.</summary>
internal interface IComparison
{
    /// <summary>True when there is nothing to report.</summary>
    bool Same { get; }

    /// <summary>True when the files hold the same data, also what is not compared field by field.</summary>
    bool SameData { get; }

    /// <summary>What could not be compared.</summary>
    IReadOnlyList<string> Warnings { get; }

    void WriteText(TextWriter o);

    void WriteJson(Utf8JsonWriter w);
}

/// <summary>Two animation files compared, in their fields and as drawn (<c>diff</c> and <c>render --before</c>).</summary>
internal sealed class FileComparison : IComparison
{
    private readonly AnimationComparison _data;
    private readonly Dictionary<object, ComparedFrame> _drawn;

    private FileComparison(AnimationComparison data, Dictionary<object, ComparedFrame> drawn, Func<AnimationFrameSave, string?> resolveTexture, IReadOnlyList<string> warnings)
    {
        _data = data;
        _drawn = drawn;
        ResolveTexture = resolveTexture;
        Warnings = warnings;
    }

    /// <summary>Every frame of the chains compared, in the new file's order.</summary>
    public IEnumerable<ComparedFrame> Frames => _data.Chains.SelectMany(c => c.Frames).Select(f => _drawn[f]);

    public Func<AnimationFrameSave, string?> ResolveTexture { get; }

    public IReadOnlyList<string> Warnings { get; }

    /// <summary>The frames that differ.</summary>
    public IReadOnlyList<ComparedFrame> ChangedFrames => Frames.Where(f => f.Differs).ToList();

    /// <summary>What differs besides the frames both files have: in the file itself, and in its chains.</summary>
    public IReadOnlyList<string> Notes => Same && !SameData ? [SameButData] : Lines(withFrames: false);

    /// <summary>Everything that differs, the frames included.</summary>
    public IReadOnlyList<string> AllLines => Same && !SameData ? [SameButData] : Lines(withFrames: true);

    /// <summary>One line for each texture path that changed and leads to the same picture.</summary>
    public IEnumerable<string> MovedTextures => _data.File.Where(f => f.SamePicture).Select(f => f.ToString());

    /// <summary>One line for each chain with another name in the new file.</summary>
    public IEnumerable<string> Renames => _data.Chains.Where(c => c.Renamed).Select(RenameLine);

    private string RenameLine(ChainPair chain) => $"{chain.Name}: renamed from {chain.Before!.Name}"
        + (chain.Guessed ? " (a guess: it shows the same pictures in the same order)"
            : chain.Frames.Any(f => f.Before is null || f.After is null || f.Fields.Count > 0) ? ""
            : chain.Frames.All(f => _drawn[f].Pixels == 0) ? " (every frame is the same)" : " (every frame has the same fields)");

    /// <summary>Compares the files, or returns null with <paramref name="error"/>. <paramref name="chain"/> is a name or glob either file has; null for everything.</summary>
    /// <param name="before">The old file; null when there was none, so all of the new one is added.</param>
    /// <param name="after">The new file; null when it is gone, so all of the old one is removed.</param>
    /// <param name="renamed">Old and new chain names known to be renames. One that does not fit the files is ignored.</param>
    public static FileComparison? Load(string? before, string? after, string? chain, string command, out string? error, IReadOnlyList<(string Old, string New)>? renamed = null)
    {
        if ((error = Check(before) ?? Check(after)) is not null) return null;
        string? Check(string? path) => path is null ? null : RenderPlanner.CheckChainFile(path, command);
        static EditorAnimationFile Open(string? path) =>
            path is null ? new(new AnimationChainListSave(), default, new Dictionary<AnimationFrameSave, FrameRegion>()) : AnimationFileLoader.Load(path);
        EditorAnimationFile oldFile, newFile;
        // In pixels, so files that store their regions differently compare.
        try { (oldFile, newFile) = (Open(before), Open(after)); }
        catch (Exception ex) { error = $"Could not read the files: {ex.Message}"; return null; }

        var (oldList, newList) = (oldFile.List, newFile.List);

        List<string>? only = null;
        if (chain is not null)
        {
            var all = new AnimationChainListSave { AnimationChains = [.. newList.AnimationChains, .. oldList.AnimationChains] };
            var expanded = EditSelectors.ExpandChains(all, chain);
            if (!expanded.Ok) { error = expanded.Error + NameHints.For(chain, all.AnimationChains.Select(c => c.Name).Distinct(), "chains"); return null; }
            only = expanded.Targets!.ToList();
        }
        var ofOldFile = oldList.AnimationChains.SelectMany(c => c.Frames).ToHashSet<object>(ReferenceEqualityComparer.Instance);
        string? Resolve(AnimationFrameSave frame) => RenderPlanner.TextureOf((ofOldFile.Contains(frame) ? before : after)!, frame);

        var problems = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        bool Readable(FrameRef frame)
        {
            if (Resolve(frame.Frame) is not { } path) return true;
            if (!problems.TryGetValue(path, out var problem)) problems[path] = problem = RenderCommand.TextureProblem(path, path)?.Message.TrimEnd('.');
            return problem is null;
        }
        using var textures = new SkiaTexturePixels();
        string? PictureOf(FrameRef frame) => Resolve(frame.Frame) is not { } path ? "" : Readable(frame) ? textures.PictureOf(path, frame.Frame) : null;
        var images = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        string? ImageOf(FrameRef frame)
        {
            if (Resolve(frame.Frame) is not { } path || !Readable(frame)) return null;
            if (!images.TryGetValue(path, out var image)) images[path] = image = textures.ImageOf(path);
            return image;
        }
        var data = AnimationCompare.Run(before ?? after!, oldFile, after ?? before!, newFile, PictureOf, ImageOf, only, renamed);
        // A file that is not there has no unit or format to differ in.
        if (before is null || after is null) data = data with { File = [] };

        static ExportTimelineFrame Draw(FrameRef? frame, AnimationChainListSave list) => frame is null ? new([], 0)
            : RenderPlanner.FrameAt(frame.Chain, FrameLengthUnit.Of(list), frame.Chain.Frames.IndexOf(frame.Frame), 0);

        var pairs = data.Chains.SelectMany(c => c.Frames).Select(p => new ComparedFrame(p, Draw(p.Before, oldList), Draw(p.After, newList), null)).ToList();
        // Both textures are looked at, so each one that is missing is named.
        var countable = pairs.Where(p => p.Pair is { Before: { } o, After: { } n } && Readable(o) & Readable(n)).ToList();
        var warnings = data.Unclear.Select(u => $"{Listed(u.Before, "and")} may have been renamed to {Listed(u.After, "or")}, which show the same pictures. More than one fits, so they count as removed and added. "
            + $"To compare two of them, say so with --renamed {Argument($"{u.Before[0]}={u.After[0]}")}, or rename one in a copy: aecli edit <old> --op \"rename-chain {Quoted(u.Before[0])} to={Quoted(u.After[0])}\" --out <copy>").ToList();
        // A look for renames reads the textures of other chains too.
        var used = pairs.SelectMany(p => new[] { p.Pair.Before, p.Pair.After }).OfType<FrameRef>().Select(f => Resolve(f.Frame)).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        warnings.AddRange(problems.Where(p => used.Contains(p.Key)).Select(p => p.Value).OfType<string>().Select(p => $"{p}, so the pixels of the frames that use it were not compared."));
        IReadOnlyList<int> counts;
        try { counts = StillImageRenderer.CountChangedPixels(countable.Select(p => (p.Before, p.After)).ToList(), Resolve); }
        catch (InvalidOperationException ex)
        {
            // The renderer's advice, to lower the scale, is no help here: pixels are counted at 1x.
            counts = [];
            warnings.Add($"No pixels were compared: {ex.Message.Split(" Lower the scale")[0]} Compare fewer frames with --chain.");
        }

        var drawn = new Dictionary<object, ComparedFrame>(ReferenceEqualityComparer.Instance);
        foreach (var pair in pairs) drawn[pair.Pair] = pair;
        foreach (var (pair, count) in countable.Zip(counts)) drawn[pair.Pair] = pair with { Pixels = count };
        return new(data, drawn, Resolve, warnings);

        static string Argument(string text) => text.Contains(' ') ? $"\"{text}\"" : text;
        static string Quoted(string name) => name.Contains(' ') ? $"\\\"{name}\\\"" : name;
        static string Listed(IReadOnlyList<string> names, string last) =>
            names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} {last} {names[^1]}";
    }

    /// <summary><see cref="Load"/> of two files, where a rename in <paramref name="renamed"/> that does not fit them is an error.</summary>
    public static FileComparison? LoadRenamed(string before, string after, string? chain, string command, IReadOnlyList<(string Old, string New)> renamed, out string? error)
    {
        if (renamed.Count > 0)
        {
            if ((error = RenderPlanner.CheckChainFile(before, command) ?? RenderPlanner.CheckChainFile(after, command)) is not null) return null;
            var (old, now) = (Names(before), Names(after));
            error = renamed.Select(r => Misfit(r.Old, before, old, after, now) ?? Misfit(r.New, after, now, before, old)).FirstOrDefault(e => e is not null);
            if (error is not null) return null;
        }
        return Load(before, after, chain, command, out error, renamed);

        static List<string> Names(string path) => AnimationFileReader.Read(path).Document!.AnimationChains.Select(c => c.Name).ToList();
        static string? Misfit(string name, string path, List<string> names, string other, List<string> otherNames) =>
            !names.Contains(name) ? $"No chain named '{name}' in {path}.{NameHints.For(name, names, "chains")}"
            : otherNames.Contains(name) ? $"The chain '{name}' is in {other} too, so it was not renamed." : null;
    }

    private IEnumerable<(ChainPair Chain, List<ComparedFrame> Frames)> Changed => _data.Chains
        .Select(chain => (Chain: chain, Frames: chain.Frames.Select(f => _drawn[f]).Where(f => f.Differs).ToList()))
        .Where(c => c.Chain.Before is null || c.Chain.After is null || c.Chain.Renamed || c.Chain.Fields.Count > 0 || c.Frames.Count > 0);

    public bool SameData => _data.SameData;

    public bool Same => _data.File.Count == 0 && !Changed.Any();

    private const string SameButData = "Nothing that describe shows differs, but the files do not hold the same data.";

    /// <summary>True when the caller's rename of a chain fits these files.</summary>
    public bool HasRename((string Old, string New) told) => _data.Chains.Any(c => c.Renamed && c.Before!.Name == told.Old && c.Name == told.New);

    private List<string> Lines(bool withFrames)
    {
        // Equal changes are one line, where the first of them is.
        var lines = new List<(string Text, ChangeGroup? Group)>();
        void Group(string key, string chain, int? index, int? was, Func<IReadOnlyList<int>, string> what, int? pixels = null)
        {
            var group = lines.Find(l => l.Group is not null && l.Text == key).Group;
            if (group is null) lines.Add((key, group = new ChangeGroup(what)));
            group.Places.Add((chain, index, was));
            if (pixels is { } n) group.Pixels.Add(n);
        }
        foreach (var (chain, frames) in Changed)
        {
            if (chain.Before is null || chain.After is null)
            {
                lines.Add(($"{chain.Name}: chain {(chain.Before is null ? "added" : "removed")} ({chain.Frames.Count} frames)", null));
                continue;
            }
            if (chain.Fields.Count > 0) Group($"chain {string.Join("; ", chain.Fields)}", chain.Name, null, null, _ => string.Join("; ", chain.Fields));
            foreach (var frame in withFrames ? frames : [])
            {
                var pair = frame.Pair;
                var where = pair.After ?? pair.Before!;
                int index = where.Chain.Frames.IndexOf(where.Frame), was = pair.Before is { } before ? before.Chain.Frames.IndexOf(before.Frame) : index;
                Group($"frame {pair.Before is null} {pair.After is null} {frame.Pixels is null} {string.Join("; ", pair.Fields)}", chain.Name, index, was, pixels => What(pair, pixels), frame.Pixels);
            }
        }
        return [.. _data.File.Select(f => f.ToString()), .. Renames, .. lines.Select(l => l.Group is null ? l.Text : $"{l.Group.Addresses()}: {l.Group.What(l.Group.Pixels)}")];
    }

    public void WriteText(TextWriter o)
    {
        foreach (var line in Lines(withFrames: true)) o.WriteLine(line);
        foreach (var warning in Warnings) o.WriteLine($"warning: {warning}");

        if (Same) { o.WriteLine(_data.SameData ? Warnings.Count == 0 ? "No differences." : "No differences in what could be compared." : SameButData); return; }
        var all = Frames.ToList();
        o.WriteLine($"{all.Count(f => f.Differs && f.Pair is { Before: not null, After: not null })} frame(s) changed, {all.Count(f => f.Pixels > 0)} of them look different; "
            + $"{all.Count(f => f.Pair.Before is null)} added, {all.Count(f => f.Pair.After is null)} removed.");
    }

    /// <summary>The places one change was made in, and the pixels it changed in each.</summary>
    private sealed record ChangeGroup(Func<IReadOnlyList<int>, string> What)
    {
        public List<(string Chain, int? Index, int? Was)> Places { get; } = [];

        public List<int> Pixels { get; } = [];

        // Walk/0-2, Run/0,3: what an address in an op looks like. A frame that moved is on its own, to say where it was.
        public string Addresses()
        {
            var parts = new List<string>();
            foreach (var chain in Places.GroupBy(p => p.Chain))
            {
                if (chain.Any(p => p.Index is null)) { parts.Add(chain.Key); continue; }
                var stayed = chain.Where(p => p.Index == p.Was).Select(p => p.Index!.Value).ToList();
                var ranges = new List<string>();
                for (int i = 0, end; i < stayed.Count; i = end + 1)
                {
                    for (end = i; end + 1 < stayed.Count && stayed[end + 1] == stayed[end] + 1; end++) { }
                    ranges.Add(end == i ? $"{stayed[i]}" : $"{stayed[i]}-{stayed[end]}");
                }
                if (ranges.Count > 0) parts.Add($"{chain.Key}/{string.Join(",", ranges)}");
                parts.AddRange(chain.Where(p => p.Index != p.Was).Select(p => $"{p.Chain}/{p.Index} (was {p.Was})"));
            }
            return string.Join(", ", parts);
        }
    }

    private static string What(FramePair pair, IReadOnlyList<int> pixels)
    {
        if (pair.Before is null || pair.After is null) return $"frame {(pair.Before is null ? "added" : "removed")}";
        return (pair.Fields.Count > 0 ? string.Join("; ", pair.Fields) : "same fields, other art") + (pixels.Count == 0 ? ""
            : pixels.Max() == 0 ? "; no pixels changed"
            : pixels.Min() == pixels.Max() ? $"; {pixels[0]} pixels changed" + (pixels.Count > 1 ? " in each" : "")
            : $"; {pixels.Min()} to {pixels.Max()} pixels changed");
    }

    public void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteBoolean("same", Same);
        if (Same && !_data.SameData) w.WriteString("note", SameButData);
        WriteFields(w, "file", _data.File);
        w.WriteStartArray("chains");
        foreach (var (chain, frames) in Changed)
        {
            w.WriteStartObject();
            w.WriteString("name", chain.Name);
            w.WriteString("change", chain.Renamed ? "renamed" : Kind(chain.Before, chain.After));
            if (chain.Renamed) w.WriteString("before", chain.Before!.Name);
            if (chain.Guessed) w.WriteBoolean("guess", true);
            WriteFields(w, "fields", chain.Fields);
            w.WriteStartArray("frames");
            foreach (var frame in frames)
            {
                w.WriteStartObject();
                w.WriteString("change", Kind(frame.Pair.Before, frame.Pair.After));
                if (frame.Pair.Before is { } before) w.WriteString("before", FramePair.AddressOf(before));
                if (frame.Pair.After is { } after) w.WriteString("after", FramePair.AddressOf(after));
                WriteFields(w, "fields", frame.Pair.Fields);
                if (frame.Pixels is { } pixels) w.WriteNumber("pixels", pixels);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteStartArray("warnings");
        foreach (var warning in Warnings) w.WriteStringValue(warning);
        w.WriteEndArray();
        w.WriteEndObject();
    }

    private static string Kind(object? before, object? after) => before is null ? "added" : after is null ? "removed" : "changed";

    internal static void WriteFields(Utf8JsonWriter w, string name, IReadOnlyList<FieldChange> changes)
    {
        w.WriteStartArray(name);
        foreach (var change in changes)
        {
            w.WriteStartObject();
            w.WriteString("field", change.Field);
            w.WriteString("before", change.Before);
            w.WriteString("after", change.After);
            if (change.SamePicture) w.WriteBoolean("samePicture", true);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }
}
