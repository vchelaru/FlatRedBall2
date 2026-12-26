using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Paths;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// Finds the <c>*.tokens.json</c> files a document can bind to: the union of the project root (recursive), the folder of
/// the project file the .achx names in <see cref="AnimationChainListSave.ProjectFile"/> (recursive, as a second project
/// root), the .achx/.achj's own folder, and the folders of the token files it already references. Recursive scans skip
/// <c>bin</c>/<c>obj</c>.
/// </summary>
public static class TokenFileFinder
{
    /// <summary>The file name ending a token file has.</summary>
    public const string Extension = ".tokens.json";

    /// <summary>Full paths of the token files found, without duplicates.</summary>
    /// <param name="projectRoot">The editor's project folder (<c>IProjectManager.ProjectFolderPath</c>), or null.</param>
    /// <param name="document">The document; its path anchors the relative paths.</param>
    public static IReadOnlyList<string> Find(string? projectRoot, TokenDocument document)
    {
        var save = document.Save;
        var achxFolder = document.Folder is { Length: > 0 } folderOfDocument ? folderOfDocument : null;
        var recursive = new List<string>();
        var flat = new List<string>();
        if (!string.IsNullOrEmpty(projectRoot)) recursive.Add(projectRoot);
        if (achxFolder is not null)
        {
            flat.Add(achxFolder);
            if (!string.IsNullOrEmpty(save.ProjectFile))
                recursive.Add(document.FolderOf(save.ProjectFile));
        }
        // An Untitled document stores its token files as absolute paths, so these need no folder of its own.
        foreach (var file in save.TokenFiles)
            if (!string.IsNullOrEmpty(file.Path) && (achxFolder is not null || TexturePathHelper.IsAbsolute(file.Path)))
                flat.Add(document.FolderOf(file.Path));

        var found = new Dictionary<FilePath, string>();
        void Add(string path)
        {
            var full = Path.GetFullPath(path); // OS path
            found.TryAdd(new FilePath(full), full);
        }

        foreach (var root in recursive.DistinctBy(f => new FilePath(f)))
            foreach (var path in FolderWalk.Files(root))
                if (IsTokenFile(path) && !BinObjPathFilter.IsExcluded(Path.GetRelativePath(root, path))) // OS path
                    Add(path);
        foreach (var folder in flat.DistinctBy(f => new FilePath(f)))
            foreach (var path in ListFiles(folder))
                if (IsTokenFile(path)) Add(path);
        return found.Values.ToList();
    }

    /// <summary>
    /// Full paths of the existing token files <paramref name="document"/> itself lists: all that resolving its references
    /// needs. The rest of <see cref="Find"/> only offers files to bind to.
    /// </summary>
    public static IReadOnlyList<string> FindListed(TokenDocument document) =>
        document.Save.TokenFiles
            .Where(f => !string.IsNullOrEmpty(f.Path) && (document.Folder is { Length: > 0 } || TexturePathHelper.IsAbsolute(f.Path)))
            .Select(document.FullPathOf)
            .Where(path => IsTokenFile(path) && File.Exists(path))
            .DistinctBy(path => new FilePath(path))
            .ToList();

    /// <summary>Whether <paramref name="path"/> names a token file.</summary>
    public static bool IsTokenFile(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> ListFiles(string folder)
    {
        try
        {
            return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
        }
        catch (Exception ex) when (FolderWalk.IsUnlistable(ex))
        {
            return [];
        }
    }
}
