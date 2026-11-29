using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class PopupSlotsTests
{
    [Fact]
    public void FirstFree_SlotsInUse_ReturnsLowestGap()
    {
        PopupSlots.FirstFree(new[] { 0, 2 }).ShouldBe(1);
        PopupSlots.FirstFree(Array.Empty<int>()).ShouldBe(0);
    }
}
