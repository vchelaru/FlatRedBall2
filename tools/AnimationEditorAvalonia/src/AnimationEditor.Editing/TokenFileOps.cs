using System.Globalization;
using System.Text.Json;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;
using TokenFileDocument = AmberIndex.TokenDocument;
using AmberErrorKind = AmberIndex.TokenErrorKind;

namespace AnimationEditor.Editing;

/// <summary>
/// The operations an ops file for a <c>.tokens.json</c> can hold, run by <see cref="ApplyAsync"/>. Same file shape and parser as
/// <see cref="EditOps"/>. <see cref="Specs"/> is the single source for validation and for <c>--schema</c>.
/// </summary>
public static class TokenFileOps
{
    /// <summary>What the ops do beyond the token file; shared by the text and JSON output of <c>--schema</c>.</summary>
    public const string Syntax =
        "Token files (.tokens.json): number tokens only, addressed by their path (Body.HalfWidth). The edit also writes the new values into every .achx/.achj bound to the file, "
        + "in its folder and subfolders, or in the project's with --project <folder>. Any failure leaves every file as it was.";

    private const string TokenDescription = "Token path, such as Body.HalfWidth. Case-sensitive.";

    public static IReadOnlyList<OpSpec> Specs { get; } =
    [
        new("set-token", "Change the number of a token. Only that number changes in the token file; an alias is replaced by the number.",
        [
            new("token", "string", true, TokenDescription),
            new("value", "number", true, "The new number.", Relative: true),
            new("description", "string", false, "New description. Default: unchanged."),
        ]),
        new("add-token", "Add a number token at the end of its group, and any group on its path that is not there yet.",
        [
            new("token", "string", true, TokenDescription),
            new("value", "number", true, "Its number."),
            new("description", "string", false, "What it is for. Default: none."),
        ]),
    ];

    /// <summary>
    /// Applies <paramref name="ops"/> in order to the token file at <paramref name="path"/> and updates the animation files bound to it, or
    /// leaves every file as it was.
    /// </summary>
    /// <param name="projectFolder">Where to look for the animation files; without it, the token file's folder.</param>
    /// <returns>The changed tokens, then the updated animation files, as the changed items.</returns>
    public static async Task<EditRunResult> ApplyAsync(string path, IReadOnlyList<EditOp> ops, string? projectFolder = null)
    {
        path = Path.GetFullPath(path);
        var name = Path.GetFileName(path);
        if (!File.Exists(path)) return Failed(EditErrorCode.NotFound, $"File not found: {path}. 'aecli new' makes one.");

        TokenFileDocument document;
        try { document = TokenFileDocument.LoadFile(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Failed(EditErrorCode.IoFailed, $"Could not read {name}: {ex.Message}"); }

        var changed = new List<string>();
        foreach (var given in ops)
        {
            int before = document.Version;
            var (op, relativeError) = NumberFields.ResolveRelative(given, _ => CurrentValue(document, given.Values["token"], path));
            if (relativeError is not null) return EditOps.FailedOp([], op, "", relativeError);
            var (code, error) = Apply(document, op, path);
            if (error is not null) return EditOps.FailedOp([], op, "", new EditResult([], [error], [], [code]));
            if (document.Version != before) changed.Add(op.Values["token"]);
        }

        var folder = projectFolder is null ? Path.GetDirectoryName(path)! : Path.GetFullPath(projectFolder);
        var search = ProjectFileSearch.Under(folder, AchxFolderScanner.IsAchxPath, around: [path]);
        var (updated, unreadable) = await TokenRefresh.UpdateAsync(
            search.Files, file => TokenRefresh.NameIn(folder, file), new UnsavedTokenFile(path, document.ToUtf8Bytes(), changed.Count > 0));
        if (!updated.Success) return new EditRunResult(updated, updated.Errors.Select(_ => (int?)null).ToList());

        var looked = TokenRefresh.SearchNote(search, unreadable) + (projectFolder is null ? " Add --project <folder> to look in the whole project." : "");
        return new EditRunResult(updated with { ChangedItems = [.. changed.Distinct(), .. updated.ChangedItems], Notes = [.. updated.Notes, looked] }, []);
    }

    private static (EditErrorCode Code, string? Error) Apply(TokenFileDocument document, EditOp op, string path)
    {
        string token = op.Values["token"];
        double value = double.Parse(op.Values["value"], NumberStyles.Float, CultureInfo.InvariantCulture);
        var description = op.Values.GetValueOrDefault("description");
        if (!NumberFields.InRange(value)) return (EditErrorCode.InvalidValue, $"value is out of range: valid values are {NumberFields.RangeText}.");

        if (op.Spec.Name == "add-token")
        {
            var json = JsonSerializer.Serialize(value);
            // In a group that already says its tokens are numbers, the new one needs no type of its own.
            var probe = TokenFileDocument.Load(document.ToUtf8Bytes());
            bool inherits = probe.AddToken(token, null, json, null).Applied && probe.SetValue(token, value).Applied;
            var added = document.AddToken(token, inherits ? null : "number", json, description);
            return added.Applied ? default : added.Error.Kind == AmberErrorKind.DuplicateKey
                ? (EditErrorCode.AlreadyExists, $"{added.Error.Message} Change a token with set-token.")
                : (EditErrorCode.InvalidValue, added.Error.Message);
        }

        var set = document.SetValue(token, value);
        if (set.Applied && description is not null) set = document.SetDescription(token, description);
        if (set.Applied) return default;
        return set.Error.Kind != AmberErrorKind.PathNotFound ? (EditErrorCode.InvalidValue, set.Error.Message) : (EditErrorCode.NotFound, NoToken(token, path));
    }

    private static string NoToken(string token, string path)
    {
        var numbers = TokenLibrary.Load([path]).Get(path)?.Tokens.GetTokens("number").Select(t => t.Path) ?? [];
        return $"{Path.GetFileName(path)} has no token '{token}'.{NameHints.For(token, numbers, "number tokens")} Make a new one with add-token.";
    }

    // The number the token has after the ops before this one; that of its target when it is an alias.
    private static (decimal Value, EditResult? Error) CurrentValue(TokenFileDocument document, string token, string path)
    {
        var tokens = TokenLibrary.Load([path], path, document.ToUtf8Bytes()).Get(path)?.Tokens;
        if (tokens is not null && tokens.TryGetDouble(token, out var value)) return ((decimal)value, null);
        return (0, tokens is not null && tokens.TryGetInfo(token, out _)
            ? new EditResult([], [$"'{token}' has no number to change from; give an absolute value."], [], [EditErrorCode.InvalidValue])
            : new EditResult([], [NoToken(token, path)], [], [EditErrorCode.NotFound]));
    }

    private static EditRunResult Failed(EditErrorCode code, string message) => new(new EditResult([], [message], [], [code]), [null]);
}
