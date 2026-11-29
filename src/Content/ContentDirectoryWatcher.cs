using System;
using System.Collections.Generic;
using System.IO;

namespace FlatRedBall2.Content;

/// <summary>
/// Watches a directory recursively, debounces bursts of changes globally (waits until all writes
/// settle), then for each dirty file invokes a copy step followed by the user callback. Built on
/// top of an injectable <see cref="IDirectoryWatcher"/> so debounce / batch logic is unit-testable
/// without real filesystem timing.
/// </summary>
public class ContentDirectoryWatcher : IDisposable
{
    private readonly IDirectoryWatcher _source;
    private readonly Action<string> _onChanged;
    private readonly Func<string, bool> _copyToDestination;
    private readonly object _lock = new();
    private readonly HashSet<string> _dirtyPaths = new();
    private DateTime? _lastActivity;
    private bool _disposed;

    /// <summary>
    /// How long to wait after the LATEST change event (across all files) before processing the
    /// dirty batch. Editors and build tools fire bursts of events; global debounce avoids reloading
    /// while writes are still in flight. Default 150 ms.
    /// </summary>
    public TimeSpan Debounce { get; set; } = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// File extensions (case-insensitive, leading dot) that should flow through the watcher even
    /// when the destination file does not yet exist in the build output. Normally the engine
    /// filters out unknown source paths to ignore editor temp/scratch files; that filter blocks
    /// legitimately-new assets too (e.g. dropping a new PNG that a TMX now references). Extensions
    /// in this set are treated as "new file is a real asset" — the engine creates the destination
    /// directory if needed, copies the file, then fires the callback.
    /// <para>
    /// Defaults to <c>.png</c> and <c>.tsx</c> (the common TMX-references-new-asset case). Mutate
    /// this set to customize: <c>watcher.AutoCopyExtensions.Add(".ogg")</c>. Removing an entry
    /// restores the default "require dest to exist" behavior for that extension.
    /// </para>
    /// <para>
    /// Gum file types (<c>.gumx</c>, <c>.gusx</c>, <c>.gutx</c>, <c>.behx</c>, <c>.ganx</c>) are
    /// intentionally NOT included — Gum runs its own hot-reload pipeline and layering the engine's
    /// copy on top would conflict.
    /// </para>
    /// </summary>
    public HashSet<string> AutoCopyExtensions { get; } =
        new(StringComparer.OrdinalIgnoreCase) { ".png", ".tsx" };

    /// <summary>
    /// File extensions (case-insensitive, leading dot) whose changes should trigger
    /// <see cref="AutoReloadAction"/> before the user callback runs. Defaults to <c>.png</c> so
    /// a texture edit patches the live <c>Texture2D</c> via <c>Engine.Content.TryReload</c>
    /// without per-game boilerplate. Add <c>.achx</c> / other types as engine support lands.
    /// </summary>
    public HashSet<string> AutoReloadExtensions { get; } =
        new(StringComparer.OrdinalIgnoreCase) { ".png" };

