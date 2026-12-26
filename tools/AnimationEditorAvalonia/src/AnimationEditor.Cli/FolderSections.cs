using System.Globalization;
using AnimationEditor.Core.Export;
using AnimationEditor.Editing;
using AnimationEditor.Views.Export;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Cli;

/// <summary>What <c>render &lt;folder&gt; --before &lt;folder&gt;</c> shows of one file that differs.</summary>
internal static class FolderSections
{
    /// <summary>The file's parts of the picture, under one heading, and what could not be compared, read or drawn.</summary>
    public static (IReadOnlyList<StillSection> Sections, IReadOnlyList<(string Code, string Message)> Errors) Of(FolderComparison.Entry entry)
    {
        var heading = entry.Change is "added" or "removed" ? $"{entry.File} ({entry.Change})" : entry.File;
        StillSection Text(params IEnumerable<string> lines) => new(heading, [.. lines], [], [], _ => null);
        (IReadOnlyList<StillSection>, IReadOnlyList<(string, string)>) Failed(string line, string error) => ([Text(line)], [(RenderPlanner.CodeOf(error).ToString(), error)]);

        if (entry.Change == "failed") return Failed($"could not be compared: {entry.Note}", entry.Note!);
        if (entry.Comparison is FileComparison compared) return OfAnimations(Text(), entry, compared);
        if (entry.Comparison is ItemComparison items)
        {
            var text = Text(items.Changes.Select(c => c.ToString()));
            return SequenceFileReader.IsSequenceFile(entry.File) ? OfSequences(text, items, entry.Before, entry.After) : ([text], []);
        }
        if (entry.Note is not null) return entry.Change == "changed" ? ([Text(entry.Note)], []) : Failed(entry.Note, entry.Note);
        if (entry.File.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase)) return ([Text()], []);

