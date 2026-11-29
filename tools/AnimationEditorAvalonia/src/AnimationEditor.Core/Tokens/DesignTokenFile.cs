using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnimationEditor.Core.Tokens;

/// <summary>What is wrong with a token reference or a token.</summary>
public enum TokenErrorKind
{
    /// <summary>The token file does not exist.</summary>
    MissingFile,
    /// <summary>The token file exists but is not readable DTCG JSON.</summary>
    UnreadableFile,
    /// <summary>The reference names an alias the .achx's token file list does not have.</summary>
    MissingAlias,
    /// <summary>No token at that path, or an alias on the way points to one that does not exist.</summary>
    MissingToken,
    /// <summary>The token's aliases lead back to itself.</summary>
    CircularAlias,
    /// <summary>The token resolves, but not to a <c>number</c>. v1 binds only numbers.</summary>
    NotANumber,
    /// <summary>The token breaks the format: no type can be determined, it also holds children, or its name is not allowed.</summary>
    InvalidToken,
    /// <summary>The reference text is not <c>Property = {Alias:Path}</c>.</summary>
    MalformedReference,
    /// <summary>The reference names a property its frame or shape does not have.</summary>
    UnknownProperty,
}

/// <summary>A problem with a token or a reference, with a message fit to show the user.</summary>
public sealed record TokenError(TokenErrorKind Kind, string Message);

/// <summary>One token of a <see cref="DesignTokenFile"/>, as written: <see cref="Value"/> may still be an alias.</summary>
/// <param name="Path">Dotted path from the file root, e.g. <c>Shubby.Eye.SpreadRight</c> (a <c>$root</c> token ends in <c>.$root</c>).</param>
/// <param name="OwnType">The token's own <c>$type</c>.</param>
/// <param name="GroupType">The nearest enclosing group's <c>$type</c>.</param>
public sealed record DesignToken(string Path, string? OwnType, string? GroupType, string? Description, JsonNode? Value, string? Problem);

/// <summary>A token followed through its aliases. <see cref="Number"/> is set only when <see cref="Error"/> is null.</summary>
public sealed record TokenResolution(string Path, string? Type, double? Number, TokenError? Error);

/// <summary>A token that resolves to a number: what a field can be bound to.</summary>
public sealed record NumberToken(string Path, double Value, string? Description);

/// <summary>
/// A parsed <c>*.tokens.json</c> file in the DTCG Format Module 2025.10: groups nest, <c>$type</c> is inherited from
/// groups, <c>{group.token}</c> and <c>$ref</c> JSON Pointer aliases are followed (chains too), and <c>$extends</c>
/// merges another group in. <c>$extensions</c>, <c>$deprecated</c> and unknown members are ignored: the editor only reads
/// these files. Only <c>number</c> tokens resolve; others are listed in <see cref="Tokens"/> but report
/// <see cref="TokenErrorKind.NotANumber"/>.
/// </summary>
public sealed class DesignTokenFile
{
    private readonly Dictionary<string, DesignToken> _byPath;
    private readonly JsonObject _root;

    private DesignTokenFile(string filePath, JsonObject root, List<DesignToken> tokens, List<string> problems)
    {
        FilePath = filePath;
        _root = root;
        Tokens = tokens;
        Problems = problems;
        _byPath = tokens.ToDictionary(t => t.Path, StringComparer.Ordinal);
        NumberTokens = tokens
            .Select(t => (Token: t, Resolution: Resolve(t.Path)))
            .Where(x => x.Resolution.Error is null)
            .Select(x => new NumberToken(x.Token.Path, x.Resolution.Number!.Value, x.Token.Description))
            .ToList();
    }

    /// <summary>The path the file was read from.</summary>
    public string FilePath { get; }

    /// <summary>Every token in document order, of any type.</summary>
    public IReadOnlyList<DesignToken> Tokens { get; }

    /// <summary>The tokens that resolve to a number, in document order. The UI's token tree is built from these paths.</summary>
    public IReadOnlyList<NumberToken> NumberTokens { get; }

