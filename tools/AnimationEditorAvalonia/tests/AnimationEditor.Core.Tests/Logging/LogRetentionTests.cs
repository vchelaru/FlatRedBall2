using System;
using System.IO;
using AnimationEditor.Core.Logging;
using Xunit;

namespace AnimationEditor.Core.Tests.Logging;

public class LogRetentionTests
{
    private static readonly DateTime Today = new(2026, 11, 29);

    [Fact]
    public void FilesToDelete_OlderThanMaxAge_AreDeleted()
    {
        var files = new[]
        {
            new LogRetention.LogFile("log-2026-11-29.txt", new DateTime(2026, 11, 29), 10),
            new LogRetention.LogFile("log-2026-11-15.txt", new DateTime(2026, 11, 15), 10),
            new LogRetention.LogFile("log-2026-11-14.txt", new DateTime(2026, 11, 14), 10),
        };

        var deleted = LogRetention.FilesToDelete(files, Today, maxAgeDays: 14, maxTotalBytes: 1000);

        Assert.Equal(new[] { "log-2026-11-14.txt" }, deleted);
    }

    [Fact]
    public void FilesToDelete_OverTotalSize_DeletesOldestFirstButKeepsToday()
    {
        var files = new[]
        {
            new LogRetention.LogFile("log-2026-11-27.txt", new DateTime(2026, 11, 27), 60),
            new LogRetention.LogFile("log-2026-11-29.txt", new DateTime(2026, 11, 29), 200),
            new LogRetention.LogFile("log-2026-11-28.txt", new DateTime(2026, 11, 28), 60),
        };

        var deleted = LogRetention.FilesToDelete(files, Today, maxAgeDays: 14, maxTotalBytes: 100);

        // Today's file alone is over the cap; it stays because this run is about to append to it.
        Assert.Equal(new[] { "log-2026-11-27.txt", "log-2026-11-28.txt" }, deleted);
    }

    [Fact]
    public void TryParseDate_OnlyMatchesDailyLogNames()
    {
        Assert.Equal(new DateTime(2026, 11, 3), LogRetention.TryParseDate("log-2026-11-03.txt"));
        Assert.Null(LogRetention.TryParseDate("log.txt"));
        Assert.Null(LogRetention.TryParseDate("log-notadate.txt"));
        Assert.Null(LogRetention.TryParseDate("running.marker"));
    }

    [Fact]
    public void Apply_DeletesOnlyExpiredDailyFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"frb-logret-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "log-2026-10-01.txt"), "old");
            File.WriteAllText(Path.Combine(dir, "log-2026-11-28.txt"), "recent");
            File.WriteAllText(Path.Combine(dir, "running.marker"), "keep");

            LogRetention.Apply(dir, Today);

            Assert.False(File.Exists(Path.Combine(dir, "log-2026-10-01.txt")));
            Assert.True(File.Exists(Path.Combine(dir, "log-2026-11-28.txt")));
            Assert.True(File.Exists(Path.Combine(dir, "running.marker")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
