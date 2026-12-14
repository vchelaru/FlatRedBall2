using Mahjong.Entities;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileOutlineEventsTests
{
    // Gum gives the cursor to the deepest element with HasEvents, and containers have it on by default, so a
    // visible outline would become the element under the cursor and read as a HUD control over the board.
    [Fact]
    public void Outline_TakesNoCursorEvents()
    {
        var tile = new Tile();

        tile.OutlineRoot.HasEvents.ShouldBeFalse();
    }
}
