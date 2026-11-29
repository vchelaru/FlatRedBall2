using System.IO;
using AnimationEditor.Core.IO;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// An open animation document and the path it lives at, which its token file paths are relative to. The editor keeps
/// the path in <c>IProjectManager.FileName</c>, not in <see cref="AnimationChainListSave.FileName"/>, so it is passed
/// explicitly. A null or empty path is an Untitled document: token files are then stored as absolute paths until the
/// first save makes them relative.
/// </summary>
public sealed record TokenDocument(AnimationChainListSave Save, string? FilePath)
{
    /// <summary>The document's folder, or empty for an Untitled document.</summary>
    public string Folder => string.IsNullOrEmpty(FilePath) ? "" : Path.GetDirectoryName(Path.GetFullPath(FilePath)) ?? "";

    /// <summary>The full path of a token file entry.</summary>
    public string FullPathOf(TokenFileSave file) => Path.GetFullPath(TexturePathHelper.ResolveDisplayPath(file.Path, Folder));

    /// <summary>How <paramref name="tokenFilePath"/> is stored in the document: relative to <see cref="Folder"/>.</summary>
    public string StorePathOf(string tokenFilePath) => TexturePathHelper.ComputeStorePath(tokenFilePath, Folder);
}
