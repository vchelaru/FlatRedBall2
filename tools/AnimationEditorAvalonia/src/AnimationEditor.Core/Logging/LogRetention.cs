using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace AnimationEditor.Core.Logging;

/// <summary>Deletes old daily log files at startup, by age and by the folder's total size.</summary>
public static class LogRetention
{
    public const int MaxAgeDays = 14;
    public const long MaxTotalBytes = 100L * 1024 * 1024;

    public readonly record struct LogFile(string Name, DateTime Day, long Bytes);

    /// <summary>
    /// Names to delete: files older than <paramref name="maxAgeDays"/>, then the oldest until the rest fit in
    /// <paramref name="maxTotalBytes"/>. Today's file always stays, since this run is about to append to it.
    /// </summary>
    public static IReadOnlyList<string> FilesToDelete(IEnumerable<LogFile> files, DateTime today, int maxAgeDays, long maxTotalBytes)
    {
        var oldestFirst = files.OrderBy(f => f.Day).ToList();
        var deleted = new List<string>();
        long total = oldestFirst.Sum(f => f.Bytes);
        foreach (var file in oldestFirst)
        {
            if (file.Day.Date >= today.Date) break;
            if ((today.Date - file.Day.Date).TotalDays > maxAgeDays || total > maxTotalBytes)
            {
                deleted.Add(file.Name);
                total -= file.Bytes;
            }
        }
        return deleted;
    }

    /// <summary>The day in a <c>log-yyyy-MM-dd.txt</c> name, or null for any other file.</summary>
    public static DateTime? TryParseDate(string fileName)
    {
        if (!fileName.StartsWith(FileLogger.FilePrefix, StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(FileLogger.FileExtension, StringComparison.OrdinalIgnoreCase))
            return null;
        var day = fileName[FileLogger.FilePrefix.Length..^FileLogger.FileExtension.Length];
        return DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    /// <summary>Applies <see cref="FilesToDelete"/> to <paramref name="directory"/>. Never throws.</summary>
    public static void Apply(string directory, DateTime today)
    {
        try
        {
            if (!System.IO.Directory.Exists(directory)) return;
            var files = new DirectoryInfo(directory).EnumerateFiles()
                .Select(info => (info, day: TryParseDate(info.Name)))
                .Where(f => f.day != null)
                .Select(f => new LogFile(f.info.Name, f.day!.Value, f.info.Length));
            foreach (var name in FilesToDelete(files, today, MaxAgeDays, MaxTotalBytes))
            {
                try { File.Delete(Path.Combine(directory, name)); }
                catch { /* in use by another editor process; next launch tries again */ }
            }
        }
        catch
        {
            // A log that cannot be pruned is just a log that keeps growing.
        }
    }
}
