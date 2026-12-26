using AnimationEditor.Core.Conversions;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Editing;

/// <summary>Writes the current values of design tokens into the animation files bound to them, as opening and saving each in the editor does.</summary>
public static class TokenRefresh
{
    /// <summary>
    /// Brings the animation file at <paramref name="path"/>, or every one in that folder and its subfolders, up to date with its tokens.
    /// Writes all of the files that need it or none.
    /// </summary>
    /// <returns>The files written as the changed items.</returns>
    public static async Task<EditResult> RunAsync(string path)
    {
        path = Path.GetFullPath(path);
        ProjectFileSearch? search = null;
        IReadOnlyList<string> files;
        if (Directory.Exists(path))
        {
            search = ProjectFileSearch.Under(path, AchxFolderScanner.IsAchxPath);
            files = search.Files;
        }
        else
        {
            if (!File.Exists(path)) return Fail(EditErrorCode.NotFound, $"File not found: {path}");
            if (!AchxFolderScanner.IsAchxPath(path)) return Fail(EditErrorCode.UnsupportedFile, $"Only .achx and .achj files store token values: {path}");
            if (AnimationFileReader.Read(path).Error is { } error) return Fail(EditErrorCode.IoFailed, error);
            files = [path];
        }

        var rollback = new FileRollback();
        var (result, unreadable) = await UpdateAsync(files, file => search is null ? Path.GetFileName(file) : NameIn(path, file), rollback);
        if (!result.Success) return WithRestored(result, rollback);
        return search is null ? result : result with { Notes = [.. result.Notes, SearchNote(search, unreadable)] };
    }

    /// <summary>
    /// Updates those of <paramref name="files"/> that differ from their tokens; with <paramref name="tokenFile"/>, only the ones bound to
    /// that file. Writes none when one of them is known not to be writable. After any other failure <paramref name="rollback"/> holds what was written, for the
    /// caller to put back. A file that cannot be read is a warning, since what it is bound to is not known.
    /// </summary>
    internal static async Task<(EditResult Result, int Unreadable)> UpdateAsync(IReadOnlyList<string> files, Func<string, string> nameOf, FileRollback rollback, string? tokenFile = null)
    {
        var stale = new List<(string Path, int Fields)>();
        var warnings = new List<string>();
        var errors = new List<string>();
        int unreadable = 0;
        foreach (var file in files)
        {
            var read = AnimationFileReader.Read(file);
            if (read.Document is not { } doc)
            {
                unreadable++;
                warnings.Add($"{nameOf(file)} was not updated if it uses tokens. {read.Error}");
                continue;
            }
            var document = new TokenDocument(doc, file);
            if (tokenFile is not null && !doc.TokenFiles.Any(f => new FilePath(document.FullPathOf(f)) == new FilePath(tokenFile))) continue;

            var plan = TokenCheck.Plan(doc, file);
            if (plan.Errors.Count > 0) warnings.Add($"{nameOf(file)}: {TokenCheck.BrokenText(doc, plan.Errors)}");
            if (plan.Changes.Count == 0) continue;
            stale.Add((file, plan.Changes.Count));
            if (AchxConversionPlan.WriteProtection(file) is { } reason) errors.Add($"{nameOf(file)} cannot be updated: {reason} Nothing was written.");
        }
        if (errors.Count > 0) return (new EditResult([], errors, warnings, errors.Select(_ => EditErrorCode.IoFailed).ToList()), unreadable);

        foreach (var (file, _) in stale)
        {
            // Opening writes the tokens' values into the document.
            var open = await EditSession.OpenAsync(file);
            if (open.Session is not { } session)
            {
                var failed = open.Result.HasError(EditErrorCode.UnsupportedFile)
                    ? Fail(EditErrorCode.UnsupportedFile, $"{nameOf(file)} uses legacy UV coordinates. Convert it first: aecli edit {nameOf(file)} --op {EditOps.ConvertUv}. Nothing was written.")
                    : open.Result;
                return (failed with { Warnings = warnings }, unreadable);
            }
            rollback.Remember(file);
            var save = session.Save();
            if (!save.Success) return (save with { ChangedItems = [], Warnings = warnings }, unreadable);
        }
        return (new EditResult(stale.Select(s => nameOf(s.Path)).ToList(), [], warnings)
        {
            Notes = stale.Select(s => $"Updated {nameOf(s.Path)}: {s.Fields} field(s).").ToList(),
        }, unreadable);
    }

    /// <summary>The failed <paramref name="result"/> after every written file is put back, with a warning for each that could not be.</summary>
    internal static EditResult WithRestored(EditResult result, FileRollback rollback) =>
        result with { Warnings = [.. result.Warnings, .. rollback.Restore()] };

    internal static string NameIn(string folder, string file) => Path.GetRelativePath(folder, file).Replace('\\', '/');

    internal static string SearchNote(ProjectFileSearch search, int unreadable) =>
        BrokenSequenceBlocks.SearchNote(search, unreadable, ".achx/.achj");

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