    /// <summary>File-level problems that did not stop the read, such as a <c>$extends</c> that could not be applied.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Reads and parses <paramref name="filePath"/>.</summary>
    /// <exception cref="InvalidDataException">The text is not JSON or not a JSON object.</exception>
    /// <exception cref="IOException">As <see cref="File.ReadAllText(string)"/>.</exception>
    public static DesignTokenFile Load(string filePath) => Parse(File.ReadAllText(filePath), filePath);

    /// <summary>Parses DTCG JSON text. <paramref name="filePath"/> is only recorded.</summary>
    /// <exception cref="InvalidDataException">The text is not JSON or not a JSON object.</exception>
    public static DesignTokenFile Parse(string json, string filePath)
    {
        try
        {
            var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
                as JsonObject ?? throw new InvalidDataException("A token file holds a JSON object.");
            var problems = new List<string>();
            var expanded = new Extender(root, problems).Expand(root, "", new HashSet<string>());
            var tokens = new List<DesignToken>();
            Flatten(expanded, "", null, tokens);
            return new DesignTokenFile(filePath, root, tokens, problems);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
        // A JsonObject throws these when it is read: a repeated property, or a string that is not valid UTF-16.
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    /// <summary>Follows the token at <paramref name="path"/> through its aliases to a number.</summary>
    public TokenResolution Resolve(string path)
    {
        var resolved = ResolveAny(path, from: null, new List<string>());
        if (resolved.Error is not null) return new TokenResolution(path, resolved.Type, null, resolved.Error);
        if (resolved.Type != "number" || resolved.Value is not JsonValue value || value.GetValueKind() != JsonValueKind.Number)
            return new TokenResolution(path, resolved.Type, null,
                new TokenError(TokenErrorKind.NotANumber, $"'{path}' is a {resolved.Type ?? "value"} token, not a number."));
        return new TokenResolution(path, "number", value.GetValue<double>(), null);
    }

    private readonly record struct AnyResolution(string? Type, JsonNode? Value, TokenError? Error);

    private AnyResolution ResolveAny(string path, string? from, List<string> chain)
    {
        if (!_byPath.TryGetValue(path, out var token))
            return new(null, null, new TokenError(TokenErrorKind.MissingToken,
                from is null ? $"No token '{path}'." : $"'{from}' points to '{path}', which doesn't exist."));
        if (chain.Contains(path))
            return new(null, null, new TokenError(TokenErrorKind.CircularAlias,
                $"Circular alias: {string.Join(" → ", chain.SkipWhile(p => p != path).Append(path))}."));
        if (token.Problem is not null)
            return new(null, null, new TokenError(TokenErrorKind.InvalidToken, $"'{path}': {token.Problem}"));

        chain.Add(path);
        try
        {
            string? target = AliasTarget(token.Value, out var pointerValue);
            if (target is not null)
            {
                var resolved = ResolveAny(target, path, chain);
                return resolved.Error is not null ? resolved : resolved with { Type = token.OwnType ?? resolved.Type ?? token.GroupType };
            }
            var type = token.OwnType ?? token.GroupType;
            if (type is null)
                return new(null, null, new TokenError(TokenErrorKind.InvalidToken, $"'{path}' has no $type, and no group above it sets one."));
            return new(type, pointerValue ?? token.Value, null);
        }
        finally
        {
            chain.RemoveAt(chain.Count - 1);
        }
    }

    // The token path an alias value names, or null when the value is not an alias. A $ref that points at a plain value
    // (not a token or its $value) comes back in pointerValue instead.
    private string? AliasTarget(JsonNode? value, out JsonNode? pointerValue)
    {
        pointerValue = null;
        if (value is JsonValue text && text.GetValueKind() == JsonValueKind.String && IsCurlyAlias(text.GetValue<string>(), out var curly))
            return curly;
        if (value is not JsonObject obj || obj["$ref"] is not JsonValue reference || reference.GetValueKind() != JsonValueKind.String)
            return null;

        var pointer = reference.GetValue<string>();
        var segments = pointer.TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Replace("~1", "/").Replace("~0", "~")).ToList();
        if (segments.Count > 0 && segments[^1] == "$value") segments.RemoveAt(segments.Count - 1);
        JsonNode? node = _root;
        foreach (var segment in segments)
            node = node is JsonObject o ? o[segment] : node is JsonArray a && int.TryParse(segment, out int i) && i >= 0 && i < a.Count ? a[i] : null;
        if (node is JsonObject { } target && target.ContainsKey("$value") || node is null)
            return string.Join(".", segments);
        pointerValue = node;
        return null;
    }

    private static bool IsCurlyAlias(string text, out string target)
    {
        target = text.Length > 2 ? text[1..^1] : "";
        return text.Length > 2 && text[0] == '{' && text[^1] == '}' && !target.Contains('{') && !target.Contains('}');
    }

    private static void Flatten(JsonObject group, string prefix, string? inheritedType, List<DesignToken> tokens)
    {
        var groupType = group["$type"] is JsonValue t && t.GetValueKind() == JsonValueKind.String ? t.GetValue<string>() : inheritedType;
        foreach (var (name, node) in group)
        {
            if (name.StartsWith('$') && name != "$root") continue;
            if (node is not JsonObject obj) continue;
            var path = prefix + name;
            if (!obj.ContainsKey("$value"))
            {
                if (name != "$root") Flatten(obj, path + ".", groupType, tokens);
                continue;
            }

            string? problem = null;
            if (name.IndexOfAny(['{', '}', '.']) >= 0) problem = "a token name can't contain '{', '}' or '.'.";
            else if (obj.Any(member => !member.Key.StartsWith('$'))) problem = "a token can't also hold tokens or groups.";
            tokens.Add(new DesignToken(path,
                obj["$type"] is JsonValue own && own.GetValueKind() == JsonValueKind.String ? own.GetValue<string>() : null,
                groupType,
                obj["$description"] is JsonValue d && d.GetValueKind() == JsonValueKind.String ? d.GetValue<string>() : null,
                obj["$value"], problem));
        }
    }

    // Applies $extends: a copy of each group with the extended group's members merged under its own.
    private sealed class Extender(JsonObject root, List<string> problems)
    {
        public JsonObject Expand(JsonObject group, string path, HashSet<string> inProgress)
        {
            inProgress.Add(path);
            var result = new JsonObject();
            if (group["$extends"] is JsonValue extends && extends.GetValueKind() == JsonValueKind.String)
            {
                var targetPath = GroupPath(extends.GetValue<string>());
                if (inProgress.Contains(targetPath))
                    problems.Add($"'{path}' extends '{targetPath}' in a circle; the $extends is ignored.");
                else if (Find(targetPath) is not { } target)
                    problems.Add($"'{path}' extends '{targetPath}', which is not a group; the $extends is ignored.");
                else
                    Merge(result, Expand(target, targetPath, inProgress));
            }

            var local = new JsonObject();
            foreach (var (name, node) in group)
            {
                if (name == "$extends") continue;
                local[name] = node is JsonObject child && !child.ContainsKey("$value") && !name.StartsWith('$')
                    ? Expand(child, path.Length == 0 ? name : path + "." + name, inProgress)
                    : node?.DeepClone();
            }
            Merge(result, local);
            inProgress.Remove(path);
            return result;
        }

        // Local members win; two groups at the same name merge, anything else is replaced whole.
        private static void Merge(JsonObject into, JsonObject from)
        {
            foreach (var (name, node) in from.ToList())
            {
                if (into[name] is JsonObject existing && !existing.ContainsKey("$value")
                    && node is JsonObject incoming && !incoming.ContainsKey("$value") && !name.StartsWith('$'))
                    Merge(existing, incoming);
                else
                    into[name] = node?.DeepClone();
            }
        }

        private static string GroupPath(string reference)
        {
            if (IsCurlyAlias(reference, out var curly)) return curly;
            return string.Join(".", reference.TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Replace("~1", "/").Replace("~0", "~")));
        }

        private JsonObject? Find(string path)
        {
            JsonNode? node = root;
            foreach (var segment in path.Split('.'))
                node = (node as JsonObject)?[segment];
            return node is JsonObject group && !group.ContainsKey("$value") ? group : null;
        }
    }
}
