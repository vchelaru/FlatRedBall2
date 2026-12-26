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
    /// longer has, and a note saying where was looked. Those looked at are the .seqj files of <paramref name="projectFolder"/>, or
    /// without one only those beside <paramref name="animationPath"/>. Nothing is looked for when every chain is still there.
    /// </summary>
    public static (IReadOnlyList<string> Warnings, IReadOnlyList<string> Notes) Find(
        AnimationChainListSave document, string animationPath, IReadOnlyList<string> chainsBefore, string? projectFolder)
    {
        var missing = chainsBefore.Except(document.AnimationChains.Select(c => c.Name)).ToHashSet();
        if (missing.Count == 0) return ([], []);

        var name = Path.GetFileName(animationPath);
        var search = projectFolder is null ? null : ProjectFileSearch.Under(projectFolder, AchxFolderScanner.IsSequencePath);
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
            : SearchNote(projectFolder!, read, files.Count - read, search.SkippedCheckouts)]);
    }

    /// <summary>What a search of a project folder read, and what it left out.</summary>
    internal static string SearchNote(string projectFolder, int read, int unreadable, int skippedCheckouts) =>
        $"Read {read} .seqj file(s) in {Path.GetFullPath(projectFolder)}"
        + (unreadable > 0 ? $"; {unreadable} more could not be read, run check on them" : "")
        + (skippedCheckouts > 0 ? $"; {skippedCheckouts} other checkout(s) inside it were left out" : "") + ".";
}
