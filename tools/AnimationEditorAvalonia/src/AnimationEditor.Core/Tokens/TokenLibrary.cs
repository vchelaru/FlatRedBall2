using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnimationEditor.Core.Paths;

namespace AnimationEditor.Core.Tokens;

/// <summary>The token files found for a document, loaded: what the picker lists and what references resolve against.</summary>
public sealed class TokenLibrary
{
    private readonly Dictionary<FilePath, DesignTokenFile> _files = new();
    private readonly Dictionary<FilePath, TokenError> _errors = new();

    /// <summary>A library with no files.</summary>
    public static TokenLibrary Empty { get; } = new();

    /// <summary>The files that loaded, in the order given.</summary>
    public IReadOnlyList<DesignTokenFile> Files { get; private set; } = [];

    /// <summary>Each path that did not load, with why (<see cref="TokenErrorKind.MissingFile"/> or <see cref="TokenErrorKind.UnreadableFile"/>).</summary>
    public IReadOnlyDictionary<FilePath, TokenError> LoadErrors => _errors;

    /// <summary>Reads each of <paramref name="paths"/> from disk. A file that is missing or not DTCG JSON is recorded in <see cref="LoadErrors"/>.</summary>
    public static TokenLibrary Load(IEnumerable<string> paths)
    {
        var library = new TokenLibrary();
        var files = new List<DesignTokenFile>();
        foreach (var path in paths)
        {
            var key = new FilePath(path);
            if (library._files.ContainsKey(key) || library._errors.ContainsKey(key)) continue;
            try
            {
                var file = DesignTokenFile.Load(path);
                library._files[key] = file;
                files.Add(file);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                library._errors[key] = new TokenError(TokenErrorKind.MissingFile, $"Token file '{path}' doesn't exist.");
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                library._errors[key] = new TokenError(TokenErrorKind.UnreadableFile, $"Token file '{path}' can't be read: {ex.Message}");
            }
        }
        library.Files = files;
        return library;
    }

    /// <summary>A library of already-parsed files, for tests and callers that read the files themselves.</summary>
    public static TokenLibrary FromFiles(IEnumerable<DesignTokenFile> files)
    {
        var library = new TokenLibrary();
        foreach (var file in files) library._files[new FilePath(file.FilePath)] = file;
        library.Files = library._files.Values.ToList();
        return library;
    }

    /// <summary>The loaded file at <paramref name="path"/>, or why there is none.</summary>
    public DesignTokenFile? Get(string path, out TokenError? error)
    {
        var key = new FilePath(path);
        if (_files.TryGetValue(key, out var file)) { error = null; return file; }
        error = _errors.TryGetValue(key, out var loadError)
            ? loadError
            : new TokenError(TokenErrorKind.MissingFile, $"Token file '{path}' wasn't found.");
        return null;
    }
}
