using IGB4.Diagnostics;
using Shouldly;

namespace IGB4.Tests.Diagnostics;

public class WindowSizeArgTests
{
    [Fact]
    public void Parse_WindowFlag_ReturnsSize()
    {
        WindowSizeArg.Parse(["--frb-auto", "--window", "450x800"]).ShouldBe((450, 800));
        WindowSizeArg.Parse(["--window", "450"]).ShouldBeNull();
        WindowSizeArg.Parse(["--frb-auto"]).ShouldBeNull();
    }
}
