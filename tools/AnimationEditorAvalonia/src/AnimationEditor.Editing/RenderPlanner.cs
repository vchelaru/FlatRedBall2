using AnimationEditor.Core.Export;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Sequences;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;
using System.Globalization;

namespace AnimationEditor.Editing;

/// <summary>What <c>aecli render</c> was asked to draw: a sequence or a chain, at times or (chains) frame indexes.</summary>
/// <param name="Name">The sequence or chain, or a glob of chains; null picks the file's only one.</param>
/// <param name="Times">Seconds; null when not given.</param>
/// <param name="Frames">Which chain frames, as a frame address selects them (<c>0,2-4</c>, <c>*</c>); null when not given.</param>
/// <param name="Pass">Sequence only: how many times a looping sequence has wrapped, so continuous tracks show their carried phase.</param>
public sealed record RenderRequest(string File, string? Name, IReadOnlyList<double>? Times, string? Frames, int Pass = 0);

/// <summary>The images to draw: one file-name stem, one caption (the time or frame, for a contact sheet) and one composed frame each, back to front, ready for the renderer.</summary>
/// <param name="Name">What a contact sheet is named after: the sequence or chain, or the file when several chains are drawn.</param>
/// <param name="Warnings">What to tell the caller about images that are drawn anyway (a time past the end of a looping sequence).</param>
public sealed record RenderPlan(
    string Name, IReadOnlyList<string> Stems, IReadOnlyList<string> Labels, IReadOnlyList<ExportTimelineFrame> Frames, Func<AnimationFrameSave, string?> ResolveTexture,
    IReadOnlyList<string> Warnings);

/// <summary>Builds a <see cref="RenderPlan"/> from a file with the editor's own scene logic; no drawing happens here.</summary>
public static class RenderPlanner
{
    /// <summary>Why a frame index is refused for a sequence.</summary>
    public const string FrameIsForChains = "--frame is for chains; use --at with a sequence.";

    /// <summary>The plan, or null with <paramref name="error"/>; <paramref name="usage"/> is true when the request itself is malformed.</summary>
    public static RenderPlan? Plan(RenderRequest request, out string? error, out bool usage)
    {
        usage = false;
        if (SequenceFileReader.IsSequenceFile(request.File))
            return PlanSequence(request, out error, out usage);

        error = CheckChainFile(request.File, "render");
        return error is null ? PlanChains(request, out error, out usage) : null;
    }

    // Every chain the request's glob matches, drawn one after the other; without a glob, its one chain.
    private static RenderPlan? PlanChains(RenderRequest request, out string? error, out bool usage)
    {
        if (request.Name is not { } pattern || !EditSelectors.IsGlob(pattern)
            || AnimationFileReader.Read(request.File).Document is not { } document || document.AnimationChains.Any(c => c.Name == pattern))
            return PlanChain(request, out error, out usage);

        var names = document.AnimationChains.Select(c => c.Name).Where(n => EditSelectors.GlobMatches(pattern, n)).Distinct().ToList();
        if (names.Count == 0) return PlanChain(request, out error, out usage);

        error = null; usage = false;
        var plans = new List<RenderPlan>();
        foreach (var name in names)
        {
            if (PlanChain(request with { Name = name }, out error, out usage) is not { } plan) return null;
            plans.Add(plan);
        }
        if (plans.Count == 1) return plans[0];
        return new RenderPlan(
            FileName(Path.GetFileNameWithoutExtension(request.File)), plans.SelectMany(p => p.Stems).ToList(),
            plans.SelectMany(p => p.Labels.Select(label => $"{p.Name} {label}")).ToList(),
            plans.SelectMany(p => p.Frames).ToList(), plans[0].ResolveTexture, []);
    }

