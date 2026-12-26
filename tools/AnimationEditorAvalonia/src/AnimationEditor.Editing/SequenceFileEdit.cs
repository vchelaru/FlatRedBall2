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
        var (target, refused) = NewFileSave.Resolve(path, to, "--to");
        if (target is null) return refused!;

        SequenceListSave save;
        try { save = SequenceListSave.FromFile(path); }
        catch (Exception ex) { return Fail(EditErrorCode.IoFailed, $"Could not open {Path.GetFileName(path)}: {ex.Message}"); }
        var before = save.Sources.ToList();
        var unreachable = SequenceSourcePaths.Rebase(save, new FilePath(path).GetDirectoryContainingThis(), new FilePath(target).GetDirectoryContainingThis());
        if (unreachable.Count > 0)
            return Unreachable(unreachable[0], target);

        var notes = NewFileSave.Rewritten("Source", before, save.Sources).ToList();
        if (move) notes.Add("Code that loads the file by its old path is not changed.");
        return NewFileSave.Write(path, target, move ? "move" : "copy", () =>
        {
            save.Save(target);
            if (move) File.Delete(path);
            return new EditResult([target], [], []) { Notes = notes };
        });
    }

    internal static EditResult Unreachable(string source, string target) => Fail(EditErrorCode.Refused,
        $"{source} is on a different drive, so {target} could not point to it. Pick a folder on the same drive as the sources.");

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
