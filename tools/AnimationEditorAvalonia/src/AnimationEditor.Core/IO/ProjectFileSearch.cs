using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AnimationEditor.Core.IO;

/// <summary>
/// The files of one kind in a project folder and its subfolders, for a caller with no project open to ask. Does not enter
/// <c>bin</c>, <c>obj</c> or <c>.git</c>, nor (unless asked) another checkout inside the folder: a git worktree, clone or submodule.
/// </summary>
/// <param name="Files">Sorted full or relative paths, spelled as the folder is.</param>
/// <param name="SkippedCheckouts">How many checkouts inside the folder were not entered.</param>
public sealed record ProjectFileSearch(IReadOnlyList<string> Files, int SkippedCheckouts)
{
    /// <param name="isWanted">Whether the file at a path is of the kind looked for.</param>
    public static ProjectFileSearch Under(string folder, Func<string, bool> isWanted, bool skipCheckouts = true)
    {
        int skipped = 0;
        var files = FolderWalk.Files(folder, Enters).Where(isWanted).Order(StringComparer.OrdinalIgnoreCase).ToList();
        return new ProjectFileSearch(files, skipped);

        bool Enters(string subfolder)
        {
            string name = Path.GetFileName(subfolder);
            if (BinObjPathFilter.IsExcluded(name) || name.Equals(".git", StringComparison.OrdinalIgnoreCase)) return false;
            // A worktree and a submodule have a .git file, a clone has a folder.
            if (!skipCheckouts || !Path.Exists(Path.Combine(subfolder, ".git"))) return true;
            skipped++;
            return false;
        }
    }
}
