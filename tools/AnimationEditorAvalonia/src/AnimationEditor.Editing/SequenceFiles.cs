using AnimationEditor.Core.IO;
using AnimationEditor.Core.Sequences;

namespace AnimationEditor.Editing;

/// <summary>
/// The .seqj files that may play an animation file: those of the project folder and around the file itself, or without a project
/// folder only those beside it.
/// </summary>
internal sealed class SequenceFiles
{
    private readonly string _animationPath;
    private readonly string? _projectFolder;
    private readonly ProjectFileSearch? _search;

    public SequenceFiles(string animationPath, string? projectFolder)
    {
        _animationPath = animationPath;
        _projectFolder = projectFolder;
        _search = projectFolder is null ? null : ProjectFileSearch.Under(Path.GetFullPath(projectFolder), AchxFolderScanner.IsSequencePath, around: [animationPath]);
        Paths = BrokenSequenceNotice.FilesToScan(animationPath, _search?.Files);
    }

    public IReadOnlyList<string> Paths { get; }

    /// <summary>How messages name one of <see cref="Paths"/>.</summary>
    public string NameOf(string seqj) =>
        _projectFolder is null ? Path.GetFileName(seqj) : Path.GetRelativePath(_projectFolder, seqj).Replace('\\', '/');

    /// <summary>Where was looked, and how many of the files could not be read.</summary>
    public string Note(int unreadable) => _search is null
        ? $"Looked for sequences playing {Path.GetFileName(_animationPath)} only in its own folder. Add --project <folder> to look in the whole project."
        : BrokenSequenceBlocks.SearchNote(_search, unreadable);
}
