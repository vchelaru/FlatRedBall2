using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class ScreenLayoutTests
{
    [Theory]
    [InlineData(450, 800, false)]
    [InlineData(800, 450, true)]
    [InlineData(1280, 720, true)]
    [InlineData(600, 600, false)]
    public void IsLandscape_OnlyWhenWiderThanTall(int width, int height, bool landscape) =>
        ScreenLayout.IsLandscape(width, height).ShouldBe(landscape);

    [Fact]
    public void Insets_PortraitHasTopAndBottomBands_LandscapeHasTopAndRight()
    {
        var portrait = new HudInsets(0, 165, 0, 215);
        var landscape = new HudInsets(0, 130, 190, 20);

        ScreenLayout.Insets(landscape: false, portrait, landscape).ShouldBe(portrait);
        ScreenLayout.Insets(landscape: true, portrait, landscape).ShouldBe(landscape);
    }

    [Theory]
    // Fitted tiles already readable: open fitted, showing the whole board.
    [InlineData(1.0f, 34f, 1.0f)]
    // Fitted tiles too small: open at the zoom that makes them the start size.
    [InlineData(1.0f, 26f, 2.0f)]
    public void StartZoom_FitWhenReadable_ElseZoomToTheStartSize(float fitZoom, float fitTilePoints, float expected) =>
        ScreenLayout.StartZoom(fitZoom, fitTilePoints, readableTilePoints: 30, startTilePoints: 52).ShouldBe(expected, 0.0001f);
}
