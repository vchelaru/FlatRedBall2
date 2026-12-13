using System;
using FlatRedBall2.Rendering;
using Shouldly;
using Solitaire.Board;
using Xunit;

namespace Solitaire.Tests;

public class BoardLayoutTests
{
    // A window of widthPx x heightPx as the camera sees it under AspectPolicy.Free: the pinned axis
    // is the fit's resolution and the other follows the window's aspect ratio. PxPerUnit converts
    // canvas units to window (CSS) pixels.
    private readonly record struct Window(BoardFit Fit, float CanvasWidth, float CanvasHeight, float PxPerUnit)
    {
        public BoardShape Shape => Fit.Shape;
    }

    private static Window Open(float widthPx, float heightPx)
    {
        var fit = BoardLayout.Fit(widthPx / heightPx);
        return fit.DominantAxis == DominantAxis.Width
            ? new Window(fit, fit.Resolution, fit.Resolution * heightPx / widthPx, widthPx / fit.Resolution)
            : new Window(fit, fit.Resolution * widthPx / heightPx, fit.Resolution, heightPx / fit.Resolution);
    }

    [Theory]
    [InlineData(800, 360)]
    [InlineData(915, 412)]   // Galaxy landscape
    [InlineData(812, 375)]
    public void Fit_PhoneLandscape_UsesSideRail(int w, int h)
    {
        Open(w, h).Shape.ShouldBe(BoardShape.LandscapeRail);
    }

    [Theory]
    [InlineData(800, 640)]   // desktop default window
    [InlineData(1280, 720)]
    public void Fit_DesktopLandscape_UsesTopBar(int w, int h)
    {
        Open(w, h).Shape.ShouldBe(BoardShape.LandscapeTopBar);
    }

    [Theory]
    [InlineData(412, 915)]
    [InlineData(450, 800)]
    public void Fit_TallWindow_UsesPortrait(int w, int h)
    {
        Open(w, h).Shape.ShouldBe(BoardShape.Portrait);
    }

    // No dead band: the layout's required box touches the canvas on its tight axis, so the cards are
    // as big as the window allows.
    [Theory]
    [InlineData(800, 360)]
    [InlineData(915, 412)]
    [InlineData(412, 915)]
    [InlineData(450, 800)]
    [InlineData(800, 640)]
    [InlineData(1280, 720)]
    public void Fit_RequiredBoxFillsTheTightAxis(int w, int h)
    {
        var win = Open(w, h);

        float widthUse = BoardLayout.RequiredWidth(win.Shape) / win.CanvasWidth;
        float heightUse = BoardLayout.RequiredHeight(win.Shape) / win.CanvasHeight;

        Math.Max(widthUse, heightUse).ShouldBe(1f, 0.001f);
        widthUse.ShouldBeLessThanOrEqualTo(1.001f);
        heightUse.ShouldBeLessThanOrEqualTo(1.001f);
    }

    [Theory]
    [InlineData(800, 360)]
    [InlineData(915, 412)]
    public void PhoneLandscape_CardsUseMostOfTheHeight(int w, int h)
    {
        var win = Open(w, h);

        // The 640-unit board used to make cards 17.5% of the height; the top row plus a dealt
        // tableau column should now be most of the screen.
        (BoardLayout.CardHeight * win.PxPerUnit / h).ShouldBeGreaterThanOrEqualTo(0.25f);
        (BoardLayout.SlotTop(win.Shape) * win.PxPerUnit).ShouldBeLessThanOrEqualTo(24f);
    }

    [Theory]
    [InlineData(800, 360)]
    [InlineData(915, 412)]
    public void PhoneLandscape_WorstCaseColumnStillFitsAndFansReadably(int w, int h)
    {
        var win = Open(w, h);
        float room = BoardLayout.TableauBottom(win.Shape, win.CanvasHeight) - BoardLayout.TableauTop(win.Shape);

        // 6 face-down + 13 face-up, the longest column Klondike allows.
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 13, room);

