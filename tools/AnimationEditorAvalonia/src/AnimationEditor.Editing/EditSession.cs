using AnimationEditor.Core;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Editing;

/// <summary>Outcome of <see cref="EditSession.OpenAsync"/>: the session, or null with the reason in <see cref="Result"/>.</summary>
public sealed record EditSessionOpen(EditSession? Session, EditResult Result);

/// <summary>
/// A headless editing session over one .achx/.achj (#1811): the same service graph the editor builds
/// (<see cref="ProjectManager"/>, selection, events, undo, <see cref="AppCommands"/>) loaded through the
/// editor's own open workflow, with autosave off. Edits change the in-memory document only;
/// <see cref="Save"/> writes it through the editor's save path, so the file format and
/// coordinate type are preserved. Build one per command; it holds no global state.
/// </summary>
public sealed class EditSession
{
    private readonly ProjectManager _projectManager = new() { SearchesProjectFolder = false };
    private readonly AppCommands _commands;

    public string Path { get; }
    public ProjectManager ProjectManager => _projectManager;
    public AppCommands Commands => _commands;
    public ObjectFinder ObjectFinder { get; }
    public UndoManager Undo { get; }

    /// <summary>The new file <see cref="Save"/> writes, from <see cref="NewFileSave.Resolve"/>; null to write the file that was opened.</summary>
    public string? OutPath { get; init; }

    /// <summary>The files a batch wrote before its save, put back when it fails.</summary>
    public FileRollback Rollback { get; } = new();

    /// <summary>The bound fields that opening the file set to their tokens' new values; the document differs from the file by these.</summary>
    public IReadOnlyList<TokenRebakeChange> Rebaked { get; private set; } = [];

    /// <summary>The loaded document, in the editor's in-memory (pixel) representation.</summary>
    public AnimationChainListSave Document => _projectManager.AnimationChainListSave!;

    /// <summary>The file on disk stores UV regions, so a save changes every frame to pixels.</summary>
    public bool ConvertedFromUv { get; private set; }

    private EditSession(string path)
    {
        Path = path;
        var selected = new SelectedState(_projectManager);
        var events = new ApplicationEvents();
        var appState = new AppState(events, selected);
        // The recovery file is only written when there is no file path, which a session never has.
        var io = new IoManager(appState, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aecli-recovery.achx"));
        ObjectFinder = new ObjectFinder(_projectManager);
        Undo = new UndoManager(_projectManager);
        _commands = new AppCommands(_projectManager, selected, events, io, ObjectFinder, Undo) { AutosaveOnChange = false, SearchesProjectFolder = false };
    }

    /// <summary>
    /// Loads <paramref name="path"/> (.achx or .achj). A legacy UV-coordinate file is refused unless
    /// <paramref name="convertUv"/>, since converting rewrites every frame on the next save.
    /// </summary>
    public static async Task<EditSessionOpen> OpenAsync(string path, bool convertUv = false, string? outPath = null)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext != ".achx" && ext != ".achj" && ext != ".tsx")
            return Fail($"Only .achx, .achj, .tsx, .seqj and .tokens.json files can be edited: {path}", EditErrorCode.UnsupportedFile);
        if (!File.Exists(path))
            return Fail($"File not found: {path}", EditErrorCode.NotFound);

        var session = new EditSession(System.IO.Path.GetFullPath(path)) { OutPath = outPath };
        string? loadError = null;
        bool askedAboutUv = false;
        session._commands.TokensRebaked += result => session.Rebaked = result.Changes;
        session._commands.LoadFailed += (_, ex) => loadError = ex.Message;
        session._commands.ConfirmAsync = (_, _) =>
        {
            askedAboutUv = true;
            return Task.FromResult(convertUv);
        };

        if (ext == ".tsx")
        {
            // The editor's own native-tsx open: the compatibility checker's message is the refusal.
            var opened = await session._commands.OpenTsxWorkflowAsync(session.Path);
            if (!opened || !session._projectManager.IsNativeTsxProject)
                return Fail(loadError ?? $"Could not open {System.IO.Path.GetFileName(path)}.", EditErrorCode.UnsupportedTsx);
            return new EditSessionOpen(session, new EditResult([], [], []));
        }

        var ok = await session._commands.OpenAchxWorkflowAsync(session.Path);
        if (!ok || session._projectManager.AnimationChainListSave is null)
        {
            if (askedAboutUv && !convertUv)
                return Fail($"{System.IO.Path.GetFileName(path)} uses legacy UV coordinates. Add --op {EditOps.ConvertUv} to convert every region to pixels in the same edit.", EditErrorCode.UnsupportedFile);
            return Fail($"Could not open {System.IO.Path.GetFileName(path)}: {loadError ?? "unknown error"}", EditErrorCode.IoFailed);
        }
        session.ConvertedFromUv = askedAboutUv;
        return new EditSessionOpen(session, new EditResult([], [], []));
    }

    /// <summary>Writes the document back to the file it was opened from, or to <see cref="OutPath"/> with its relative paths rewritten for that folder.</summary>
    /// <remarks>
    /// The editor reports save side effects through events; they are captured here: a .tsx save's
    /// "could not be written" notes become <see cref="EditResult.Warnings"/>.
    /// </remarks>
    public EditResult Save()
    {
        if (OutPath is null) return SaveTo(Path);

        List<string> Textures() => Document.AnimationChains.SelectMany(c => c.Frames).Select(f => f.TextureName ?? "").ToList();
        List<string> TokenFiles() => Document.TokenFiles.Select(f => f.Path).ToList();
        // The image a .tsx has, which is rewritten in its text only.
        List<string> images = _projectManager.TsxTileset is { } tileset ? [tileset.ImageFileName] : [];
        var (textures, tokenFiles) = (Textures(), TokenFiles());
        var saved = NewFileSave.Write(Path, OutPath, "copy", () => SaveTo(OutPath));
        return saved.Success
            ? saved with { Notes = [.. NewFileSave.Rewritten("Texture", textures, Textures()), .. NewFileSave.Rewritten("Token file", tokenFiles, TokenFiles()), ..
                NewFileSave.Rewritten("Image", images, images.Select(i => TexturePathHelper.Rebase(i, new FilePath(Path).GetDirectoryContainingThis(), new FilePath(OutPath).GetDirectoryContainingThis())))] }
            : saved;
    }

    private EditResult SaveTo(string target)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        void OnFailed(string message) => errors.Add(message);
        void OnTsxWarnings(string tsx, IReadOnlyList<string> notes) => warnings.AddRange(notes);
        _commands.SaveFailed += OnFailed;
        _commands.SaveCompletedWithWarnings += OnTsxWarnings;
        try
        {
            _commands.SaveCurrentAnimationChainList(target);
        }
        finally
        {
            _commands.SaveFailed -= OnFailed;
            _commands.SaveCompletedWithWarnings -= OnTsxWarnings;
        }
        return errors.Count == 0
            ? new EditResult([target], [], warnings)
            : new EditResult([], errors.Select(e => $"Could not save {System.IO.Path.GetFileName(target)}: {e}").ToList(), warnings,
                errors.Select(_ => EditErrorCode.IoFailed).ToList());
    }

    /// <summary>True when the document is a Tiled .tsx opened as a native project.</summary>
    public bool IsNativeTsx => _projectManager.IsNativeTsxProject;

    private static EditSessionOpen Fail(string message, EditErrorCode code = EditErrorCode.Unspecified) =>
        new(null, new EditResult([], [message], [], [code]));
}
