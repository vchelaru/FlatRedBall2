using Microsoft.Extensions.Logging;

namespace AnimationEditor.Core.Logging;

/// <summary>
/// <see cref="ILoggerProvider"/> backing all categories with a single <see cref="FileLogger"/>, so code that takes an
/// <see cref="ILogger{T}"/> lands in the same daily files as <see cref="AppLog"/>.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly FileLogger _logger;

    public FileLoggerProvider(string directory) => _logger = new FileLogger(directory);

    public ILogger CreateLogger(string categoryName) => _logger;

    public void Dispose() => _logger.Flush();
}
