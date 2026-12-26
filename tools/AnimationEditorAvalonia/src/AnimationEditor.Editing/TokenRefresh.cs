using AnimationEditor.Core.Conversions;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Editing;

/// <summary>A token file's new content, before it is written.</summary>
internal sealed record UnsavedTokenFile(string Path, byte[] Content, bool IsChanged);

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

        var (result, unreadable) = await UpdateAsync(files, file => search is null ? Path.GetFileName(file) : NameIn(path, file));
        return search is null || !result.Success ? result : result with { Notes = [.. result.Notes, SearchNote(search, unreadable)] };
    }

    /// <summary>
    /// Updates those of <paramref name="files"/> that differ from their tokens; with <paramref name="tokenFile"/>, only the ones bound to
    /// that file, after writing it. Writes nothing when a value does not fit its field or a file is known not to be writable, and puts every file back
    /// after any other failure. A file that cannot be read is a warning, since what it is bound to is not known.
    /// </summary>
    internal static async Task<(EditResult Result, int Unreadable)> UpdateAsync(
        IReadOnlyList<string> files, Func<string, string> nameOf, UnsavedTokenFile? tokenFile = null)
    {
        var stale = new List<(string Path, int Fields, string Sizes)>();
        var warnings = new List<string>();
        var errors = new List<(EditErrorCode Code, string Message)>();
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
            if (tokenFile is not null && AliasesOf(doc, file, tokenFile.Path).Count == 0) continue;

            var plan = TokenCheck.Plan(doc, file, tokenFile);
            if (plan.Errors.Count > 0) warnings.Add($"{nameOf(file)}: {TokenCheck.BrokenText(doc, plan.Errors)}");
            if (plan.Changes.Count == 0) continue;
            stale.Add((file, plan.Changes.Count, tokenFile is null ? "" : RectSizes(plan.Changes)));
            // One is enough to act on: the other fields of the file mostly follow the same token.
            if (plan.Changes.Select(change => TokenCheck.OutOfRange(doc, change)).FirstOrDefault(problem => problem is not null) is { } outOfRange)
                errors.Add((EditErrorCode.InvalidValue, $"{nameOf(file)}: {outOfRange} Nothing was written."));
            if (AchxConversionPlan.WriteProtection(file) is { } reason)
                errors.Add((EditErrorCode.IoFailed, $"{nameOf(file)} cannot be updated: {reason} Nothing was written."));
        }
        if (tokenFile is { IsChanged: true } && AchxConversionPlan.WriteProtection(tokenFile.Path) is { } isProtected)
            errors.Add((EditErrorCode.IoFailed, $"{Path.GetFileName(tokenFile.Path)} cannot be changed: {isProtected} Nothing was written."));
        if (errors.Count > 0) return (new EditResult([], errors.Select(e => e.Message).ToList(), warnings, errors.Select(e => e.Code).ToList()), unreadable);

        var rollback = new FileRollback();
        EditResult? failed;
        try
        {
            failed = await WriteAsync(stale.Select(s => s.Path), nameOf, tokenFile, rollback);
        }
        catch
        {
            rollback.Restore();
            throw;
        }
        if (failed is not null) return (failed with { ChangedItems = [], Warnings = [.. warnings, .. rollback.Restore()] }, unreadable);
        return (new EditResult(stale.Select(s => nameOf(s.Path)).ToList(), [], warnings)
        {
            Notes = stale.Select(s => $"Updated {nameOf(s.Path)}: {s.Fields} field(s).{s.Sizes}").ToList(),
        }, unreadable);
    }

    // " Body 16x22 -> 14x22 (stored as half: 8x11 -> 7x11).": a rect stores half its size, so its token's number is not the size it gets.
    private static string RectSizes(IReadOnlyList<TokenRebakeChange> changes)
    {
        var sizes = changes.Where(c => c.Owner is AARectSave && c.Property is "ScaleX" or "ScaleY").GroupBy(c => (AARectSave)c.Owner).Select(rect =>
        {
            var (x, y) = ((double)rect.Key.ScaleX, (double)rect.Key.ScaleY);
            double New(string property, double old) => rect.LastOrDefault(c => c.Property == property)?.NewValue ?? old;
            var (newX, newY) = (New("ScaleX", x), New("ScaleY", y));
            static string Size(double width, double height) => $"{TokenCheck.Num(width)}x{TokenCheck.Num(height)}";
            return $"{rect.Key.Name} {Size(2 * x, 2 * y)} -> {Size(2 * newX, 2 * newY)} (stored as half: {Size(x, y)} -> {Size(newX, newY)})";
        }).Distinct().ToList();
        return sizes.Count == 0 ? "" : $" {TokenCheck.Listed(sizes, s => s)}.";
    }

    /// <summary>Writes the token file and then the animation files, which read it from disk. Returns the first failure, or null.</summary>
    private static async Task<EditResult?> WriteAsync(IEnumerable<string> files, Func<string, string> nameOf, UnsavedTokenFile? tokenFile, FileRollback rollback)
    {
        if (tokenFile is { IsChanged: true })
        {
            try
            {
                rollback.Remember(tokenFile.Path);
                AtomicFile.Write(tokenFile.Path, stream => stream.Write(tokenFile.Content));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Fail(EditErrorCode.IoFailed, $"Could not save {Path.GetFileName(tokenFile.Path)}: {ex.Message}");
            }
        }
        foreach (var file in files)
        {
            // Opening writes the tokens' values into the document.
            var open = await EditSession.OpenAsync(file);
            if (open.Session is not { } session)
                return open.Result.HasError(EditErrorCode.UnsupportedFile)
                    ? Fail(EditErrorCode.UnsupportedFile, $"{nameOf(file)} uses legacy UV coordinates. Convert it first: aecli edit {nameOf(file)} --op {EditOps.ConvertUv}. Nothing was written.")
                    : open.Result;
            rollback.Remember(file);
            var save = session.Save();
            if (!save.Success) return save;
        }
        return null;
    }

    /// <summary>The names <paramref name="doc"/>, the animation file at <paramref name="path"/>, gives the token file; none when it does not list it.</summary>
    internal static IReadOnlyList<string> AliasesOf(AnimationChainListSave doc, string path, string tokenFile)
    {
        var document = new TokenDocument(doc, path);
        return doc.TokenFiles.Where(f => new FilePath(document.FullPathOf(f)) == new FilePath(tokenFile)).Select(f => f.Alias).ToList();
    }

    internal static string NameIn(string folder, string file) => Path.GetRelativePath(folder, file).Replace('\\', '/');

    internal static string SearchNote(ProjectFileSearch search, int unreadable) =>
        BrokenSequenceBlocks.SearchNote(search, unreadable, ".achx/.achj");

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