    /// <summary>
    /// The images of several files side by side (a column per file, a row per frame of the chains they hold), or of one file's chains
    /// (a column per chain, a row per frame index). <see cref="RenderPlan.Frames"/> is row by row, with an empty frame where a column has
    /// none, and <see cref="RenderPlan.Labels"/> names the rows. Null with <paramref name="error"/> otherwise.
    /// </summary>
    /// <param name="chain">A chain name or glob; null for every chain.</param>
    /// <param name="times">Seconds to draw each chain at; null to draw frames.</param>
    /// <param name="frames">Which frames, as a frame address selects them; null for all.</param>
    public static (IReadOnlyList<string> Titles, RenderPlan Plan)? PlanColumns(
        IReadOnlyList<string> files, string? chain, IReadOnlyList<double>? times, string? frames, out string? error, out bool usage)
    {
        error = null; usage = false;
        var chainsOf = new List<AnimationChainListSave>();
        foreach (var file in files)
        {
            if (SequenceFileReader.IsSequenceFile(file)) { usage = true; error = $"{Path.GetFileName(file)} is a sequence file; only .achx/.achj files can be drawn in columns."; return null; }
            if ((error = CheckChainFile(file, "render --columns")) is not null) return null;
            chainsOf.Add(AnimationFileReader.Read(file).Document!);
        }

        var all = new AnimationChainListSave { AnimationChains = chainsOf.SelectMany(d => d.AnimationChains).ToList() };
        var names = all.AnimationChains.Select(c => c.Name).Distinct().ToList();
        if (chain is not null)
        {
            var expanded = EditSelectors.ExpandChains(all, chain);
            if (!expanded.Ok) { error = expanded.Error + NameHints.For(chain, names, "chains"); return null; }
            names = expanded.Targets!.ToList();
        }

        var textureOf = new Dictionary<AnimationFrameSave, string?>(ReferenceEqualityComparer.Instance);
        int FramesIn(int file, string name) => chainsOf[file].AnimationChains.FirstOrDefault(c => c.Name == name)?.Frames.Count ?? 0;
        bool byFile = files.Count > 1;
        if (names.All(name => Enumerable.Range(0, files.Count).All(file => FramesIn(file, name) == 0))) { error = "Nothing to draw: the chains have no frames."; return null; }

        // The frame indexes to draw as rows for these chains, item by item, so one written twice is drawn twice. A column may lack some.
        List<int>? indexes = null;
        if (times is null && frames is not null)
        {
            var (longest, longestName) = Enumerable.Range(0, files.Count).SelectMany(file => names.Select(name => (file, name))).MaxBy(c => FramesIn(c.file, c.name));
            indexes = [];
            foreach (var item in frames.Split(',', StringSplitOptions.TrimEntries).Where(item => item != "*"))
            {
                var parsed = EditSelectors.ParseIndexes(item, FramesIn(longest, longestName), longestName);
                if (parsed.Indexes is null) { usage = parsed.Code == EditErrorCode.InvalidAddress; error = $"{Path.GetFileName(files[longest])}: {parsed.Error}"; return null; }
                indexes.AddRange(parsed.Indexes);
            }
        }
        IReadOnlyList<int> IndexesOf(IReadOnlyList<string> group) =>
            indexes is null || frames!.Contains('*') ? Enumerable.Range(0, group.Max(name => Enumerable.Range(0, files.Count).Max(file => FramesIn(file, name)))).ToList() : indexes;

        // The chain's images in that file; none when the file does not have it, or it has none of the frames.
        RenderPlan? Cell(int file, string name, IReadOnlyList<int> rowFrames, out string? cellError, out bool cellUsage)
        {
            (cellError, cellUsage) = (null, false);
            var own = rowFrames.Where(i => i < FramesIn(file, name)).ToList();
            if (times is null ? own.Count == 0 : FramesIn(file, name) == 0)
                return new RenderPlan(name, [], [], [], _ => null, []);
            var plan = PlanChain(new RenderRequest(files[file], name, times, times is null ? string.Join(",", own) : frames), out cellError, out cellUsage);
            if (plan is null) { cellError = $"{Path.GetFileName(files[file])}: {cellError}"; return null; }
            foreach (var layer in plan.Frames.SelectMany(f => f.Layers)) textureOf[layer.Frame] = plan.ResolveTexture(layer.Frame);
            return plan;
        }

        var rows = new List<(string Label, IReadOnlyList<ExportTimelineFrame> Frames)>();
        void AddRows(IReadOnlyList<RenderPlan> cells, IReadOnlyList<int> rowFrames, string prefix)
        {
            foreach (var label in times is null ? rowFrames.Select(FrameLabel) : cells.MaxBy(c => c.Labels.Count)!.Labels)
                rows.Add((prefix + label, cells.Select(c => c.Labels.ToList().IndexOf(label) is var at and >= 0 ? c.Frames[at] : new ExportTimelineFrame([], 0)).ToList()));
        }

        var warnings = new List<string>();
        var cells = new List<RenderPlan>();
        foreach (var name in names)
        {
            var rowFrames = IndexesOf(byFile ? [name] : names);
            for (int file = 0; file < files.Count; file++)
            {
                if (Cell(file, name, rowFrames, out error, out usage) is not { } cell) return null;
                cells.Add(cell);
            }
            if (!byFile) continue;
            AddRows(cells, rowFrames, name + " ");
            cells.Clear();
        }
        if (!byFile && cells.Count > 0) AddRows(cells, IndexesOf(names), "");

        if (byFile)
            for (int file = 0; file < files.Count; file++)
                if (names.Where(n => chainsOf[file].AnimationChains.All(c => c.Name != n)).ToList() is { Count: > 0 } missing)
                    warnings.Add($"{Path.GetFileName(files[file])} does not have {string.Join(", ", missing.Select(n => $"'{n}'"))}, so its column is empty there.");

        // Files of one name in different folders are told apart by what was typed.
        var fileNames = files.Select(f => Path.GetFileName(f)).ToList();
        var titles = !byFile ? names : fileNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() == files.Count ? fileNames : files;
        return (titles, new RenderPlan(FileName(Path.GetFileNameWithoutExtension(files[0])), [], rows.Select(r => r.Label).ToList(),
            rows.SelectMany(r => r.Frames).ToList(), frame => textureOf.GetValueOrDefault(frame), warnings));
    }

