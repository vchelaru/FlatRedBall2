using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Sequences;

namespace AnimationEditor.Editing;

/// <summary>Outcome of <see cref="SequenceSession.Open"/>: the session, or null with the reason in <see cref="Result"/>.</summary>
public sealed record SequenceSessionOpen(SequenceSession? Session, EditResult Result);

/// <summary>
/// A headless editing session over one .seqj (#1811): the editor's own <see cref="SequenceDocument"/> and an undo
/// manager, with the document's save-on-every-edit switched off. Edits change the in-memory document only;
/// <see cref="Save"/> writes it once, so a failed batch leaves the file untouched. Build one per command.
/// </summary>
public sealed class SequenceSession
{
    public string Path { get; }
    public SequenceDocument Document { get; }
    public UndoManager Undo { get; } = new();

    /// <inheritdoc cref="EditSession.OutPath"/>
    public string? OutPath { get; init; }

    private SequenceSession(string path, SequenceDocument document)
    {
        Path = path;
        Document = document;
        // The document saves after every edit and undo; a session saves once, at the end.
        Document.SaveRunner = static (_, _) => { };
    }

    /// <summary>
    /// Loads <paramref name="path"/> (.seqj). Sequences sharing a name are renumbered in memory, as the editor does, and the
    /// notice comes back as a warning; the file keeps its names until an edit is saved.
    /// </summary>
    public static SequenceSessionOpen Open(string path, string? outPath = null)
    {
        if (!SequenceFileReader.IsSequenceFile(path))
            return Fail($"Only .seqj files can be edited with sequence ops: {path}", EditErrorCode.UnsupportedFile);
        if (!File.Exists(path))
            return Fail($"File not found: {path}", EditErrorCode.NotFound);
        try
        {
            var session = new SequenceSession(System.IO.Path.GetFullPath(path), SequenceDocument.Load(path)) { OutPath = outPath };
            var warnings = session.Document.DuplicateNamesNotice is { } notice ? new[] { notice } : [];
            return new SequenceSessionOpen(session, new EditResult([], [], warnings));
        }
        catch (Exception ex)
        {
            return Fail($"Could not open {System.IO.Path.GetFileName(path)}: {ex.Message}", EditErrorCode.IoFailed);
        }
    }

    /// <summary>Writes the document back to the file it was opened from, or to <see cref="OutPath"/> with its sources rewritten for that folder.</summary>
    public EditResult Save()
    {
        if (OutPath is null) return SaveTo(Path);

        var before = Document.Save.Sources.ToList();
        var unreachable = SequenceSourcePaths.Rebase(Document.Save, new FilePath(Path).GetDirectoryContainingThis(), new FilePath(OutPath).GetDirectoryContainingThis());
        if (unreachable.Count > 0) return SequenceFileEdit.Unreachable(unreachable[0], OutPath);
        var saved = NewFileSave.Write(Path, OutPath, "copy", () => SaveTo(OutPath));
        return saved.Success ? saved with { Notes = NewFileSave.Rewritten("Source", before, Document.Save.Sources) } : saved;
    }

    private EditResult SaveTo(string target)
    {
        try
        {
            Document.Save.Save(target);
            return new EditResult([target], [], []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new EditResult([], [$"Could not save {System.IO.Path.GetFileName(target)}: {ex.Message}"], []);
        }
    }

    private static SequenceSessionOpen Fail(string message, EditErrorCode code) => new(null, new EditResult([], [message], [], [code]));
}
