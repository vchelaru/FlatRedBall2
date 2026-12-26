using System.Globalization;
using AnimationEditor.Core.Export;
using AnimationEditor.Editing;
using AnimationEditor.Views.Export;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Cli;

/// <summary>What <c>render &lt;folder&gt; --before &lt;folder&gt;</c> shows of one file that differs.</summary>
internal static class FolderSections
{
    /// <summary>The file's part of the picture, and why it could not be compared or read, or null.</summary>
    public static (StillSection Section, string? Error) Of(FolderComparison.Entry entry)
    {
        var heading = entry.Change is "added" or "removed" ? $"{entry.File} ({entry.Change})" : entry.File;
        StillSection Text(params IEnumerable<string> lines) => new(heading, [.. lines], [], [], _ => null);

        if (entry.Change == "failed") return (Text($"could not be compared: {entry.Note}"), entry.Note);
        if (entry.Comparison is FileComparison compared)
        {
            var section = OfAnimations(heading, compared);
            return (entry.Change == "partlyCompared" ? section with { Lines = [.. section.Lines, .. compared.Warnings] } : section, null);
        }
        if (entry.Comparison is ItemComparison items)
            return (SequenceFileReader.IsSequenceFile(entry.File) ? OfSequences(Text(items.Changes.Select(c => c.ToString())), items, entry.Before, entry.After) : Text(items.Changes.Select(c => c.ToString())), null);
        if (entry.Note is not null) return (Text(entry.Note), entry.Change == "changed" ? null : entry.Note);
        if (entry.File.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase)) return (Text(), null);

        // diff only names an animation file that is new or gone; the picture shows its frames.
        return FileComparison.Load(entry.Before, entry.After, null, "render --before", out var error) is { } whole
            ? (OfAnimations(heading, whole), null) : (Text($"not drawn: {error}"), error);
    }

    private static StillSection OfAnimations(string heading, FileComparison compared)
    {
        var frames = compared.ChangedFrames;
        // A box shows only when shapes are drawn, and what changed is all there is to see here.
        bool shapes = frames.Any(f => f.Pair.Fields.Any(c => c.Subject.Contains('/') && !c.Subject.StartsWith("event/"))
            || (f.Pair.Before is null || f.Pair.After is null) && f.Before.Layers.Concat(f.After.Layers).Any(l => l.Shapes is { Count: > 0 }));
        // A file that is new or gone has one picture for each frame, not a pair with an empty side.
        bool added = compared.Frames.All(f => f.Pair.Before is null), removed = compared.Frames.All(f => f.Pair.After is null);
        return added || removed
            ? new(heading, compared.Notes, frames.Select(f => added ? f.After : f.Before).ToList(), frames.Select(f => f.Pair.Address).ToList(), compared.ResolveTexture, Shapes: shapes)
            : new(heading, compared.Notes, frames.SelectMany(f => new[] { f.Before, f.After }).ToList(), frames.SelectMany(f => new[] { f.BeforeLabel, f.AfterLabel }).ToList(), compared.ResolveTexture, 2, shapes);
    }

    // The times at which a block of the sequences that changed starts, when the change shows there.
    private static StillSection OfSequences(StillSection text, ItemComparison items, string? before, string? after)
    {
        var (old, now) = (Read(before), Read(after));
        var lines = text.Lines.ToList();
        var frames = new List<ExportTimelineFrame>();
        var labels = new List<string>();
        var resolvers = new List<Func<AnimationFrameSave, string?>>();
        string? Resolve(AnimationFrameSave frame) => resolvers.Select(r => r(frame)).FirstOrDefault(path => path is not null);

        foreach (var name in items.Changes.Where(c => c.Address.Length > 0).Select(c => c.Address.Split('/')[0]).Distinct())
        {
            var (o, n) = (old.Find(s => s.Name == name), now.Find(s => s.Name == name));
            var times = new[] { o, n }.OfType<SequenceSave>().SelectMany(s => s.Tracks).SelectMany(t => t.Chains.Select(c => c.Start).Concat((t.References ?? []).Select(r => r.Start))).Distinct().Order().ToList();
            if (times.Count == 0) continue;
            var (oldPlan, newPlan) = (Plan(before, o, times), Plan(after, n, times));
            if (o is null || n is null)
            {
                if ((oldPlan ?? newPlan) is not { } plan) continue;
                frames.AddRange(plan.Frames);
                labels.AddRange(times.Select(t => $"{name} {Seconds(t)}"));
                continue;
            }
            if (oldPlan is null || newPlan is null) continue;
            var pairs = oldPlan.Frames.Zip(newPlan.Frames).ToList();
            IReadOnlyList<int> counts;
            try { counts = StillImageRenderer.CountChangedPixels(pairs, Resolve); }
            catch (InvalidOperationException ex) { lines.Add($"{name} is not drawn: {ex.Message}"); continue; }
            if (counts.All(c => c == 0)) lines.Add($"{name} looks the same at the start of every block.");
            foreach (var ((time, count), pair) in times.Zip(counts).Zip(pairs).Where(p => p.First.Second > 0))
            {
                frames.AddRange([pair.First, pair.Second]);
                labels.AddRange([$"{name} {Seconds(time)} BEFORE", $"{name} {Seconds(time)} AFTER: {count} px changed"]);
            }
        }
        return text with { Lines = lines, Frames = frames, Labels = labels, ResolveTexture = Resolve, Group = before is null || after is null ? 1 : 2 };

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