    /// <summary>
    /// The chain to export as an animated image (the named one, or the file's only one), with a plan showing each of its frames
    /// once so every texture it plays can be checked; null with <paramref name="error"/> otherwise.
    /// </summary>
    public static (ExportSourceChain Source, RenderPlan Plan)? PlanAnimation(string file, string? name, out string? error, out bool usage)
    {
        usage = false;
        if ((error = CheckChainFile(file, "render")) is not null) return null;
        if (OpenChain(file, name, out error, out usage) is not var (chain, unit)) return null;
        var plan = PlanChain(new RenderRequest(file, chain.Name, null, "*"), out error, out usage);
        return plan is null ? null : (new ExportSourceChain(chain, unit), plan);
    }

    /// <summary>
    /// One pass of the sequence (the named one, or the file's only one) from time 0 as an animated image's frames, each the
    /// composition <c>render --at</c> draws at its start time, sampled at <paramref name="frameRate"/> with
    /// <paramref name="format"/>'s delays; null with <paramref name="error"/> otherwise. <see cref="RenderPlan.Stems"/> has one entry, for the file.
    /// </summary>
    public static RenderPlan? PlanSequenceAnimation(string file, string? name, AnimatedImageFormat format, int frameRate, out string? error, out bool usage)
    {
        if (OpenSequence(file, name, out error, out usage) is not var (document, index)) return null;
        string sequenceName = document.Save.Sequences[index].Name;
        double length = document.SequenceLength(index);
        if (length <= 0) { error = $"{sequenceName} has nothing to play."; return null; }

        var textureOf = new Dictionary<AnimationFrameSave, string?>(ReferenceEqualityComparer.Instance);
        var frames = format.Plan(length, time => SequenceLayers(document, index, time, 0, textureOf), frameRate);
        if (frames.All(f => f.Layers.Count == 0)) { error = $"{sequenceName}: nothing visible at any time."; return null; }
        return new RenderPlan(sequenceName, [FileName(sequenceName)], [], frames, frame => textureOf.GetValueOrDefault(frame), []);
    }

