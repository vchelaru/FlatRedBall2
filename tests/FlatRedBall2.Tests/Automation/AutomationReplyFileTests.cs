using System;
using System.IO;
using System.Threading;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Automation;

public class AutomationReplyFileTests
{
    // KNI prints its own startup lines to stdout, so a file is the only reply channel guaranteed to hold nothing but replies.
    [Fact]
    public void EnableAutomationMode_FrbAutoOutFlag_WritesRepliesToThatFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"frb-auto-out-{Guid.NewGuid():N}.jsonl");
        var engine = new FlatRedBallService();
        try
        {
            engine.EnableAutomationMode(seed: null,
                new[] { "Game.exe", "--frb-auto", "--frb-auto-out", path },
                input: new StringReader("not json\n"));

            // An unparseable line is answered from the reader thread with no frame needed.
            SpinWait.SpinUntil(() => ReadShared(path).Contains("\"tag\":\"#1\""), TimeSpan.FromSeconds(5))
                .ShouldBeTrue();
        }
        finally
        {
            engine.Shutdown();
            File.Delete(path);
        }
    }

    [Fact]
    public void EnableAutomationMode_FrbAutoOutWithoutPath_Throws()
    {
        var engine = new FlatRedBallService();

        Should.Throw<ArgumentException>(() => engine.EnableAutomationMode(seed: null,
            new[] { "Game.exe", "--frb-auto", "--frb-auto-out" }, input: new StringReader(string.Empty)));
    }

    private static string ReadShared(string path)
    {
        if (!File.Exists(path))
            return string.Empty;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return new StreamReader(stream).ReadToEnd();
    }
}
