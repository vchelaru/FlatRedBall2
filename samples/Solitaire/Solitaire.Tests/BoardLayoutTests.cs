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

    // A phone at 375 CSS px wide shows the 624-unit portrait board, so one canvas unit is
    // 375/624 CSS px; the web canvas buffer is sized in CSS px.
    private const float PhonePortraitCssPerUnit = 375f / BoardLayout.PortraitBoardWidth;

    [Fact]
    public void Hud_Portrait_ButtonsAreTouchSizedOnA375PxPhone()
    {
        var hud = BoardLayout.Hud(isPortrait: true, canvasWidth: BoardLayout.PortraitBoardWidth);

        hud.ShouldNotBeNull();
        (hud.Value.Height * PhonePortraitCssPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
    }

    [Fact]
    public void Hud_Portrait_RowSitsBelowSafeTopAndAboveTheBoard()
    {
        var hud = BoardLayout.Hud(isPortrait: true, canvasWidth: BoardLayout.PortraitBoardWidth)!.Value;

        hud.IsStacked.ShouldBeFalse();
        hud.Top.ShouldBeGreaterThanOrEqualTo(BoardLayout.PortraitSafeTop);
        (hud.Top + hud.Height).ShouldBeLessThan(BoardLayout.SlotTop(isPortrait: true));
        (hud.Right + 2 * hud.Width + hud.Spacing).ShouldBeLessThanOrEqualTo(BoardLayout.PortraitBoardWidth);
    }

    [Fact]
    public void PortraitSafeTop_ClearsAPhoneStatusBar()
    {
        // iPhone Dynamic Island top inset is 59 CSS px.
        (BoardLayout.PortraitSafeTop * PhonePortraitCssPerUnit).ShouldBeGreaterThanOrEqualTo(59f);
    }

    [Fact]
    public void PortraitBoardHeight_HoldsWorstCaseTableauColumn()
    {
        // 6 face-down + 13 face-up cards fanned down from the tableau top.
        float bottom = BoardLayout.TableauTop(isPortrait: true) + 6 * 12f + 12 * 30f + BoardLayout.CardHeight;

        bottom.ShouldBeLessThanOrEqualTo(BoardLayout.PortraitBoardHeight);
    }

    [Fact]
    public void Hud_PhoneLandscape_StacksTouchButtonsInSideFeltClearOfNotch()
    {
        // 812x375 phone: height pinned at 640, so the canvas is 640 * 812/375 wide.
        float canvasWidth = BoardLayout.LandscapeBoardHeight * 812f / 375f;
        float cssPerUnit = 375f / BoardLayout.LandscapeBoardHeight;

        var hud = BoardLayout.Hud(isPortrait: false, canvasWidth)!.Value;

        hud.IsStacked.ShouldBeTrue();
        (hud.Height * cssPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
        // Clear of a 47 CSS px landscape notch inset.
        (hud.Right * cssPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
        float column6Right = BoardLayout.ColumnLeft(isPortrait: false, canvasWidth, 6) + BoardLayout.CardWidth;
        (canvasWidth - hud.Right - hud.Width).ShouldBeGreaterThan(column6Right);
    }

    [Fact]
    public void Hud_DesktopLandscape_NoSideRoom_ReturnsNullSoAuthoredButtonsStay()
    {
        BoardLayout.Hud(isPortrait: false, canvasWidth: BoardLayout.LandscapeBoardWidth).ShouldBeNull();
    }
}
