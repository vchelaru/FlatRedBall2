using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Logging;

/// <summary>
/// The editor has one log, <see cref="AnimationEditor.Core.Logging.AppLog"/>. Debug/Trace/Console output goes nowhere a
/// later session can read, so the editor's source must not use it. Ad-hoc log files are caught by
/// <see cref="DocumentWriteGuardTests.DiagnosticsWrites_AreOnlyTheLogItself"/>.
/// </summary>
public class LogWriterGuardTests
{
    // The command-line tool's console output is its user interface, not a log.
    private static readonly string[] ConsoleTools = { "AnimationEditor.Cli" };

    private static readonly Regex OutputWrite = new(
        @"\b(Debug\.(WriteLine|Write|Print)|Trace\.(WriteLine|Write|TraceError|TraceWarning|TraceInformation)|Console\.(Error\.)?(WriteLine|Write))\(",
        RegexOptions.Compiled);

    [Fact]
    public void EditorSource_HasNoDebugTraceOrConsoleOutput()
    {
        string root = DocumentWriteGuardTests.SourceRoot();
        var hits = new List<string>();
        foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.Contains("/obj/") || relative.Contains("/bin/") || ConsoleTools.Contains(relative.Split('/')[0])) continue;
            int number = 0;
            foreach (string line in File.ReadLines(file))
            {
                number++;
                if (!line.TrimStart().StartsWith("//", StringComparison.Ordinal) && OutputWrite.IsMatch(line))
                    hits.Add($"{relative}:{number}");
            }
        }

        hits.ShouldBeEmpty("Log through AppLog (Info/Warn/Error, Event, or Task with a LogCategories category) instead.");
    }
}
