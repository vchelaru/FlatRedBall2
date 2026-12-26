using AnimationEditor.Core.IO;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>Warnings for the sequence blocks a chain rename or delete left without a chain (#1949). Reads only.</summary>
internal static class BrokenSequenceBlocks
{
    private const int MaxListed = 10;

    /// <summary>The chain names of <paramref name="document"/> before <paramref name="ops"/> run, or null when no op renames or deletes a chain.</summary>
    public static IReadOnlyList<string>? ChainsAtRisk(AnimationChainListSave document, IReadOnlyList<EditOp> ops)
    {
        foreach (var op in ops)
            if (op.Spec.Name is "rename-chain" or "delete-chain")
                return document.AnimationChains.Select(c => c.Name).ToList();
        return null;
    }

    /// <summary>
    /// One warning per .seqj with blocks playing one of <paramref name="chainsBefore"/> that <paramref name="document"/> no
    /// longer has, and a note saying where was looked. Those looked at are the .seqj files of <paramref name="projectFolder"/> and around the file itself, or
    /// without one only those beside <paramref name="animationPath"/>. Nothing is looked for when every chain is still there.
    /// </summary>
    public static (IReadOnlyList<string> Warnings, IReadOnlyList<string> Notes) Find(
        AnimationChainListSave document, string animationPath, IReadOnlyList<string> chainsBefore, string? projectFolder)
    {
        var missing = chainsBefore.Except(document.AnimationChains.Select(c => c.Name)).ToHashSet();
        if (missing.Count == 0) return ([], []);

        var name = Path.GetFileName(animationPath);
        var search = projectFolder is null ? null : ProjectFileSearch.Under(Path.GetFullPath(projectFolder), AchxFolderScanner.IsSequencePath, around: [animationPath]);
        var files = BrokenSequenceNotice.FilesToScan(animationPath, search?.Files);
        var warnings = new List<string>();
        int read = 0;
        foreach (var seqj in files)
        {
            var blocks = SeqjChainUsageScanner.FindMatches(seqj, sequences =>
            {
                read++;
                return SeqjChainUsageScanner.FindMatches(sequences, seqj, animationPath, missing);
            });
            if (blocks.Count == 0) continue;
            var listed = string.Join(", ", blocks.Take(MaxListed).Select(b => $"{b.Address} '{b.Chain}'"))
                + (blocks.Count > MaxListed ? $" and {blocks.Count - MaxListed} more" : "");
            var file = projectFolder is null ? Path.GetFileName(seqj) : Path.GetRelativePath(projectFolder, seqj).Replace('\\', '/');
            warnings.Add($"{file} now has {blocks.Count} block(s) playing a chain that {name} no longer has: {listed}.");
        }
        return (warnings, [search is null
            ? $"Looked for sequences playing {name} only in its own folder. Add --project <folder> to look in the whole project."
            : SearchNote(search, files.Count - read)]);
    }

    /// <summary>What a search for <paramref name="kind"/> files read, and what it left out.</summary>
    internal static string SearchNote(ProjectFileSearch search, int unreadable, string kind = ".seqj") =>
        $"Read {search.Files.Count - unreadable} {kind} file(s) in {string.Join(" and ", search.Folders.Select(f => f.WithSubfolders ? f.Path : $"{f.Path} (not its subfolders)"))}"
        + (unreadable > 0 ? $"; {unreadable} more could not be read, run check on them" : "")
        + (search.SkippedCheckouts > 0 ? $"; {search.SkippedCheckouts} other checkout(s) inside were left out" : "") + ".";
}
