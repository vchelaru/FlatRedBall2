using IGB4.Visuals;
using Microsoft.Xna.Framework;
using Shouldly;

namespace IGB4.Tests.Visuals;

public class BallAtlasLayoutTests
{
    [Fact]
    public void Cell_ThirdCellAtMaxSize_SitsInARowAfterTheFirstTwo()
    {
        var layout = new BallAtlasLayout(cellCount: 6, maxBallPixels: 120, padPixels: 4);

        layout.Cell(2).ShouldBe(new Rectangle(256, 0, 128, 128));
    }

    [Fact]
    public void AtlasSize_SixCellsOf128_RoundsWidthUpToPowerOfTwo()
    {
        var layout = new BallAtlasLayout(cellCount: 6, maxBallPixels: 120, padPixels: 4);

        layout.AtlasWidth.ShouldBe(1024);
        layout.AtlasHeight.ShouldBe(128);
    }

    [Fact]
    public void SetBallPixels_SmallerBall_ShrinksCellButKeepsItsSlot()
    {
        var layout = new BallAtlasLayout(cellCount: 6, maxBallPixels: 120, padPixels: 4);

        layout.SetBallPixels(37.4f);

        // Rounded to 37 px plus 4 px of padding each side; the slot stride stays 128.
        layout.BallPixels.ShouldBe(37);
        layout.Cell(1).ShouldBe(new Rectangle(128, 0, 45, 45));
    }

    [Fact]
    public void SetBallPixels_BeyondMax_ClampsToMax()
    {
        var layout = new BallAtlasLayout(cellCount: 6, maxBallPixels: 120, padPixels: 4);

        layout.SetBallPixels(500f);

        layout.BallPixels.ShouldBe(120);
    }

    [Fact]
    public void SpriteSize_BallDiameter_GrowsByThePadding()
    {
        // The cell is 128 px but the ball fills only 120 of them, so the sprite is drawn larger
        // than the ball by the same ratio for the ball itself to come out at the requested size.
        var layout = new BallAtlasLayout(cellCount: 6, maxBallPixels: 120, padPixels: 4);

        layout.SpriteSize(diameter: 30f).ShouldBe(32f, tolerance: 0.001f);
    }
}
