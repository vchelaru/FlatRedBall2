using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AmberIndex;
using AnimationEditor.Core.Paths;

namespace AnimationEditor.Core.Tokens;

/// <summary>One readable token file of a <see cref="TokenLibrary"/>.</summary>
public sealed record TokenFile(string FilePath, TokenSet Tokens);

/// <summary>
/// The token files found for a document, read through one AmberIndex <see cref="TokenReferenceContext"/>: what the picker
/// lists and what references resolve against. Files are keyed by path, not by the document's alias, because the picker
/// lists files the document does not reference yet. Build a new library to pick up changes on disk: a reused context
/// would resolve a token the change broke to its last good value instead of reporting it.
/// </summary>
public sealed class TokenLibrary
{
    private readonly TokenReferenceContext _context;
    // The alias each file has in _context; unrelated to the aliases a document gives it.
    private readonly Dictionary<FilePath, string> _aliases = new();
    // Paths _context refuses: a network path, or a character a Windows file name cannot hold.
    private readonly Dictionary<FilePath, TokenError> _refused = new();

    private TokenLibrary(TokenReferenceContext context, IEnumerable<string> paths)
    {
        _context = context;
        var files = new List<TokenFile>();
        foreach (var path in paths)
        {
            var key = new FilePath(path);
            if (_aliases.ContainsKey(key)) continue;
            var alias = context.SuggestAlias(path);
            try { context.AddFile(alias, path); }
            catch (ArgumentException ex)
            {
                _refused[key] = new TokenError(TokenErrorKind.UnreadableFile, ex.Message.Split(" (Parameter")[0]);
                continue;
            }
            _aliases[key] = alias;
            if (context.TryGetTokenSet(alias, out var tokens)) files.Add(new TokenFile(path, tokens));
        }
        Files = files;
    }

    /// <summary>A library with no files.</summary>
    public static TokenLibrary Empty { get; } = Load([]);

    /// <summary>
    /// The files that could be read, in the order given. A file that is not DTCG JSON is listed with no tokens; its
    /// references report <see cref="TokenErrorKind.UnreadableFile"/>.
    /// </summary>
    public IReadOnlyList<TokenFile> Files { get; }

    /// <summary>Reads each of <paramref name="paths"/> (full paths) from disk.</summary>
    public static TokenLibrary Load(IEnumerable<string> paths) => new(new TokenReferenceContext(AppContext.BaseDirectory), paths);

    /// <summary>Reads each of <paramref name="paths"/> from disk, except <paramref name="unsavedPath"/>, which holds <paramref name="unsaved"/>.</summary>
    internal static TokenLibrary Load(IEnumerable<string> paths, string unsavedPath, byte[] unsaved)
    {
        var key = new FilePath(unsavedPath);
        return new(new TokenReferenceContext(AppContext.BaseDirectory, fullPath => new FilePath(fullPath) == key
            ? new MemoryStream(unsaved)
            : new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)), paths);
    }

    // In-memory files, for tests. A null Json is a file that has gone missing since it was found.
    internal static TokenLibrary FromText(IEnumerable<(string Path, string? Json)> files)
    {
        var list = files.ToList();
        var baseDirectory = AppContext.BaseDirectory;
        // The context opens each file by the full path it makes, with Path, from the added path.
        var text = list.ToDictionary(f => Path.GetFullPath(Path.Combine(baseDirectory, f.Path)), f => f.Json); // OS path
        var context = new TokenReferenceContext(baseDirectory, fullPath => text.TryGetValue(fullPath, out var json) && json is not null
            ? new MemoryStream(Encoding.UTF8.GetBytes(json))
            : throw new FileNotFoundException(null, fullPath));
        return new TokenLibrary(context, list.Select(f => f.Path));
    }

    /// <summary>The readable file at <paramref name="path"/>, or null.</summary>
    public TokenFile? Get(string path)
    {
        var key = new FilePath(path);
        return Files.FirstOrDefault(f => new FilePath(f.FilePath) == key);
    }

    /// <summary>
    /// Resolves <paramref name="reference"/> to a number in the token file at <paramref name="filePath"/>. Returns null with
    /// <paramref name="error"/> set when it does not resolve.
    /// </summary>
    public double? ResolveNumber(string filePath, TokenReference reference, out TokenError? error)
    {
        if (_refused.TryGetValue(new FilePath(filePath), out error)) return null;
        if (!_aliases.TryGetValue(new FilePath(filePath), out var alias))
        {
            error = new TokenError(TokenErrorKind.MissingFile, $"Token file '{filePath}' wasn't found.");
            return null;
        }

        var local = new TokenReference(reference.Property, alias, reference.Path);
        if (_context.TryResolveDouble(local, out var value, out var failure))
        {
            error = null;
            return value;
        }
        // A file-level message quotes the reference, which here carries this library's alias, not the document's.
        error = new TokenError(TokenError.KindOf(failure.Kind), failure.Message.Replace(local.ReferenceText, reference.ReferenceText));
        return null;
    }
}
