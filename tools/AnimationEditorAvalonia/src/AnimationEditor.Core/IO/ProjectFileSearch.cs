using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Core.IO;

/// <summary>A folder that was searched, and whether its subfolders were too.</summary>
public sealed record SearchedFolder(string Path, bool WithSubfolders = true);

/// <summary>
/// The files of one kind in a project folder and its subfolders, for a caller with no project open to ask. Does not enter
/// <c>bin</c>, <c>obj</c> or <c>.git</c>, nor (unless asked) another checkout inside the folder: a git worktree, clone or submodule.
/// </summary>
/// <param name="Files">Sorted paths, spelled as the folder they were found under is.</param>
/// <param name="Folders">The folders searched: the project's, then those added for files it does not reach.</param>
/// <param name="SkippedCheckouts">How many checkouts inside them were not entered.</param>
public sealed record ProjectFileSearch(IReadOnlyList<string> Files, IReadOnlyList<SearchedFolder> Folders, int SkippedCheckouts)
{
    /// <param name="isWanted">Whether the file at a path is of the kind looked for.</param>
    /// <param name="around">
    /// Files (full paths) whose surroundings are searched even when the search of <paramref name="folder"/> does not reach them: the
    /// checkout each is in, or its own folder when that is the one that holds <paramref name="folder"/>. In no checkout, or one that is
    /// a whole drive or user folder, nothing bounds the search, so only the files beside it are found.
    /// </param>
    /// <param name="userFolder">The user's folder; the system's by default.</param>
    public static ProjectFileSearch Under(
        string folder, Func<string, bool> isWanted, bool skipCheckouts = true, IEnumerable<string>? around = null, string? userFolder = null)
    {
        userFolder ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var folders = new List<SearchedFolder> { new(folder) };
        // Shortest first, so a folder comes before those inside it.
        foreach (var own in (around ?? []).Select(file => Path.GetDirectoryName(file)!).Distinct().OrderBy(own => own.Length))
        {
            if (IsReached(own)) continue;
            if (AndParents(own).FirstOrDefault(IsCheckout) is not { } checkout || IsWholeDrive(checkout) || Holds(checkout, userFolder))
            {
                folders.Add(new(own, WithSubfolders: false));
                continue;
            }
            if (!Holds(checkout, folder)) folders.Add(new(checkout));
            if (!IsReached(own)) folders.Add(new(own));
        }

        var skipped = new HashSet<FilePath>();
        var files = folders.SelectMany(searched => FolderWalk.Files(searched.Path, searched.WithSubfolders ? Enters : _ => false)).Where(isWanted)
            .DistinctBy(file => new FilePath(file)).Order(StringComparer.OrdinalIgnoreCase).ToList();
        skipped.ExceptWith(folders.Select(searched => new FilePath(searched.Path)));
        return new ProjectFileSearch(files, folders, skipped.Count);

        bool Enters(string subfolder)
        {
            if (IsNeverEntered(subfolder)) return false;
            if (!skipCheckouts || !IsCheckout(subfolder)) return true;
            skipped.Add(new FilePath(subfolder));
            return false;
        }

        bool IsReached(string path) => folders.Any(searched => IsSame(path, searched.Path) || (searched.WithSubfolders && AndParents(path)
            .TakeWhile(parent => IsSame(parent, searched.Path) || (!IsNeverEntered(parent) && !(skipCheckouts && IsCheckout(parent))))
            .Any(parent => IsSame(parent, searched.Path))));
    }

    internal static bool IsWholeDrive(string folder) => Path.GetPathRoot(folder) == folder;

    private static bool Holds(string folder, string path) => AndParents(path).Any(parent => IsSame(parent, folder));

    private static bool IsNeverEntered(string folder)
    {
        string name = Path.GetFileName(folder);
        return BinObjPathFilter.IsExcluded(name) || name.Equals(".git", StringComparison.OrdinalIgnoreCase);
    }

    // A worktree and a submodule have a .git file, a clone has a folder.
    private static bool IsCheckout(string folder) => Path.Exists(Path.Combine(folder, ".git"));

    private static bool IsSame(string a, string b) => new FilePath(a) == new FilePath(b);

    private static IEnumerable<string> AndParents(string folder)
    {
        for (string? current = Path.TrimEndingDirectorySeparator(folder); current is not null; current = Path.GetDirectoryName(current)) yield return current;
    }
}
