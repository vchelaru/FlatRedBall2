using System;
using System.IO;
using AnimationEditor.Core.IO;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Core.Logging;

/// <summary>
/// Resolves the <c>logs</c> folder that holds the editor's daily log files. A Release build defaults to next to the
/// running executable so the user can find and share it without hunting through <c>%APPDATA%</c>, falling back to the
/// per-user config dir that <see cref="AppSettingsLocation"/> uses when that directory isn't writable (e.g. under
/// <c>Program Files</c>). A Debug build always uses the per-user dir (see <see cref="ForBuild"/>).
/// </summary>
public static class LogFileLocation
{
    public const string FolderName = "logs";

    /// <param name="baseDirectory">
    /// The directory containing the running executable — i.e. <c>AppContext.BaseDirectory</c>.
    /// </param>
    public static FilePath NextToExecutable(string baseDirectory) =>
        new FilePath(Path.Combine(baseDirectory, FolderName));

    /// <param name="applicationDataRoot">
    /// The platform's per-user application-data root — i.e.
    /// <c>Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)</c>.
    /// </param>
    public static FilePath ForApplicationDataRoot(string applicationDataRoot) =>
        new FilePath(Path.Combine(applicationDataRoot, AppSettingsLocation.FolderName, FolderName));

    /// <summary>
    /// A Debug build's folder is always <see cref="ForApplicationDataRoot"/>: every worktree and bin folder logs to one
    /// place that survives a clean, so a later session can read what happened on which day. Release uses
    /// <see cref="Resolve"/>.
    /// </summary>
    public static FilePath ForBuild(bool isDebugBuild, string baseDirectory, string applicationDataRoot,
        Func<string, bool> isDirectoryWritable, Func<string, bool>? fileExists = null) =>
        isDebugBuild
            ? ForApplicationDataRoot(applicationDataRoot)
            : Resolve(baseDirectory, applicationDataRoot, isDirectoryWritable, fileExists);

    /// <summary>
    /// Picks <see cref="NextToExecutable"/> when its directory is writable and is not a Velopack
    /// <c>current</c> folder, otherwise <see cref="ForApplicationDataRoot"/>. The probes are injected so callers
    /// (and tests) control the side effects; <paramref name="fileExists"/> defaults to <see cref="File.Exists"/>.
    /// </summary>
    public static FilePath Resolve(string baseDirectory, string applicationDataRoot,
        Func<string, bool> isDirectoryWritable, Func<string, bool>? fileExists = null) =>
        !IsVelopackCurrentFolder(baseDirectory, fileExists ?? File.Exists) && isDirectoryWritable(baseDirectory)
            ? NextToExecutable(baseDirectory)
            : ForApplicationDataRoot(applicationDataRoot);

    /// <summary>
    /// Whether <paramref name="baseDirectory"/> is the <c>current</c> folder of a Velopack install (an <c>Update.exe</c>
    /// sits beside it). Velopack replaces that folder wholesale on each update, taking a log kept there with it.
    /// </summary>
    public static bool IsVelopackCurrentFolder(string baseDirectory, Func<string, bool> fileExists)
    {
        var folder = new FilePath(baseDirectory.TrimEnd('\\', '/'));
        if (!string.Equals(folder.NoPath, "current", StringComparison.OrdinalIgnoreCase))
            return false;

        return fileExists(folder.GetDirectoryContainingThis().FullPath.TrimEnd('/') + "/Update.exe");
    }
}
