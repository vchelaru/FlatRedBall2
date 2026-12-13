using Mahjong.Diagnostics;
using Shouldly;

namespace Mahjong.Tests.Diagnostics;

public class PerfScriptTests
{
    [Fact]
    public void GetHideGroup_ValueOnToken_ReturnsValue()
    {
        PerfScript.GetHideGroup("?diag=perf&mjdiag=icons").ShouldBe("icons");
        PerfScript.GetHideGroup("--mjdiag=board").ShouldBe("board");
    }

    [Fact]
    public void GetHideGroup_BareToken_ReturnsNull()
    {
        PerfScript.GetHideGroup("?diag=perf&mjdiag").ShouldBeNull();
        PerfScript.IsRequested("?diag=perf&mjdiag=icons").ShouldBeTrue();
    }
}
