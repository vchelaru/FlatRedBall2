using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>
/// Copies or moves a .seqj, with its sources still pointing at the same files as the editor's Save As does
/// (<see cref="SequenceDocument.SaveAs"/>). Nothing else in it changes, so it is not opened as a document, which would number
/// sequences of one name.
/// </summary>
public static class SequenceFileEdit
{
    /// <param name="to">The new .seqj, or an existing folder to keep the name in. Never overwritten.</param>
    /// <param name="move">Deletes the original after the copy is written.</param>
    /// <returns>The new file as the changed item. A failure leaves the original as it was and no new file.</returns>
    public static EditResult CopyTo(string path, string to, bool move)
    {
        if (!SequenceFileReader.IsSequenceFile(path))
            return Fail(EditErrorCode.UnsupportedFile, $"Only .seqj files can be copied or moved: {path}. To copy animations into another file use edit with import-chain.");
        if (!File.Exists(path)) return Fail(EditErrorCode.NotFound, $"File not found: {path}");
        path = Path.GetFullPath(path);
        var target = Path.GetFullPath(Directory.Exists(to) ? Path.Combine(to, Path.GetFileName(path)) : to);
        if (!SequenceFileReader.IsSequenceFile(target))
            return Fail(EditErrorCode.InvalidValue, $"--to must be an existing folder or a path ending in .seqj: {to}");
        if (new FilePath(target) == new FilePath(path))
            return Fail(EditErrorCode.InvalidValue, $"{path} is already there. Give --to another folder or name.");
        if (File.Exists(target)) return Fail(EditErrorCode.AlreadyExists, $"{target} already exists. Delete it or give --to another name.");

        SequenceListSave save;
        try { save = SequenceListSave.FromFile(path); }
        catch (Exception ex) { return Fail(EditErrorCode.IoFailed, $"Could not open {Path.GetFileName(path)}: {ex.Message}"); }
        var before = save.Sources.ToList();
        var unreachable = SequenceSourcePaths.Rebase(save, new FilePath(path).GetDirectoryContainingThis(), new FilePath(target).GetDirectoryContainingThis());
        if (unreachable.Count > 0)
            return Fail(EditErrorCode.Refused, $"{unreachable[0]} is on a different drive, so {target} could not point to it. Pick a folder on the same drive as the sources.");

        var rollback = new FileRollback();
        rollback.Remember(target);
        rollback.Remember(path);
        try
        {
            // Saving over a copy keeps the line endings of the original.
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
            File.SetAttributes(target, FileAttributes.Normal);
            save.Save(target);
            if (move) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            rollback.Restore();
            return Fail(EditErrorCode.IoFailed, $"Could not {(move ? "move" : "copy")} {Path.GetFileName(path)}: {ex.Message}");
        }

        var notes = before.Zip(save.Sources).Where(pair => pair.First != pair.Second).Select(pair => $"Source {pair.First} is now {pair.Second}.").ToList();
        if (move) notes.Add("Code that loads the file by its old path is not changed.");
        return new EditResult([target], [], []) { Notes = notes };
    }

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
