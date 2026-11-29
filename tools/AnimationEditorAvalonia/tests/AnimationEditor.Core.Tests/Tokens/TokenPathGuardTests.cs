using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

/// <summary>
/// Token file paths are stored in documents and typed into tests Windows-style, so token code reads them through
/// <c>FilePath</c>: <see cref="System.IO.Path"/> splits only on the host's separator and gets a <c>C:\proj\x</c> path
/// wrong on Linux. A line working on a path the file system itself returned may keep <c>Path</c> by ending in
/// <c>// OS path</c>.
/// </summary>
public class TokenPathGuardTests
{
    private static readonly string[] TokenSources =
    [
        "AnimationEditor.Core/Tokens",
        "AnimationEditor.App/MainWindow.Tokens.cs",
        "AnimationEditor.App/Controls/TokenFieldButton.cs",
    ];

    private static readonly Regex PathCall = new(
        @"(?<![\w.])Path\.(GetFileName|GetFileNameWithoutExtension|GetDirectoryName|GetExtension|GetFullPath|GetRelativePath|Combine|Join|ChangeExtension)\(",
        RegexOptions.Compiled);

    [Fact]
    public void TokenSource_ReadsPathsThroughFilePath()
    {
        string root = DocumentWriteGuardTests.SourceRoot();
        var files = TokenSources.SelectMany(source =>
        {
            string full = Path.Combine(root, source);
            return Directory.Exists(full) ? Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories) : [full];
        }).ToList();
        files.Count.ShouldBeGreaterThan(5);

        var hits = new List<string>();
        foreach (string file in files)
        {
            int number = 0;
            foreach (string line in File.ReadLines(file))
            {
                number++;
                if (PathCall.IsMatch(line) && !line.TrimEnd().EndsWith("// OS path", StringComparison.Ordinal))
                    hits.Add($"{Path.GetRelativePath(root, file).Replace('\\', '/')}:{number}");
            }
        }

        hits.ShouldBeEmpty("Use AnimationEditor.Core.Paths.FilePath (NoPath, GetDirectoryContainingThis, FullPath), or end the line in '// OS path' when the path came from the file system.");
    }
}
