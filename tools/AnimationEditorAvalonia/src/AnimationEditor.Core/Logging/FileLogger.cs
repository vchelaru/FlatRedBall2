using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace AnimationEditor.Core.Logging;

/// <summary>
/// The <see cref="ILogger"/> behind <see cref="AppLog"/>: appends entries to <c>log-yyyy-MM-dd.txt</c> in
/// <see cref="Directory"/>, one file per local day (an entry goes to the file of its own timestamp). Information and
/// above are written straight through, so a kill right after keeps them; Debug and Trace are queued and written every
/// <see cref="FlushInterval"/> on a timer thread, or by the next straight-through entry, so they cost the caller a queue
/// push. Write failures are swallowed: logging must never itself crash the app.
/// </summary>
public sealed class FileLogger : ILogger
{
    public const string FilePrefix = "log-";
    public const string FileExtension = ".txt";
    public static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(250);

    private readonly Func<DateTimeOffset> _clock;
    private readonly string? _context;
    private readonly ConcurrentQueue<Pending> _pending = new();
    private Timer? _flushTimer;
    private static readonly object _gate = new();

    /// <param name="directory">Folder for the daily files; created on first write.</param>
    /// <param name="clock">Injected for deterministic timestamps in tests; defaults to local now.</param>
    /// <param name="context">Process identity (pid, version) stamped on every entry, so lines from several processes
    /// appending to one file can be told apart. A <c>t&lt;id&gt;</c> managed-thread tag is added per entry.</param>
    public FileLogger(string directory, Func<DateTimeOffset>? clock = null, string? context = null)
    {
        Directory = directory;
        _clock = clock ?? (() => DateTimeOffset.Now);
        _context = context;
    }

    public string Directory { get; }

    /// <summary>The file entries stamped now go to.</summary>
    public string CurrentFilePath => PathFor(_clock());

    public string PathFor(DateTimeOffset at) => Path.Combine(Directory, FileNameFor(at));

    public static string FileNameFor(DateTimeOffset at) =>
        FilePrefix + at.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + FileExtension;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        var now = _clock();
        var entry = new Pending(now, logLevel, formatter(state, exception), exception, Environment.CurrentManagedThreadId);
        if (logLevel < LogLevel.Information)
        {
            // Formatted on the flush thread: the caller pays for the message and a queue push only.
            _pending.Enqueue(entry);
            if (_flushTimer == null)
            {
                var timer = new Timer(_ => Flush(), null, FlushInterval, FlushInterval);
                if (Interlocked.CompareExchange(ref _flushTimer, timer, null) != null) timer.Dispose();
            }
            return;
        }
        lock (_gate)
        {
            DrainLocked();
            Append(PathFor(now), Format(entry));
        }
    }

    private readonly record struct Pending(DateTimeOffset At, LogLevel Level, string Message, Exception? Exception, int ThreadId);

    private string Format(Pending entry) =>
        FormatEntry(entry.At, entry.Level, entry.Message, entry.Exception, _context == null ? null : $"{_context} t{entry.ThreadId}");

    /// <summary>Writes the queued Debug/Trace entries now.</summary>
    public void Flush()
    {
        if (_pending.IsEmpty) return;
        lock (_gate) DrainLocked();
    }

    /// <summary>
    /// Formats one entry as <c>[yyyy-MM-dd HH:mm:ss.fff] [Level] [context] message</c> (no context bracket when
    /// <paramref name="context"/> is null), followed by the full exception (type, message, inner exceptions, stack)
    /// on the next lines when present.
    /// </summary>
    public static string FormatEntry(DateTimeOffset timestamp, LogLevel level, string message, Exception? exception,
        string? context = null)
    {
        var sb = new StringBuilder();
        sb.Append('[').Append(timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append("] [")
          .Append(level).Append("] ");
        if (context != null)
            sb.Append('[').Append(context).Append("] ");
        sb.Append(message).AppendLine();
        if (exception != null)
            sb.AppendLine(exception.ToString());
        return sb.ToString();
    }

    // Groups the queue into one write per day file, in order.
    private void DrainLocked()
    {
        string? path = null;
        var batch = new StringBuilder();
        while (_pending.TryDequeue(out var entry))
        {
            var entryPath = PathFor(entry.At);
            if (path != null && entryPath != path)
            {
                Append(path, batch.ToString());
                batch.Clear();
            }
            path = entryPath;
            batch.Append(Format(entry));
        }
        if (path != null) Append(path, batch.ToString());
    }

    private void Append(string path, string text)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            // Opened per write and closed straight away, so nothing sits in a stream buffer when the process is
            // killed. ReadWrite sharing lets a second launch append (and the user read) while we have it open.
            using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            var bytes = Encoding.UTF8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }
        catch
        {
            // Logging must never crash the app — swallow IO failures.
        }
    }
}
