using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using AnimationEditor.Core.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AnimationEditor.Core.Tests.Logging;

public class AppLogTests
{
    [Fact]
    public void Event_IsCompiledOutOfReleaseCallers()
    {
        // [Conditional("DEBUG")] removes the call, and its argument evaluation, from every Release caller.
        var method = typeof(AppLog).GetMethod(nameof(AppLog.Event))!;

        Assert.Contains(method.GetCustomAttributes<ConditionalAttribute>(), a => a.ConditionString == "DEBUG");
    }

    [Fact]
    public void Task_WritesOnlyWhileItsCategoryIsEnabled()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"frb-applog-{Guid.NewGuid():N}");
        var off = new DiagnosticCategory("AppLogTestsOff");
        var on = new DiagnosticCategory("AppLogTestsOn");
        var logger = new FileLogger(dir, () => new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        try
        {
            DiagnosticCategory.Enable("AppLogTestsOn");
            AppLog.Initialize(logger);

            AppLog.Task(off, "hidden");
            AppLog.Task(on, "shown");
            AppLog.Flush();

            var text = File.ReadAllText(logger.CurrentFilePath);
            Assert.DoesNotContain("hidden", text);
            Assert.Contains("[Trace] [AppLogTestsOn] shown", text);
        }
        finally
        {
            AppLog.Initialize(NullLogger.Instance);
            DiagnosticCategory.Enable(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    // Pins the Debug-only command trail an agent reads back later. AppLog.Event is
    // [Conditional("DEBUG")], so a Release test run (the release workflow) checks it is absent.
    [Fact]
    public void UndoManager_DoUndoRedo_AreLoggedAsCommandEvents()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"frb-applog-{Guid.NewGuid():N}");
        var logger = new FileLogger(dir, () => new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var undo = new AnimationEditor.Core.CommandsAndState.Commands.UndoManager();
        try
        {
            AppLog.Initialize(logger);

            undo.Execute(new NamedCommand("Rename Chain 'AppLogTestsWalk'"));
            undo.Undo();
            undo.Redo();
            AppLog.Flush();

#if DEBUG
            var text = File.ReadAllText(logger.CurrentFilePath);
            Assert.Contains("[Debug] [command] Do 'Rename Chain 'AppLogTestsWalk''", text);
            Assert.Contains("[command] Undo 'Rename Chain 'AppLogTestsWalk''", text);
            Assert.Contains("[command] Redo 'Rename Chain 'AppLogTestsWalk''", text);
#else
            var text = File.Exists(logger.CurrentFilePath) ? File.ReadAllText(logger.CurrentFilePath) : "";
            Assert.DoesNotContain("[command]", text);
#endif
        }
        finally
        {
            AppLog.Initialize(NullLogger.Instance);
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    private sealed class NamedCommand(string description) : AnimationEditor.Core.CommandsAndState.Commands.IUndoableCommand
    {
        public string Description { get; } = description;
        public bool Do() => true;
        public void Undo() { }
    }
}

public class DiagnosticCategoryTests
{
    [Fact]
    public void ParseNames_SplitsCommasAndTrims()
    {
        var names = DiagnosticCategory.ParseNames(" SelectionPerf, Wheel ,,");

        Assert.Equal(new[] { "SelectionPerf", "Wheel" }, names.OrderBy(n => n));
    }

    [Fact]
    public void IsEnabledFor_NamedCaseInsensitivelyOrStar_IsOnOtherwiseOff()
    {
        Assert.True(DiagnosticCategory.IsEnabledFor("Wheel", DiagnosticCategory.ParseNames("wheel")));
        Assert.True(DiagnosticCategory.IsEnabledFor("Wheel", DiagnosticCategory.ParseNames("*")));
        Assert.False(DiagnosticCategory.IsEnabledFor("Wheel", DiagnosticCategory.ParseNames("SelectionPerf")));
        Assert.False(DiagnosticCategory.IsEnabledFor("Wheel", DiagnosticCategory.ParseNames(null)));
    }
}
