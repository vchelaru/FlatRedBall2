using AnimationEditor.Core.IO;
using FlatRedBall2.AnimationEditorCommon;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// An open animation document and the path it lives at, which its token file paths are relative to. The editor keeps
/// the path in <c>IProjectManager.FileName</c>, not in <see cref="AnimationChainListSave.FileName"/>, so it is passed
/// explicitly. A null or empty path is an Untitled document: token files are then stored as absolute paths until the
/// first save makes them relative.
/// </summary>
public sealed record TokenDocument(AnimationChainListSave Save, string? FilePath)
{
    /// <summary>The document's folder, forward-slashed with a trailing slash, or empty for an Untitled document.</summary>
    public string Folder => string.IsNullOrEmpty(FilePath) ? "" : new FilePath(FilePath).GetDirectoryContainingThis().FullPath;

    /// <summary>The full path of a token file entry, forward-slashed.</summary>
    public string FullPathOf(TokenFileSave file) => Resolve(file.Path);

    /// <summary>A path stored in the document (a token file, the project file) as a full, forward-slashed path.</summary>
    public string Resolve(string storedPath) =>
        new FilePath(TexturePathHelper.IsAbsolute(storedPath) || Folder.Length == 0 ? storedPath : Folder + storedPath).FullPath;

    /// <summary>The folder of a stored path, forward-slashed with a trailing slash.</summary>
    public string FolderOf(string storedPath) => new FilePath(Resolve(storedPath)).GetDirectoryContainingThis().FullPath;

    /// <summary>How <paramref name="tokenFilePath"/> is stored in the document: relative to <see cref="Folder"/>.</summary>
    public string StorePathOf(string tokenFilePath) => TexturePathHelper.ComputeStorePath(tokenFilePath, Folder);
}
