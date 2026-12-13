using FlatRedBall2.Rendering;
using Shouldly;
using Solitaire.Board;
using Xunit;

namespace Solitaire.Tests;

public class BoardLayoutTests
{
    [Fact]
    public void Fit_PhonePortrait_PinsPortraitBoardWidth()
    {
        // 9:16 phone: width is the tight axis, so the seven columns span the full width.
        var fit = BoardLayout.Fit(aspectRatio: 9f / 16f);

        fit.IsPortrait.ShouldBeTrue();
        fit.DominantAxis.ShouldBe(DominantAxis.Width);
        fit.Resolution.ShouldBe(BoardLayout.PortraitBoardWidth);
    }

    [Fact]
    public void Fit_WideLandscape_PinsLandscapeBoardHeight()
    {
        var fit = BoardLayout.Fit(aspectRatio: 16f / 9f);

        fit.IsPortrait.ShouldBeFalse();
        fit.DominantAxis.ShouldBe(DominantAxis.Height);
        fit.Resolution.ShouldBe(BoardLayout.LandscapeBoardHeight);
    }

    [Fact]
    public void Fit_NarrowLandscape_PinsLandscapeBoardWidthSoColumnsStayOnScreen()
    {
        // 700x640 is landscape but narrower than the 800x640 board.
        var fit = BoardLayout.Fit(aspectRatio: 700f / 640f);

        fit.IsPortrait.ShouldBeFalse();
        fit.DominantAxis.ShouldBe(DominantAxis.Width);
        fit.Resolution.ShouldBe(BoardLayout.LandscapeBoardWidth);
    }

    [Fact]
    public void LeftMargin_WiderCanvas_CentersColumns()
    {
        const float canvasWidth = 1000f;
        float contentWidth = 7 * BoardLayout.CardWidth + 6 * BoardLayout.ColumnSpacing(isPortrait: false);

        float left = BoardLayout.LeftMargin(isPortrait: false, canvasWidth);

        left.ShouldBe((canvasWidth - contentWidth) / 2f);
    }
}