        (BoardLayout.CardHeight + 6 * fan.FaceDown + 12 * fan.FaceUp).ShouldBeLessThanOrEqualTo(room + 0.01f);
        (fan.FaceUp * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(8f);
    }

    [Fact]
    public void DesktopDefaultWindow_CardsDoNotShrink()
    {
        var win = Open(800, 640);

        (BoardLayout.CardWidth * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(80f);
    }

    [Theory]
    [InlineData(800, 360)]
    [InlineData(915, 412)]
    [InlineData(812, 375)]
    public void Hud_PhoneLandscape_RoundTouchButtonsEitherSideOfBoardClearOfNotch(int w, int h)
    {
        var win = Open(w, h);
        var hud = BoardLayout.Hud(win.Shape, win.CanvasWidth);

        hud.ShowsCaption.ShouldBeFalse();
        hud.Width.ShouldBe(hud.Height);
        (hud.Height * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
        (hud.SlotLeft(0) + hud.Width).ShouldBeLessThan(BoardLayout.LeftMargin(win.Shape, win.CanvasWidth));
        hud.SlotLeft(1).ShouldBeGreaterThan(BoardLayout.BoardRight(win.Shape, win.CanvasWidth));
        hud.Top.ShouldBe(BoardLayout.SlotTop(win.Shape));
        // Clear of a 47 CSS px notch on either side.
        (hud.SlotLeft(0) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
        ((win.CanvasWidth - hud.SlotLeft(1) - hud.Width) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
    }

    [Fact]
    public void PhoneLandscape_BoardCenteredBetweenSymmetricRails()
    {
        var win = Open(915, 412);
        var hud = BoardLayout.Hud(win.Shape, win.CanvasWidth);

        float boardLeft = BoardLayout.LeftMargin(win.Shape, win.CanvasWidth);
        (win.CanvasWidth - BoardLayout.BoardRight(win.Shape, win.CanvasWidth)).ShouldBe(boardLeft, 0.01f);
        (win.CanvasWidth - hud.SlotLeft(1) - hud.Width).ShouldBe(hud.SlotLeft(0), 0.01f);
    }

    [Theory]
    [InlineData(800, 640)]
    [InlineData(1280, 720)]
    public void Hud_DesktopLandscape_CompactRowRightAlignedToBoardAboveCards(int w, int h)
    {
        var win = Open(w, h);
        var hud = BoardLayout.Hud(win.Shape, win.CanvasWidth);

        hud.ShowsCaption.ShouldBeTrue();
        (hud.SlotLeft(0) + hud.Width).ShouldBe(BoardLayout.BoardRight(win.Shape, win.CanvasWidth), 0.01f);
        hud.Top.ShouldBeGreaterThan(0f);
        (hud.Top + hud.Height).ShouldBeLessThan(BoardLayout.SlotTop(win.Shape));
    }

    [Fact]
    public void LeftMargin_TopBar_CentersColumns()
    {
        var win = Open(1280, 720);
        float boardWidth = BoardLayout.BoardRight(win.Shape, win.CanvasWidth) - BoardLayout.LeftMargin(win.Shape, win.CanvasWidth);

        BoardLayout.LeftMargin(win.Shape, win.CanvasWidth).ShouldBe((win.CanvasWidth - boardWidth) / 2f, 0.01f);
    }

    // A phone at 375 CSS px wide shows the portrait board width, so one canvas unit is
    // 375/PortraitBoardWidth CSS px.
    private const float PhonePortraitCssPerUnit = 375f / BoardLayout.PortraitBoardWidth;

    [Fact]
    public void Portrait_PhoneBoardSpansTheWidth()
    {
        var win = Open(412, 915);

        win.CanvasWidth.ShouldBe(BoardLayout.PortraitBoardWidth);
        (BoardLayout.BoardRight(win.Shape, win.CanvasWidth) - BoardLayout.LeftMargin(win.Shape, win.CanvasWidth))
            .ShouldBe(BoardLayout.PortraitBoardWidth - 2 * BoardLayout.LeftMargin(win.Shape, win.CanvasWidth), 0.01f);
    }

    // Rounded screen corners and edge-swipe gestures clip cards hugging the edge.
    [Fact]
    public void Portrait_SideMarginClearsRoundedCornersAndExceedsColumnGap()
    {
        var win = Open(412, 915);
        float margin = BoardLayout.LeftMargin(win.Shape, win.CanvasWidth);

        margin.ShouldBeGreaterThan(BoardLayout.ColumnSpacing(win.Shape));
        (margin * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(12f);
    }

    [Fact]
    public void Hud_Portrait_ButtonsAreTouchSizedOnA375PxPhone()
    {
        var hud = BoardLayout.Hud(BoardShape.Portrait, canvasWidth: BoardLayout.PortraitBoardWidth);

        (hud.Height * PhonePortraitCssPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
    }

    [Theory]
    [InlineData(BoardLayout.PortraitBoardWidth)]  // phone: width pinned
    [InlineData(822f)]  // squat portrait window: height pinned, felt on both sides of the board
    public void Hud_Portrait_RowSpansExactlyTheBoardWidth(float canvasWidth)
    {
        var hud = BoardLayout.Hud(BoardShape.Portrait, canvasWidth);

        hud.ShowsCaption.ShouldBeTrue();
        (hud.SlotLeft(0) + hud.Width).ShouldBe(BoardLayout.BoardRight(BoardShape.Portrait, canvasWidth), 0.01f);
        hud.SlotLeft(1).ShouldBe(BoardLayout.ColumnLeft(BoardShape.Portrait, canvasWidth, 0), 0.01f);
    }

    [Fact]
    public void Hud_Portrait_RowSitsBelowSafeTopAndAboveTheBoard()
    {
        var hud = BoardLayout.Hud(BoardShape.Portrait, canvasWidth: BoardLayout.PortraitBoardWidth);

        hud.Top.ShouldBeGreaterThanOrEqualTo(BoardLayout.PortraitSafeTop);
        (hud.Top + hud.Height).ShouldBeLessThan(BoardLayout.SlotTop(BoardShape.Portrait));
    }

    [Fact]
    public void PortraitSafeTop_ClearsAPhoneStatusBar()
    {
        // iPhone Dynamic Island top inset is 59 CSS px.
        (BoardLayout.PortraitSafeTop * PhonePortraitCssPerUnit).ShouldBeGreaterThanOrEqualTo(59f);
    }

    [Fact]
    public void FanSpacing_ShortColumn_UsesNaturalOffsets()
    {
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 1, room: BoardLayout.MinTableauRoom);

        fan.FaceDown.ShouldBe(BoardLayout.FaceDownOffset);
        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
    }

    [Theory]
    [InlineData(6, 13)]  // worst case
    [InlineData(0, 13)]
    [InlineData(4, 8)]
    public void FanSpacing_LongColumn_CompressesToFitTheRoom(int faceDown, int faceUp)
    {
        float room = BoardLayout.MinTableauRoom;
        var fan = BoardLayout.FanSpacing(faceDown, faceUp, room);

        float height = BoardLayout.CardHeight + faceDown * fan.FaceDown + (faceUp - 1) * fan.FaceUp;
        height.ShouldBe(room, 0.01f);
        fan.FaceUp.ShouldBeGreaterThanOrEqualTo(fan.FaceDown);
    }

    [Fact]
    public void FanSpacing_FaceDownCompressesBeforeFaceUp()
    {
        // Natural: 112 + 6*12 + 5*30 = 334. Squeezing face-down cards to the minimum saves 48.
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 6, room: 300f);

        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
        fan.FaceDown.ShouldBeLessThan(BoardLayout.FaceDownOffset);
    }
}