    /// <summary>Why <paramref name="file"/> cannot be read as an .achx/.achj, or null when it can. One of another kind is told every kind <paramref name="command"/> takes.</summary>
    public static string? CheckChainFile(string file, string command)
    {
        if (AchxFolderScanner.IsAchxPath(file)) return AnimationFileReader.Read(file).Error;
        var (who, kinds) = command switch
        {
            "diff" => (command, ".achx, .achj, .seqj and .tokens.json"),
            "render --before" => ("render --before", ".achx and .achj"),
            "render --columns" => ("render with columns", ".achx and .achj"),
            _ => (command, ".achx, .achj and .seqj"),
        };
        return $"{who} takes {kinds} files: {file}";
    }

    /// <summary>The named chain (or the file's only one) and its unit, or null with <paramref name="error"/>. The chain has at least one frame.</summary>
    internal static (AnimationChainSave Chain, FrameLengthUnit Unit)? OpenChain(string file, string? name, out string? error, out bool usage)
    {
        usage = false;
        AnimationChainListSave list;
        try { list = AnimationFileLoader.Load(file).List; }
        catch (Exception ex) { error = $"Could not read {Path.GetFileName(file)}: {ex.Message}"; return null; }

        int index = Pick(name, list.AnimationChains.Select(c => c.Name).ToList(), "chain", "--chain", "chains", out error, out usage);
        if (index < 0) return null;
        var chain = list.AnimationChains[index];
        if (chain.Frames.Count == 0) { error = $"Chain '{chain.Name}' has no frames."; return null; }
        return (chain, FrameLengthUnit.Of(list));
    }

    private static RenderPlan? PlanSequence(RenderRequest request, out string? error, out bool usage)
    {
        error = null; usage = false;
        if (request.Frames is not null) { usage = true; error = FrameIsForChains; return null; }
        if (OpenSequence(request.File, request.Name, out error, out usage) is not var (document, index)) return null;

        var times = request.Times ?? [0d];
        var textureOf = new Dictionary<AnimationFrameSave, string?>(ReferenceEqualityComparer.Instance);
        var frames = times.Select(time => new ExportTimelineFrame(SequenceLayers(document, index, time, request.Pass, textureOf), 0)).ToList();
        string name = document.Save.Sequences[index].Name;
        var labels = times.Select(t => Time(t) + "s" + (request.Pass > 0 ? $" pass {request.Pass}" : "")).ToList();
        var pastEnd = times.Select((t, i) => frames[i].Layers.Count == 0 ? PastEnd(document, index, t) : null).ToList();
        if (frames.All(f => f.Layers.Count == 0))
        {
            error = string.Join(". ", pastEnd.Select((message, i) => message ?? $"{name} at {labels[i]}: nothing visible"));
            return null;
        }
        return new RenderPlan(name, times.Select(t => Stem(name, Time(t) + PassSuffix(request.Pass))).ToList(), labels, frames, frame => textureOf.GetValueOrDefault(frame), pastEnd.OfType<string>().ToList());
    }

