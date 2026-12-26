using System.Text;
using System.Text.Json;
using AmberIndex;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;

namespace AnimationEditor.Editing;

/// <summary>What <c>describe</c> and <c>check</c> say about a <c>.tokens.json</c>: its tokens, and the animation files an edit of it would update.</summary>
public sealed class TokenFileReport
{
    private readonly string _name;
    private readonly TokenSet _tokens;
    private readonly string _looked;
    private readonly List<(string File, int Fields)> _bound = [];
    private readonly List<CheckIssue> _issues = [];

    private TokenFileReport(string path, TokenSet tokens)
    {
        _name = Path.GetFileName(path);
        _tokens = tokens;
        // The library's warnings are about older ways to write a value, which it reads all the same.
        foreach (var error in tokens.Errors.Where(e => e.Severity == TokenErrorSeverity.Error))
            _issues.Add(new(CheckSeverity.Error, "invalid-token", (string.IsNullOrEmpty(error.Path) ? "" : $"{error.Path}: ") + error.Message));

        // The same files as an edit without --project looks at.
        var folder = Path.GetDirectoryName(path)!;
        var search = ProjectFileSearch.Under(folder, AchxFolderScanner.IsAchxPath, around: [path]);
        int unreadable = 0;
        foreach (var file in search.Files)
        {
            if (AnimationFileReader.Read(file).Document is not { } doc) { unreadable++; continue; }
            var aliases = TokenRefresh.AliasesOf(doc, file, path);
            if (aliases.Count == 0) continue;
            var name = TokenRefresh.NameIn(folder, file);
            _bound.Add((name, TokenOwners.All(doc).Sum(o => TokenBindings.ReferencesOf(o.Owner)!
                .Count(text => TokenBindings.TryParse(text, out var reference) && aliases.Contains(reference.Alias)))));
            _issues.AddRange(TokenCheck.Run(doc, file).Select(i => i with { Message = $"{name}: {i.Message}" }));
        }
        _looked = TokenRefresh.SearchNote(search, unreadable);
    }

    /// <summary>What is wrong in the file, and where the numbers stored in the files bound to it are not those of their tokens.</summary>
    public CheckReport Check => new(_issues);

    /// <summary>Reads the file, or returns null with <paramref name="error"/>.</summary>
    public static TokenFileReport? Read(string path, out string? error, out EditErrorCode code)
    {
        path = Path.GetFullPath(path);
        (error, code) = File.Exists(path) ? ((string?)null, EditErrorCode.IoFailed) : ($"File not found: {path}", EditErrorCode.NotFound);
        if (error is not null) return null;
        try
        {
            // An error with no path is about the file as a whole: it is not JSON.
            if (AmberIndex.TokenDocument.LoadFile(path).Errors.FirstOrDefault(e => e is { Path: null, Severity: TokenErrorSeverity.Error }) is { } broken) error = broken.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { error = ex.Message; }
        if (error is null && TokenLibrary.Load([path]).Get(path) is { } file) return new(path, file.Tokens);
        error = $"Could not read {Path.GetFileName(path)}: {error ?? "it is not a token file."}";
        return null;
    }

    private IEnumerable<TokenInfo> Tokens => _tokens.GetTokens().Where(t => !t.IsGroup);

    private double? NumberOf(TokenInfo token) => _tokens.TryGetDouble(token.Path, out var value) ? value : null;

    public string ToText()
    {
        var sb = new StringBuilder().AppendLine($"{_name}  tokens={Tokens.Count()}");
        foreach (var token in Tokens)
        {
            // An alias shows its target too, and a token that is no number its type.
            var written = token.ReferencedPath is { } target ? $"{{{target}}}" : token.WrittenValue?.GetRawText();
            var value = NumberOf(token) is not { } number ? $"{token.Type} {written}".Trim() : token.ReferencedPath is null ? TokenCheck.Num(number) : $"{written} = {TokenCheck.Num(number)}";
            sb.AppendLine($"{token.Path}  {value}{(token.Description is { } description ? $"  {description}" : "")}");
        }
        foreach (var (file, fields) in _bound) sb.AppendLine($"bound: {file}  {fields} field(s)");
        if (_bound.Count == 0) sb.AppendLine("bound: none");
        return sb.AppendLine(_looked).ToString();
    }

    public void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteWarnings(_issues.Select(i => i.Message).ToList());
        w.WriteString("file", _name);
        w.WriteStartArray("tokens");
        foreach (var token in Tokens)
        {
            w.WriteStartObject();
            w.WriteString("path", token.Path);
            if (token.Type is not null) w.WriteString("type", token.Type);
            if (NumberOf(token) is { } number) w.WriteReal("value", number);
            else if (token.ReferencedPath is null && token.WrittenValue is { } raw) { w.WritePropertyName("value"); w.WriteRawValue(raw.GetRawText()); }
            if (token.ReferencedPath is { } target) w.WriteString("alias", target);
            if (token.Description is { } description) w.WriteString("description", description);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteStartArray("boundFiles");
        foreach (var (file, fields) in _bound)
        {
            w.WriteStartObject();
            w.WriteString("file", file);
            w.WriteNumber("fields", fields);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteString("note", _looked);
        w.WriteEndObject();
    }
}