    /// <summary>
    /// File extensions (case-insensitive, leading dot) that this watcher should ignore entirely:
    /// no copy, no auto-reload, no user callback. Empty by default. Add file types here when
    /// another hot-reload pipeline owns them and the user callback would conflict.
    /// </summary>
    public HashSet<string> IgnoredExtensions { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Directory names (case-insensitive) whose contents are dropped before they ever reach the
    /// dirty set. Defaults to the build and tool folders — <c>bin</c>, <c>obj</c>, <c>.vs</c>,
    /// <c>.git</c> — which churn constantly and never hold content. Matching is per path segment,
    /// so <c>Content/obj/</c> (the MGCB intermediate folder) is covered as well as a top-level
    /// <c>obj/</c>. Relevant to watchers rooted above <c>Content/</c>; harmless below it.
    /// </summary>
    public HashSet<string> IgnoredDirectories { get; } =
        new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", ".vs", ".git" };

    /// <summary>
    /// Per-path reload step invoked after successful copy but before <c>onChanged</c>, when the
    /// file's extension is in <see cref="AutoReloadExtensions"/>. Returns <c>true</c> if the
    /// change was handled in-place (e.g. live <c>Texture2D.SetData</c> on a same-dimension PNG)
    /// — in that case the user <c>onChanged</c> callback is suppressed, since
    /// <c>RestartScreen(HotReload)</c> would tear down the very objects the in-place patch
    /// just updated. Returns <c>false</c> if the engine couldn't handle it (different dimensions,
    /// asset not registered, etc.) — the user callback fires as the fallback path.
    /// <para>
    /// The <see cref="Screen"/> wires this to <c>Engine.Content.TryReload(destPath)</c> when the
    /// watcher is registered via <see cref="Screen.WatchContentDirectory(string, Action{string}, string?)"/>.
    /// Null by default — the bare constructor does not assume a reload policy.
    /// </para>
    /// </summary>
    public Func<string, bool>? AutoReloadAction { get; set; }

    /// <param name="source">Underlying directory event source.</param>
    /// <param name="onChanged">Invoked once per dirty file after copy succeeds.</param>
    /// <param name="copyToDestination">
    /// Per-path copy step. Receives the relative path; returns <c>true</c> to proceed to the
    /// callback, <c>false</c> to skip silently (e.g. source file deleted). Throw
    /// <see cref="IOException"/> to signal "file mid-write" — the path is re-marked dirty and
    /// retried after the next debounce window.
    /// </param>
    public ContentDirectoryWatcher(IDirectoryWatcher source, Action<string> onChanged, Func<string, bool> copyToDestination)
    {
        _source = source;
        _onChanged = onChanged;
        _copyToDestination = copyToDestination;
        _source.Changed += MarkChanged;
    }

    // Relative paths whose content comes from a --frb-content-override file, keyed with forward
    // slashes, to the watcher on that file's folder.
    private readonly Dictionary<string, IDirectoryWatcher> _redirects = new(StringComparer.OrdinalIgnoreCase);

    internal IReadOnlyCollection<string> RedirectedPaths => _redirects.Keys;

    /// <summary>
    /// Reports <paramref name="relativePath"/> changed when <paramref name="overrideFileName"/>
    /// changes under <paramref name="overrideSource"/>, and stops watching the source copy of it:
    /// the game reads the override file, so edits to the original would reload nothing. Redirected
    /// paths skip the copy step, since the override is read in place.
    /// </summary>
    internal void RedirectTo(string relativePath, IDirectoryWatcher overrideSource, string overrideFileName)
    {
        string key = relativePath.Replace('\\', '/');
        _redirects[key] = overrideSource;
        overrideSource.Changed += changed =>
        {
            if (string.Equals(changed, overrideFileName, StringComparison.OrdinalIgnoreCase))
                MarkChangedAt(key, DateTime.UtcNow);
        };
    }

    private bool IsRedirected(string relativePath) =>
        _redirects.Count > 0 && _redirects.ContainsKey(relativePath.Replace('\\', '/'));

    private void MarkChanged(string relativePath)
    {
        if (IsRedirected(relativePath)) return;
        MarkChangedAt(relativePath, DateTime.UtcNow);
    }

    /// <summary>Test seam: marks a path dirty as if a file event arrived at <paramref name="when"/>.</summary>
    internal void MarkChangedAt(string relativePath, DateTime when)
    {
        // Filtered here rather than in Tick so a build storm can't grow the dirty set without bound.
        if (IsUnderIgnoredDirectory(relativePath)) return;
        lock (_lock)
        {
            _dirtyPaths.Add(relativePath);
            _lastActivity = when;
        }
    }

    private bool IsUnderIgnoredDirectory(string relativePath)
    {
        if (IgnoredDirectories.Count == 0) return false;
        foreach (var segment in relativePath.Split('/', '\\'))
        {
            if (IgnoredDirectories.Contains(segment)) return true;
        }
        return false;
    }

    /// <summary>
    /// Called by the engine each frame on the game thread. If the most recent change was longer
    /// ago than <see cref="Debounce"/>, processes every dirty path: copy → callback. Paths whose
    /// copy throws <see cref="IOException"/> are re-marked dirty for retry.
    /// </summary>
    public void Tick(DateTime now)
    {
        List<string>? toProcess = null;
        lock (_lock)
        {
            if (_lastActivity == null || (now - _lastActivity.Value) < Debounce) return;
            toProcess = new List<string>(_dirtyPaths);
            _dirtyPaths.Clear();
            _lastActivity = null;
        }

        List<string>? failed = null;
        foreach (var rel in toProcess)
        {
            if (IgnoredExtensions.Contains(Path.GetExtension(rel))) continue;
            try
            {
                if (IsRedirected(rel) || _copyToDestination(rel))
                {
                    bool handledInPlace = false;
                    if (AutoReloadAction != null
                        && AutoReloadExtensions.Contains(Path.GetExtension(rel)))
                    {
                        handledInPlace = AutoReloadAction(rel);
                    }
                    if (!handledInPlace)
                        _onChanged(rel);
                }
            }
            catch (IOException)
            {
                (failed ??= new List<string>()).Add(rel);
            }
        }

        if (failed != null)
        {
            lock (_lock)
            {
                foreach (var f in failed) _dirtyPaths.Add(f);
                _lastActivity = now;
            }
        }
    }

    /// <summary>Stops watching, unhooks the source event, and disposes the underlying watcher. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _source.Changed -= MarkChanged;
        _source.Dispose();
        foreach (var redirect in _redirects.Values) redirect.Dispose();
    }
}
