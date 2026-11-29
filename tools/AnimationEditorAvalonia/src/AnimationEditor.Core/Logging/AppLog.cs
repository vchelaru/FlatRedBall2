using System;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace AnimationEditor.Core.Logging;

/// <summary>
/// The editor's one log: daily <c>log-yyyy-MM-dd.txt</c> files in <see cref="Directory"/>, pruned by
/// <see cref="LogRetention"/>. A no-op until <see cref="Initialize"/> runs, so code under test can call it freely. Every
/// call is safe from any thread and never throws. Never write a log file of your own: add an <see cref="Event"/> or a
/// <see cref="DiagnosticCategory"/>.
/// </summary>
public static class AppLog
{
    private static ILogger? _logger;
    private static FileLogger? _file;

    /// <summary>The folder holding the daily files, or null until a <see cref="FileLogger"/> is installed.</summary>
    public static string? Directory => _file?.Directory;

    /// <summary>Today's file, or null until a <see cref="FileLogger"/> is installed.</summary>
    public static string? CurrentFilePath => _file?.CurrentFilePath;

    public static void Initialize(ILogger logger)
    {
        _file?.Flush();
        _logger = logger;
        _file = logger as FileLogger;
    }

    /// <summary>Lifecycle and other rare facts, in every build. Written straight through, so a kill right after keeps it.</summary>
    public static void Info(string message) => Write(LogLevel.Information, message, null);

    public static void Warn(string message, Exception? exception = null) => Write(LogLevel.Warning, message, exception);

    public static void Error(string message, Exception? exception = null) => Write(LogLevel.Error, message, exception);

    /// <summary>
    /// An always-on Debug-build event (file open/save, command, selection, problem banner), tagged
    /// <c>[<paramref name="area"/>]</c>. Compiled out of Release callers together with its arguments, and buffered, so
    /// it costs a queue push. Keep it off per-frame and per-pointer-move paths; those belong in a
    /// <see cref="DiagnosticCategory"/>.
    /// </summary>
    [Conditional("DEBUG")]
    public static void Event(string area, string message) => Write(LogLevel.Debug, $"[{area}] {message}", null);

    /// <summary>
    /// A task diagnostic, written only while <paramref name="category"/> is switched on through
    /// <see cref="DiagnosticCategory.EnvironmentVariable"/>, in any build. Buffered. On a hot path, check
    /// <see cref="DiagnosticCategory.IsEnabled"/> first so the message is not even formatted.
    /// </summary>
    public static void Task(DiagnosticCategory category, string message)
    {
        if (category.IsEnabled)
            Write(LogLevel.Trace, $"[{category.Name}] {message}", null);
    }

    /// <summary>Writes buffered entries now. Any Info/Warn/Error does this too.</summary>
    public static void Flush() => _file?.Flush();

    private static void Write(LogLevel level, string message, Exception? exception)
    {
        try
        {
            _logger?.Log(level, default, message, exception, static (text, _) => text);
        }
        catch
        {
            // Logging must never crash the app.
        }
    }
}