    /// <summary>
    /// The document and the index of the named sequence (or the file's only one), or null with <paramref name="error"/>: also when a
    /// source is missing, or the sequence or one it plays uses a chain, source or sequence that is not there or plays itself (as <c>check</c> says it).
    /// </summary>
    internal static (SequenceDocument Document, int Index)? OpenSequence(string file, string? name, out string? error, out bool usage)
    {
        usage = false;
        var read = SequenceFileReader.Read(file);
        if (read.Document is null) { error = read.Error; return null; }

        SequenceDocument document;
        try { document = SequenceDocument.Load(file); }
        catch (Exception ex) { error = $"Could not read {Path.GetFileName(file)}: {ex.Message}"; return null; }

        var sequences = document.Save.Sequences;
        int index = Pick(name, sequences.Select(s => s.Name).ToList(), "sequence", "--sequence", "sequences", out error, out usage);
        if (index < 0) return null;

        var missing = document.Save.Sources.Where(document.IsSourceMissing).ToList();
        if (missing.Count > 0) { error = $"Missing or unreadable source(s): {string.Join(", ", missing)}."; return null; }

        // WouldCycle(s, picked) is true for the picked sequence and every sequence it plays.
        string picked = sequences[index].Name;
        var asked = new SequenceListSave { Sources = document.Save.Sources, Sequences = sequences.Where(s => SequenceReferences.WouldCycle(sequences, s.Name, picked)).ToList() };
        var absent = SequenceCheck.Run(asked, file).Errors.Where(e => e.Code.StartsWith("missing-") || e.Code == "reference-cycle").Select(e => e.Message).ToList();
        if (absent.Count > 0) { error = string.Join(" ", absent); return null; }
        return (document, index);
    }

    /// <summary>The message for a <paramref name="time"/> at or past the end of a looping sequence, which shows nothing there; null otherwise.</summary>
    internal static string? PastEnd(SequenceDocument document, int index, double time)
    {
        var sequence = document.Save.Sequences[index];
        double length = document.SequenceLength(index);
        SequenceTimeline.WrapTime(time, length, out int passes);
        return sequence.Loop && passes > 0
            ? $"{Time(time)}s is past the end of {sequence.Name} ({Time(length)}s); use --pass for later loops"
            : null;
    }

    /// <summary>The code of an error <see cref="Plan"/> or <see cref="AtReport"/> gave.</summary>
    public static EditErrorCode CodeOf(string error) =>
        error.StartsWith("No ") || error.StartsWith("File not found") || error.StartsWith("Missing")
            || error.Contains(" has no chain '") || error.Contains("which does not exist") || error.Contains("not in the sources list") ? EditErrorCode.NotFound
        : error.Contains("', which plays '") ? EditErrorCode.WouldCycle
        : error.Contains("out of range") ? EditErrorCode.IndexOutOfRange
        : EditErrorCode.Unspecified;

    // What the sequence preview draws at time, back to front, as layers; records each shown frame's texture (resolved through the sprite's own source) in textureOf.
    private static List<ExportLayer> SequenceLayers(SequenceDocument document, int index, double time, int pass, Dictionary<AnimationFrameSave, string?> textureOf) =>
        SequenceScene.At(document, index, time, pass).Select(sprite =>
        {
            textureOf[sprite.Frame] = sprite.TexturePath;
            var sample = sprite.Sample();
            return new ExportLayer(sprite.Chain, sprite.Frame, sample.OffsetX, sample.OffsetY, sample.Color,
                ExportShapes.Sample(sprite.Chain, sprite.Unit, sprite.FrameIndex, sprite.ElapsedInFrame), sample.ScaleX, sample.ScaleY);
        }).ToList();

