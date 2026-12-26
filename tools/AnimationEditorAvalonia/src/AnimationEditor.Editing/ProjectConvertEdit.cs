using AnimationEditor.Core.Conversions;
using AnimationEditor.Core.Paths;

namespace AnimationEditor.Editing;

/// <summary>
/// The editor's Convert to .achj (<see cref="AchxConversionPlan"/>, <see cref="AchxConversion"/>) without the editor: one
/// <c>.achx</c> or every one in a folder, with the sequences of the project that play them. A conversion that does not come out as
/// planned is undone, so every file is as it was.
/// </summary>
public static class ProjectConvertEdit
{
    /// <param name="path">An <c>.achx</c>, or a folder to convert every one of, subfolders included.</param>
    /// <param name="project">The folder searched for the sequences that play them.</param>
    /// <param name="recycle">Moves a converted <c>.achx</c>, and the old version of an updated <c>.seqj</c>, to the Recycle Bin and returns why it failed, or null; without it the <c>.achx</c> files stay.</param>
    /// <returns>The new <c>.achj</c> files, then the updated <c>.seqj</c> files, as the changed items.</returns>
    public static EditResult ToAchj(string path, string project, Func<string, string?>? recycle)
    {
        path = Path.GetFullPath(path);
        bool isFolder = Directory.Exists(path);
        if (!isFolder && FileConvertEdit.Check(path, "achj") is { } bad) return bad;
        var sources = isFolder ? AchxToAchjBatch.FindSources(path, skipCheckouts: true) : [path];
        if (sources.Count == 0) return Fail(EditErrorCode.NotFound, $"There are no .achx files in {path}.");

        var plan = AchxConversionPlan.Build(sources, Path.GetFullPath(project), OpenDocuments.None, skipCheckouts: true);
        string Named(string file) => Path.GetRelativePath(plan.SearchedFolder, file).Replace('\\', '/');

        if (!isFolder && plan.Skipped.FirstOrDefault() is { } skipped) return Fail(CodeOf(skipped), $"{Named(path)} is not converted: {Why(skipped)}");
        var stuck = plan.NotUpdated.Where(sequence => sequence.Plays.Count > 0).ToList();
        if (stuck.Count > 0)
            return new EditResult([],
                stuck.Select(sequence => $"{Named(sequence.Path)} plays a file to convert and cannot be updated: {Text(sequence.Problem!)} Make it writable and convert again. Nothing was written.").ToList(),
                [], stuck.Select(_ => EditErrorCode.IoFailed).ToList());

        var rollback = new FileRollback();
        foreach (var file in plan.Converted)
        {
            rollback.Remember(file.Target);
            if (recycle is not null) rollback.Remember(file.Source);
        }
        foreach (var sequence in plan.Updated) rollback.Remember(sequence.Path);

        ConversionOutcome outcome;
        try
        {
            outcome = AchxConversion.Run(plan, new ConversionSteps(
                _ => throw new InvalidOperationException("No file is open."),
                recycle ?? (_ => throw new InvalidOperationException("The originals are kept.")),
                (_, _) => throw new InvalidOperationException("No file is open."))
            {
                KeepOriginals = recycle is null,
                CallerUndoes = true,
            });
        }
        catch
        {
            rollback.Restore();
            throw;
        }
        if (outcome.Differences.Count > 0)
        {
            var notRestored = rollback.Restore();
            string end = notRestored.Count == 0 ? " Every file was put back as it was." : "";
            return new EditResult([], outcome.Differences.Select(difference => $"{difference}.{end}").ToList(), notRestored,
                outcome.Differences.Select(_ => EditErrorCode.IoFailed).ToList());
        }

        var warnings = plan.Skipped.Select(file => $"{Named(file.Source)} is left as it is: {Why(file)}").ToList();
        foreach (var file in plan.Converted)
        {
            warnings.AddRange(FileConvertEdit.Warnings(Named(file.Source), file.Drops));
            if (file.HasComments) warnings.Add($"{Named(file.Source)}: comments are not kept.");
        }
        warnings.AddRange(plan.NotUpdated.Select(sequence => $"{Named(sequence.Path)} was not updated: {Text(sequence.Problem!)}"));

        return new EditResult([.. plan.Converted.Select(file => file.Target), .. outcome.Updated], [], warnings) { Notes = Notes(plan, outcome, recycle is not null, Named) };
    }

    private static List<string> Notes(AchxConversionPlan plan, ConversionOutcome outcome, bool recycled, Func<string, string> named)
    {
        if (plan.SequenceSearch is not { } search) return [];
        int unreadable = plan.NotUpdated.Count();
        var notes = new List<string> { BrokenSequenceBlocks.SearchNote(plan.SearchedFolder, search.Files.Count - unreadable, unreadable, search.SkippedCheckouts) };
        notes.AddRange(plan.Updated.Select(sequence =>
            $"{named(sequence.Path)} now plays {string.Join(", ", sequence.Plays.Select(file => named(Path.ChangeExtension(file, AchxConversionPlan.TargetExtension))))}."));
        notes.Add(recycled
            ? $"{outcome.Converted.Count} .achx file(s) moved to the Recycle Bin. Code that loads one by name is not changed."
            : "The .achx files are kept. Code that loads one by name is not changed.");
        return notes;
    }

    private static string Why(PlannedFile file) => File.Exists(file.Target)
        ? $"{new FilePath(file.Target).NoPath} exists. Delete it to convert again, or delete {new FilePath(file.Source).NoPath} if the .achj replaces it."
        : Text(file.Problem!);

    private static string Text(ConversionProblem problem) =>
        problem.Detail.Length == 0 ? $"{problem.Why.TrimEnd('.')}." : $"{problem.Why.TrimEnd('.')}. {problem.Detail}";

    private static EditErrorCode CodeOf(PlannedFile file) =>
        File.Exists(file.Target) ? EditErrorCode.AlreadyExists
        : file.Problem!.Why.StartsWith("Not exact", StringComparison.Ordinal) ? EditErrorCode.WouldLoseData
        : EditErrorCode.IoFailed;

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
