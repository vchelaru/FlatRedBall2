using System;
using System.Collections.Generic;
using System.IO;

namespace AnimationEditor.Core.IO;

/// <summary>
/// The recursive file listing. A folder that cannot be listed (no access, deleted meanwhile) counts as empty, so it never
/// stops the listing of the rest.
/// </summary>
public static class FolderWalk
{
    /// <summary>Raised with each folder a walk lists, so a test can count what a command searches.</summary>
    internal static event Action<string>? FolderListed;

    /// <summary>Paths of the files in <paramref name="folder"/> and everything below it, spelled as <paramref name="folder"/> is.</summary>
    /// <param name="enters">Whether to list the subfolder at a path; null lists every one.</param>
    public static IEnumerable<string> Files(string folder, Func<string, bool>? enters = null)
    {
        var pending = new Queue<string>();
        pending.Enqueue(folder);
        while (pending.TryDequeue(out string? current))
        {
            foreach (FileSystemInfo entry in List(current))
            {
                string path = Path.Combine(current, entry.Name);
                if (entry is DirectoryInfo)
                {
                    if (enters?.Invoke(path) != false) pending.Enqueue(path);
                }
                else yield return path;
            }
        }
    }

    private static FileSystemInfo[] List(string folder)
    {
        FolderListed?.Invoke(folder);
        try
        {
            return new DirectoryInfo(folder).GetFileSystemInfos();
        }
        catch (Exception ex) when (IsUnlistable(ex))
        {
            return Array.Empty<FileSystemInfo>();
        }
    }

    /// <summary>Whether <paramref name="ex"/> is what listing a folder that cannot be listed throws.</summary>
    public static bool IsUnlistable(Exception ex) => ex is IOException or UnauthorizedAccessException;
}