        // diff only names an animation file that is new or gone; the picture shows its frames.
        return FileComparison.Load(entry.Before, entry.After, null, "render --before", out var error) is { } whole ? OfAnimations(Text(), entry, whole) : Failed($"not drawn: {error}", error!);
    }

    // Frames that have no texture are nothing wrong; a texture that is missing is.
    private static IEnumerable<(string Code, string Message)> Wrong(IEnumerable<(string Code, string Message)> problems) => problems.Where(p => p.Code != nameof(EditErrorCode.Unspecified));

    private static (IReadOnlyList<StillSection> Sections, IReadOnlyList<(string Code, string Message)> Errors) OfAnimations(StillSection text, FolderComparison.Entry entry, FileComparison compared)
    {
        IEnumerable<string> warnings = entry.Change == "partlyCompared" ? compared.Warnings : [];
        var frames = compared.ChangedFrames;
        if (frames.Count == 0) return ([text with { Lines = [.. compared.Notes, .. warnings] }], []);
        // What cannot be shown is said, with every frame that changed.
        if (RenderCommand.TextureErrors(frames.SelectMany(f => new[] { f.Before, f.After }).ToList(), compared.ResolveTexture) is { Count: > 0 } problems)
            return ([text with { Lines = [.. compared.AllLines, .. warnings, .. problems.Select(p => $"not drawn: {p.Message}")] }], Wrong(problems).ToList());

        // A box shows only when shapes are drawn, and what changed is all there is to see here.
        bool shapes = frames.Any(f => f.Pair.Fields.Any(c => c.Subject.Contains('/') && !c.Subject.StartsWith("event/"))
            || (f.Pair.Before is null || f.Pair.After is null) && HasShapes(f.Before, f.After));
        text = text with { Lines = [.. compared.Notes, .. warnings], ResolveTexture = compared.ResolveTexture, Shapes = shapes };
        // A file that is new or gone has one picture for each frame, not a pair with an empty side.
        return ([entry.Before is null || entry.After is null
            ? text with { Frames = frames.Select(f => entry.Before is null ? f.After : f.Before).ToList(), Labels = frames.Select(f => f.Pair.Address).ToList() }
            : text with { Frames = frames.SelectMany(f => new[] { f.Before, f.After }).ToList(), Labels = frames.SelectMany(f => new[] { f.BeforeLabel, f.AfterLabel }).ToList(), Group = 2 }], []);
    }

    private static bool HasShapes(params IEnumerable<ExportTimelineFrame> frames) => frames.SelectMany(f => f.Layers).Any(l => l.Shapes is { Count: > 0 });

    // The times at which a block of the sequences that changed starts, when the change shows there: pairs, then the sequences that are new or gone.
    private static (IReadOnlyList<StillSection> Sections, IReadOnlyList<(string Code, string Message)> Errors) OfSequences(StillSection text, ItemComparison items, string? before, string? after)
    {
        var (old, now) = (Read(before), Read(after));
        var lines = text.Lines.ToList();
        var errors = new List<(string Code, string Message)>();
        var (pairFrames, pairLabels) = (new List<ExportTimelineFrame>(), new List<string>());
        var (frames, labels) = (new List<ExportTimelineFrame>(), new List<string>());
        bool shapesDiffer = false;
        var resolvers = new List<Func<AnimationFrameSave, string?>>();
        string? Resolve(AnimationFrameSave frame) => resolvers.Select(r => r(frame)).FirstOrDefault(path => path is not null);

        foreach (var name in items.Changes.Select(c => c.Sequence).OfType<string>().Distinct())
        {
            var (o, n) = (old.Find(s => s.Name == name), now.Find(s => s.Name == name));
            var times = new[] { o, n }.OfType<SequenceSave>().SelectMany(s => s.Tracks).SelectMany(t => t.Chains.Select(c => c.Start).Concat((t.References ?? []).Select(r => r.Start))).Distinct().Order().ToList();
            if (times.Count == 0) continue;
            var (oldPlan, newPlan) = (Plan(before, o, times), Plan(after, n, times));
            if (o is null || n is null)
            {
                if ((oldPlan ?? newPlan) is not { } plan || !Readable(plan.Frames, $"{name} is not drawn")) continue;
                frames.AddRange(plan.Frames);
                // In a new or removed file the heading says it.
                labels.AddRange(times.Select(t => $"{name} {Seconds(t)}{(before is null || after is null ? "" : o is null ? ": sequence added" : ": sequence removed")}"));
                continue;
            }
            if (oldPlan is null || newPlan is null) continue;
            var pairs = oldPlan.Frames.Zip(newPlan.Frames).ToList();
            // A texture that is missing on both sides would count as the same picture.
            if (!Readable([.. oldPlan.Frames, .. newPlan.Frames], $"{name} could not be compared")) continue;
            IReadOnlyList<int> counts;
            try { counts = StillImageRenderer.CountChangedPixels(pairs, Resolve); }
            catch (InvalidOperationException ex) { lines.Add($"{name} is not drawn: {ex.Message}"); continue; }
            if (counts.All(c => c == 0)) lines.Add($"{name} looks the same at the start of every block.");
            foreach (var ((time, count), pair) in times.Zip(counts).Zip(pairs).Where(p => p.First.Second > 0))
            {
                pairFrames.AddRange([pair.First, pair.Second]);
                shapesDiffer |= ShapesOf(pair.First) != ShapesOf(pair.Second);
                pairLabels.AddRange([$"{name} {Seconds(time)} BEFORE", $"{name} {Seconds(time)} AFTER: {count} px changed"]);
            }
        }
        var sections = new List<StillSection> { text with { Lines = lines, Frames = pairFrames, Labels = pairLabels, ResolveTexture = Resolve, Group = 2, Shapes = shapesDiffer } };
        // Their own part, since single tiles would shift the pairs apart.
        if (frames.Count > 0) sections.Add(new(null, [], frames, labels, Resolve, Shapes: HasShapes(frames)));
        return (sections, errors.Distinct().ToList());

        bool Readable(IReadOnlyList<ExportTimelineFrame> shown, string what)
        {
            var problems = RenderCommand.TextureErrors(shown, Resolve);
            lines.AddRange(problems.Select(p => $"{what}: {p.Message}"));
            errors.AddRange(Wrong(problems));
            return problems.Count == 0;
        }

        static string ShapesOf(ExportTimelineFrame frame) => string.Join(";", frame.Layers.SelectMany(l => l.Shapes ?? []).Select(s => $"{s} {string.Join(",", s.Points ?? [])}"));
        static List<SequenceSave> Read(string? path) => path is null ? [] : SequenceFileReader.Read(path).Document?.Sequences ?? [];
        static string Seconds(double time) => time.ToString("0.###", CultureInfo.InvariantCulture) + "s";
        RenderPlan? Plan(string? path, SequenceSave? sequence, IReadOnlyList<double> times)
        {
            if (path is null || sequence is null) return null;
            var plan = RenderPlanner.Plan(new RenderRequest(path, sequence.Name, times, null), out var error, out _);
            if (plan is null) lines.Add($"{sequence.Name}{(path == before && after is not null ? " BEFORE" : "")} is not drawn: {error}");
            else resolvers.Add(plan.ResolveTexture);
            return plan;
        }
    }
}