    private static RenderPlan? PlanChain(RenderRequest request, out string? error, out bool usage)
    {
        error = null; usage = false;
        if (request.Frames is not null && request.Times is not null) { usage = true; error = "give --frame or --at, not both."; return null; }

        if (OpenChain(request.File, request.Name, out error, out usage) is not var (chain, unit)) return null;

        var spots = new List<(int Frame, double Elapsed, string Stem, string Label)>();
        if (request.Times is { } times)
            foreach (double time in times)
            {
                var (frame, elapsed) = ChainClock.Locate(chain, time, unit);
                spots.Add((frame, elapsed, Stem(chain.Name, Time(time)), Time(time) + "s"));
            }
        else
            // Item by item, so a frame written twice is drawn twice.
            foreach (var item in (request.Frames ?? "0").Split(',', StringSplitOptions.TrimEntries))
            {
                var parsed = EditSelectors.ParseIndexes(item, chain.Frames.Count, chain.Name);
                if (parsed.Indexes is null) { usage = parsed.Code == EditErrorCode.InvalidAddress; error = parsed.Error; return null; }
                foreach (int frame in parsed.Indexes)
                    spots.Add((frame, 0, Stem(chain.Name, $"frame{frame}"), FrameLabel(frame)));
            }

        var frames = spots.Select(spot => FrameAt(chain, unit, spot.Frame, spot.Elapsed)).ToList();
        return new RenderPlan(chain.Name, spots.Select(s => s.Stem).ToList(), spots.Select(s => s.Label).ToList(), frames, frame => TextureOf(request.File, frame), []);
    }

    private static string FrameLabel(int frame) => $"frame {frame}";

    /// <summary>One frame of a chain as it is drawn <paramref name="elapsed"/> into it.</summary>
    public static ExportTimelineFrame FrameAt(AnimationChainSave chain, FrameLengthUnit unit, int frame, double elapsed)
    {
        var sample = KeyframeSampler.Sample(chain, unit, frame, elapsed);
        return new ExportTimelineFrame([new ExportLayer(chain, chain.Frames[frame], sample.OffsetX, sample.OffsetY, sample.Color,
            ExportShapes.Sample(chain, unit, frame, elapsed), sample.ScaleX, sample.ScaleY)], 0);
    }

    /// <summary>The path of a frame's texture, stored relative to <paramref name="file"/>; null when it has none.</summary>
    public static string? TextureOf(string file, AnimationFrameSave frame) =>
        string.IsNullOrEmpty(frame.TextureName) ? null
        : Path.GetFullPath(Path.IsPathRooted(frame.TextureName) ? frame.TextureName : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)) ?? "", frame.TextureName));

    // The index of the named item, or the only one when no name is given; -1 with an error (usage when the request is at fault).
    internal static int Pick(string? name, IReadOnlyList<string> names, string kind, string option, string plural, out string? error, out bool usage)
    {
        error = null; usage = false;
        if (name is null)
        {
            if (names.Count == 1) return 0;
            usage = true;
            error = names.Count == 0 ? $"the file has no {plural}." : $"{option} is needed; the file has several.{NameHints.For("", names, plural)}";
            return -1;
        }
        int found = names.ToList().FindIndex(n => n == name);
        if (found < 0)
        {
            // Names may differ only by case, so a name in another case is used only when it can mean one item.
            var inAnyCase = Enumerable.Range(0, names.Count).Where(i => string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (inAnyCase.Count == 1) found = inAnyCase[0];
        }
        if (found >= 0) return found;
        if (EditSelectors.IsGlob(name) && names.Where(n => EditSelectors.GlobMatches(name, n)).Distinct().ToList() is { Count: > 0 } matches)
        {
            usage = true;
            error = $"{option} takes one {kind} name here; '{name}' matches {string.Join(", ", matches.Select(m => $"'{m}'"))}.";
            return -1;
        }
        error = $"No {kind} named '{name}'." + NameHints.For(name, names, plural);
        return -1;
    }

    private static string PassSuffix(int pass) => pass > 0 ? "_pass" + pass.ToString(CultureInfo.InvariantCulture) : "";

    private static string Time(double seconds) => seconds.ToString("0.######", CultureInfo.InvariantCulture);

    private static string Stem(string name, string suffix) => FileName($"{name}_{suffix}");

    public static string FileName(string text)
    {
        var bad = Path.GetInvalidFileNameChars();
        return new string(text.Select(c => Array.IndexOf(bad, c) >= 0 ? '_' : c).ToArray());
    }
}
