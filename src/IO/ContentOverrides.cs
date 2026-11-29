using System;
using System.Collections.Generic;
using System.IO;

namespace FlatRedBall2.IO;

/// <summary>
/// The <c>--frb-content-override &lt;contentPath&gt;=&lt;filePath&gt;</c> redirects for one run:
/// each content path (as the game loads it, relative to the executable folder) maps to a file
/// read in its place.
/// </summary>
internal sealed class ContentOverrides
{
    internal const string Flag = "--frb-content-override";

    internal static ContentOverrides Empty { get; } = new(new Dictionary<string, string>());

    private readonly Dictionary<string, string> _filesByContentPath;

    private ContentOverrides(Dictionary<string, string> filesByContentPath) =>
        _filesByContentPath = filesByContentPath;

    /// <summary>Content path (normalized) to absolute override file.</summary>
    internal IReadOnlyDictionary<string, string> FilesByContentPath => _filesByContentPath;

    /// <summary>
    /// Reads every <see cref="Flag"/> pair from <paramref name="args"/>. Throws on a malformed pair
    /// or a missing override file, so a typo fails at startup rather than silently loading the
    /// original.
    /// </summary>
    internal static ContentOverrides Parse(IReadOnlyList<string> args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Count; i++)
        {
            if (args[i] != Flag) continue;

            string pair = i + 1 < args.Count ? args[++i] : string.Empty;
            int equals = pair.IndexOf('=');
            if (equals <= 0 || equals == pair.Length - 1)
                throw new ArgumentException(
                    $"{Flag} expects <contentPath>=<filePath>, got '{pair}'.");

            string contentPath = Normalize(pair.Substring(0, equals));
            string file = Path.GetFullPath(pair.Substring(equals + 1));
            if (!File.Exists(file))
                throw new FileNotFoundException(
                    $"{Flag}: override file '{file}' for '{contentPath}' does not exist.", file);
            map[contentPath] = file;
        }
        return map.Count == 0 ? Empty : new ContentOverrides(map);
    }

    internal bool TryResolve(string contentPath, out string overrideFile) =>
        _filesByContentPath.TryGetValue(Normalize(contentPath), out overrideFile!);

    /// <summary>
    /// Slashes forward, no leading <c>./</c> or separator, <c>..</c> segments collapsed, so the
    /// spellings engine loaders produce (a TMX's <c>Levels/../Tiles/a.tsx</c>) match one key.
    /// </summary>
    internal static string Normalize(string path)
    {
        var segments = new List<string>();
        foreach (var segment in path.Replace('\\', '/').Split('/'))
        {
            if (segment.Length == 0 || segment == ".") continue;
            if (segment == ".." && segments.Count > 0 && segments[^1] != "..")
                segments.RemoveAt(segments.Count - 1);
            else
                segments.Add(segment);
        }
        return string.Join('/', segments);
    }
}
