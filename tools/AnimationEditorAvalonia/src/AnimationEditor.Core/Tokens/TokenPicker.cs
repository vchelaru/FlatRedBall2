using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnimationEditor.Core.Paths;

namespace AnimationEditor.Core.Tokens;

/// <summary>What a row of the Inspector's token menu is.</summary>
public enum TokenPickerKind
{
    /// <summary>"No token": a plain number. Picking it unbinds.</summary>
    NoToken,
    /// <summary>A disabled caption, such as "Used in this file".</summary>
    Header,
    Separator,
    /// <summary>A number token; picking it binds the field.</summary>
    Token,
    /// <summary>A token group or a token file, opening a submenu of <see cref="TokenPickerEntry.Children"/>.</summary>
    Group,
    /// <summary>Opens <see cref="TokenPickerEntry.FilePath"/> in the default app.</summary>
    OpenFile,
}

/// <summary>
/// One row of the token menu. <see cref="Detail"/> is the grey second line (a token's <c>$description</c>, its alias
/// target, or where a used token lives) or, for a file row, the file name.
/// </summary>
public sealed record TokenPickerEntry(
    TokenPickerKind Kind,
    string Label,
    string? Detail = null,
    double? Value = null,
    string? FilePath = null,
    string? TokenPath = null,
    bool IsChecked = false,
    IReadOnlyList<TokenPickerEntry>? Children = null)
{
    /// <summary>The submenu of a <see cref="TokenPickerKind.Group"/>; empty for every other kind.</summary>
    public IReadOnlyList<TokenPickerEntry> Items => Children ?? [];
}

/// <summary>
/// Lays out the Inspector's token menu: "No token", then "Used in this file" (most used first), then every number token
/// of every found file as a tree that mirrors the token groups. A group with a single child collapses into one row
/// (<c>Fx/Flash</c>), and the file level is skipped when only one token file is found.
/// </summary>
public static class TokenPicker
{
    /// <summary>The menu for a field whose current binding is <paramref name="current"/> (null when unbound).</summary>
    public static IReadOnlyList<TokenPickerEntry> Build(TokenDocument document, TokenLibrary library, TokenReference? current)
    {
        var currentPath = current is null ? null : FilePathOfAlias(document, current.Alias);
        bool IsCurrent(string filePath, string tokenPath) =>
            current is not null && currentPath is not null && current.TokenPath == tokenPath && new FilePath(filePath) == new FilePath(currentPath);

        var entries = new List<TokenPickerEntry> { new(TokenPickerKind.NoToken, "No token", IsChecked: current is null) };
        var files = library.Files;
        bool many = files.Count > 1;

        var used = new List<TokenPickerEntry>();
        foreach (var usage in TokenBindings.Usage(document.Save))
        {
            if (FilePathOfAlias(document, usage.Alias) is not { } path || library.Get(path, out _) is not { } file) continue;
            if (file.NumberTokens.FirstOrDefault(t => t.Path == usage.TokenPath) is not { } token) continue;
            var (groups, name) = SplitLast(usage.TokenPath);
            var where = groups.Length == 0 ? null : string.Join('/', groups);
            var detail = many ? (where is null ? usage.Alias : $"{usage.Alias}: {where}") : where;
            used.Add(new(TokenPickerKind.Token, name, detail, token.Value, file.FilePath, token.Path, IsCurrent(file.FilePath, token.Path)));
        }
        if (used.Count > 0)
        {
            entries.Add(new(TokenPickerKind.Separator, ""));
            entries.Add(new(TokenPickerKind.Header, "Used in this file"));
            entries.AddRange(used);
        }

        entries.Add(new(TokenPickerKind.Separator, ""));
        if (files.Count == 0)
        {
            entries.Add(new(TokenPickerKind.Header, $"No {TokenFileFinder.Extension} files found"));
            return entries;
        }
        if (!many)
        {
            var file = files[0];
            entries.AddRange(Tree(file, IsCurrent));
            entries.Add(new(TokenPickerKind.Separator, ""));
            entries.Add(new(TokenPickerKind.OpenFile, $"Open {Path.GetFileName(file.FilePath)} in Editor", FilePath: file.FilePath));
            return entries;
        }
        foreach (var file in files)
        {
            var children = Tree(file, IsCurrent).ToList();
            children.Add(new(TokenPickerKind.Separator, ""));
            children.Add(new(TokenPickerKind.OpenFile, "Open in Editor", FilePath: file.FilePath));
            entries.Add(new(TokenPickerKind.Group, TokenBindings.AliasFor(document, file.FilePath), Path.GetFileName(file.FilePath),
                FilePath: file.FilePath, Children: children));
        }
        return entries;
    }

    private static string? FilePathOfAlias(TokenDocument document, string alias) =>
        document.Save.TokenFiles.FirstOrDefault(f => f.Alias == alias) is { } tokenFile ? document.FullPathOf(tokenFile) : null;

    private static (string[] Groups, string Name) SplitLast(string tokenPath)
    {
        var parts = tokenPath.Split('.');
        return (parts[..^1], parts[^1]);
    }

    // A trie of the file's number token paths; a node is a group, a token, or (rarely) both.
    private sealed class Node
    {
        public readonly List<(string Name, Node Node)> Children = new();
        public NumberToken? Token;

        public Node Child(string name)
        {
            foreach (var (n, node) in Children) if (n == name) return node;
            var created = new Node();
            Children.Add((name, created));
            return created;
        }
    }

    private static IEnumerable<TokenPickerEntry> Tree(DesignTokenFile file, Func<string, string, bool> isCurrent)
    {
        var root = new Node();
        foreach (var token in file.NumberTokens)
        {
            var node = root;
            foreach (var part in token.Path.Split('.')) node = node.Child(part);
            node.Token = token;
        }
        return Rows(root, file, isCurrent);
    }

    private static IEnumerable<TokenPickerEntry> Rows(Node group, DesignTokenFile file, Func<string, string, bool> isCurrent)
    {
        foreach (var (name, child) in group.Children)
        {
            var label = name;
            var node = child;
            // Compact folders: a group whose only child is one group or one token becomes one row.
            while (node.Token is null && node.Children.Count == 1)
            {
                label += "/" + node.Children[0].Name;
                node = node.Children[0].Node;
            }
            if (node.Token is { } token)
                yield return TokenRow(label, token, file, isCurrent);
            if (node.Children.Count > 0)
                yield return new(TokenPickerKind.Group, label, Children: Rows(node, file, isCurrent).ToList());
        }
    }

    private static TokenPickerEntry TokenRow(string label, NumberToken token, DesignTokenFile file, Func<string, string, bool> isCurrent)
    {
        var detail = token.Description ?? AliasTextOf(file, token.Path);
        return new(TokenPickerKind.Token, label, detail, token.Value, file.FilePath, token.Path, isCurrent(file.FilePath, token.Path));
    }

    // "= {Shubby.Body.Unit}" for a token whose value is a curly-brace alias.
    private static string? AliasTextOf(DesignTokenFile file, string path) =>
        file.Tokens.FirstOrDefault(t => t.Path == path)?.Value is JsonValue value
        && value.GetValueKind() == JsonValueKind.String
        && value.GetValue<string>() is { } text && text.StartsWith('{')
            ? $"= {text}"
            : null;
}
