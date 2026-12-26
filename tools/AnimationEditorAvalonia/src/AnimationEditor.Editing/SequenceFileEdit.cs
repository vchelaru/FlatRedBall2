using AnimationEditor.Core.Sequences;

namespace AnimationEditor.Editing;

/// <summary>Copies or moves a .seqj as the editor's Save As does (<see cref="SequenceDocument.SaveAs"/>): its sources keep pointing at the same files.</summary>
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
        if (new AnimationEditor.Core.Paths.FilePath(target) == new AnimationEditor.Core.Paths.FilePath(path))
            return Fail(EditErrorCode.InvalidValue, $"{path} is already there. Give --to another folder or name.");
        if (File.Exists(target)) return Fail(EditErrorCode.AlreadyExists, $"{target} already exists. Delete it or give --to another name.");

        SequenceDocument document;
        try { document = SequenceDocument.Load(path); }
        catch (Exception ex) { return Fail(EditErrorCode.IoFailed, $"Could not open {Path.GetFileName(path)}: {ex.Message}"); }

        var rollback = new FileRollback();
        rollback.Remember(target);
        rollback.Remember(path);
        var before = document.Save.Sources.ToList();
        try
        {
            // Saving over a copy keeps the line endings of the original.
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
            File.SetAttributes(target, FileAttributes.Normal);
            var refused = document.SaveAs(target);
            if (refused is not null)
            {
                rollback.Restore();
                return Fail(EditErrorCode.Refused, refused);
            }
            if (move) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            rollback.Restore();
            return Fail(EditErrorCode.IoFailed, $"Could not {(move ? "move" : "copy")} {Path.GetFileName(path)}: {ex.Message}");
        }

        var notes = before.Zip(document.Save.Sources).Where(pair => pair.First != pair.Second).Select(pair => $"Source {pair.First} is now {pair.Second}.").ToList();
        if (move) notes.Add("Code that loads the file by its old path is not changed.");
        return new EditResult([target], [], document.DuplicateNamesNotice is { } renamed ? [renamed] : []) { Notes = notes };
    }

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
