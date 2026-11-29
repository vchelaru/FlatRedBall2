using System;
using System.Collections.Generic;
using System.Linq;

namespace AnimationEditor.Core.Logging;

/// <summary>
/// A named group of task diagnostics for <see cref="AppLog.Task"/>, off unless its name (or <c>*</c>) is listed in
/// <see cref="EnvironmentVariable"/> when the editor starts, e.g. <c>AE_LOG_CATEGORIES=SelectionPerf,Wheel</c>.
/// Declare new ones in <see cref="LogCategories"/>.
/// </summary>
public sealed class DiagnosticCategory
{
    public const string EnvironmentVariable = "AE_LOG_CATEGORIES";

    private static readonly object Gate = new();
    private static readonly List<DiagnosticCategory> All = new();
    private static IReadOnlySet<string> _enabledNames = ParseNames(null);

    public string Name { get; }

    /// <summary>A plain field read, cheap enough for any hot path.</summary>
    public bool IsEnabled { get; private set; }

    public DiagnosticCategory(string name)
    {
        Name = name;
        lock (Gate)
        {
            All.Add(this);
            IsEnabled = IsEnabledFor(name, _enabledNames);
        }
    }

    /// <summary>Switches on exactly the listed categories (comma-separated; <c>*</c> is all), declared or not yet declared.</summary>
    public static void Enable(string? names)
    {
        var set = ParseNames(names);
        lock (Gate)
        {
            _enabledNames = set;
            foreach (var category in All)
                category.IsEnabled = IsEnabledFor(category.Name, set);
        }
    }

    /// <summary>Names of the categories that are on, for the session header.</summary>
    public static IReadOnlyList<string> EnabledNames
    {
        get
        {
            lock (Gate) return _enabledNames.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public static IReadOnlySet<string> ParseNames(string? names) =>
        new HashSet<string>(
            (names ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);

    public static bool IsEnabledFor(string name, IReadOnlySet<string> enabledNames) =>
        enabledNames.Contains("*") || enabledNames.Contains(name);
}

/// <summary>The task categories. Add one here when a problem needs its own tracing; leave it in, it costs nothing while off.</summary>
public static class LogCategories
{
    /// <summary>Per-step timings of a selection change (tree sync, timeline rebuild, preview sync).</summary>
    public static readonly DiagnosticCategory SelectionPerf = new("SelectionPerf");

    /// <summary>A once-a-second sequence-timeline frame summary and window-wide UI-thread stalls (the F3 numbers).</summary>
    public static readonly DiagnosticCategory TimelinePerf = new("TimelinePerf");

    /// <summary>Each wheel event's delta and touchpad/mouse classification.</summary>
    public static readonly DiagnosticCategory Wheel = new("Wheel");

    /// <summary>What an OS drag-and-drop onto the editor carried and how it was resolved.</summary>
    public static readonly DiagnosticCategory DragDrop = new("DragDrop");
}
