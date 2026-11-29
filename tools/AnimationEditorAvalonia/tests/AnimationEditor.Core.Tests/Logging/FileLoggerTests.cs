using System;
using System.IO;
using AnimationEditor.Core.Logging;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AnimationEditor.Core.Tests.Logging;

public class FileLoggerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"frb-logtest-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static Func<DateTimeOffset> At(int year, int month, int day) =>
        () => new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FormatEntry_WithoutException_WritesTimestampLevelAndMessage()
    {
        var timestamp = new DateTimeOffset(2026, 6, 28, 9, 30, 15, 250, TimeSpan.Zero);

        var line = FileLogger.FormatEntry(timestamp, LogLevel.Information, "App started", null);

        Assert.Equal("[2026-06-28 09:30:15.250] [Information] App started" + Environment.NewLine, line);
    }

    [Fact]
    public void FormatEntry_WithException_IncludesExceptionDetails()
    {
        var timestamp = new DateTimeOffset(2026, 6, 28, 9, 30, 15, 0, TimeSpan.Zero);
        var exception = new InvalidOperationException("boom");

        var line = FileLogger.FormatEntry(timestamp, LogLevel.Error, "Unhandled exception", exception);

        Assert.Contains("[Error] Unhandled exception", line);
        Assert.Contains("InvalidOperationException", line);
        Assert.Contains("boom", line);
    }

    [Fact]
    public void FormatEntry_WithContext_PutsContextBetweenLevelAndMessage()
    {
        var timestamp = new DateTimeOffset(2026, 6, 28, 9, 30, 15, 250, TimeSpan.Zero);

        var line = FileLogger.FormatEntry(timestamp, LogLevel.Information, "App started", null, "pid=42 v=1.2.3");

        Assert.Equal("[2026-06-28 09:30:15.250] [Information] [pid=42 v=1.2.3] App started" + Environment.NewLine, line);
    }

    [Fact]
    public void Log_AppendsFormattedEntryToTheDaysFile()
    {
        ILogger logger = new FileLogger(_dir, At(2026, 11, 29));

        logger.LogError(new InvalidOperationException("kaboom"), "Crash in {Source}", "Main");

        var contents = File.ReadAllText(Path.Combine(_dir, "log-2026-11-29.txt"));
        Assert.Contains("[Error]", contents);
        Assert.Contains("Crash in Main", contents);
        Assert.Contains("kaboom", contents);
    }

    [Fact]
    public void Log_WithContext_PrefixesEntriesWithProcessContext()
    {
        var logger = new FileLogger(_dir, At(2026, 11, 29), context: "pid=42 v=1.2.3");

        ((ILogger)logger).LogInformation("hello");

        Assert.Contains($"[pid=42 v=1.2.3 t{Environment.CurrentManagedThreadId}]", File.ReadAllText(logger.CurrentFilePath));
    }

    [Fact]
    public void Log_EntriesOnTwoDays_GoToTwoFiles()
    {
        var now = new DateTimeOffset(2026, 11, 28, 23, 59, 0, TimeSpan.Zero);
        ILogger logger = new FileLogger(_dir, () => now);

        logger.LogInformation("late");
        now = now.AddMinutes(2);
        logger.LogInformation("early");

        Assert.Contains("late", File.ReadAllText(Path.Combine(_dir, "log-2026-11-28.txt")));
        Assert.Contains("early", File.ReadAllText(Path.Combine(_dir, "log-2026-11-29.txt")));
    }

    // Debug/Trace are the per-event levels; they must not open the file on the caller's thread.
    [Fact]
    public void Log_DebugEntry_IsBufferedUntilTheNextInformation()
    {
        var logger = new FileLogger(_dir, At(2026, 11, 29));
        ILogger log = logger;

        log.LogDebug("queued");
        Assert.False(File.Exists(logger.CurrentFilePath));

        log.LogInformation("straight through");

        var contents = File.ReadAllText(logger.CurrentFilePath);
        Assert.True(contents.IndexOf("queued", StringComparison.Ordinal) < contents.IndexOf("straight through", StringComparison.Ordinal));
    }

    // Retention parses the name with the invariant calendar; a Buddhist-calendar year would never match.
    [Fact]
    public void FileNameFor_UnderANonGregorianCulture_StillParsesForRetention()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("th-TH");

            var name = FileLogger.FileNameFor(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));

            Assert.Equal("log-2026-11-29.txt", name);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Flush_WritesQueuedEntries()
    {
        var logger = new FileLogger(_dir, At(2026, 11, 29));

        ((ILogger)logger).LogTrace("traced");
        logger.Flush();

        Assert.Contains("traced", File.ReadAllText(logger.CurrentFilePath));
    }

    // A second launch writes to the same log while the primary has it open; a plain AppendAllText
    // (FileShare.Read) loses those lines to an IOException that the logger then swallows.
    [Fact]
    public void Log_WhileAnotherWriterHoldsTheFileOpen_StillAppends()
    {
        var logger = new FileLogger(_dir, At(2026, 11, 29));
        Directory.CreateDirectory(_dir);
        using var otherWriter = new FileStream(logger.CurrentFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);

        ((ILogger)logger).LogInformation("written while shared");

        using var reader = new FileStream(logger.CurrentFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Assert.Contains("written while shared", new StreamReader(reader).ReadToEnd());
    }

    [Fact]
    public void Log_WhenThePathCannotBeWritten_DoesNotThrow()
    {
        Directory.CreateDirectory(_dir);
        var blockingFile = Path.Combine(_dir, "blocker.txt");
        File.WriteAllText(blockingFile, "x");

        // A directory component that is really a file: CreateDirectory and the open both fail.
        ILogger logger = new FileLogger(Path.Combine(blockingFile, "sub"));

        logger.LogError(new InvalidOperationException("boom"), "cannot be written");
    }
}
