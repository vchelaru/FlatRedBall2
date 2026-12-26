using AnimationEditor.Core.Paths;

namespace AnimationEditor.Editing;

/// <summary>Writes a document to a new file and leaves the file it was read from as it is (<c>edit --out</c>, <c>copy</c> and <c>move</c>).</summary>
public static class NewFileSave
{
    /// <summary>The full path to write, or why <paramref name="to"/> is refused.</summary>
    /// <param name="path">The file the document was read from. The new one has the same extension.</param>
    /// <param name="to">The new file, or an existing folder to keep the name in. Never overwritten.</param>
    /// <param name="option">The option that named it, for the message.</param>
    public static (string? Target, EditResult? Refused) Resolve(string path, string to, string option)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var target = Path.GetFullPath(Directory.Exists(to) ? Path.Combine(to, Path.GetFileName(path)) : to);
        if (!Path.GetExtension(target).Equals(extension, StringComparison.OrdinalIgnoreCase))
            return Refuse(EditErrorCode.InvalidValue, $"{option} must be an existing folder or a path ending in {extension}: {to}");
        if (new FilePath(target) == new FilePath(path))
            return Refuse(EditErrorCode.InvalidValue, $"{path} is already there. Give {option} another folder or name.");
        return File.Exists(target)
            ? Refuse(EditErrorCode.AlreadyExists, $"{target} already exists. Delete it or give {option} another name.")
            : (target, null);
    }

    /// <summary>
    /// Runs <paramref name="save"/>, which writes <paramref name="target"/>, over a copy of <paramref name="path"/>, so the new file
    /// keeps the original's line endings. When it throws or fails, there is no new file.
    /// </summary>
    /// <param name="verb">What is being done to the original, for the message.</param>
    public static EditResult Write(string path, string target, string verb, Func<EditResult> save)
    {
        var rollback = new FileRollback();
        rollback.Remember(target);
        rollback.Remember(path);
        EditResult result;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
            File.SetAttributes(target, FileAttributes.Normal);
            result = save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            result = new EditResult([], [$"Could not {verb} {Path.GetFileName(path)}: {ex.Message}"], [], [EditErrorCode.IoFailed]);
        }
        if (!result.Success) rollback.Restore();
        return result;
    }

    /// <summary>One note for each path that is written another way in the new file.</summary>
    internal static IReadOnlyList<string> Rewritten(string kind, IEnumerable<string> before, IEnumerable<string> after) =>
        before.Zip(after).Where(pair => pair.First != pair.Second).Distinct().Select(pair => $"{kind} {pair.First} is now {pair.Second}.").ToList();

    private static (string?, EditResult?) Refuse(EditErrorCode code, string message) => (null, new EditResult([], [message], [], [code]));
}
