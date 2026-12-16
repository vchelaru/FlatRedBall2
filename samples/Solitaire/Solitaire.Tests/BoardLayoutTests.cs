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
        public BoardGeometry Arrange() => BoardLayout.Arrange(Shape, CanvasWidth, CanvasHeight);
    }

    private static Window Open(float widthPx, float heightPx)
    {
        var fit = BoardLayout.Fit(widthPx / heightPx);
        return fit.DominantAxis == DominantAxis.Width
            ? new Window(fit, fit.Resolution, fit.Resolution * heightPx / widthPx, widthPx / fit.Resolution)
            : new Window(fit, fit.Resolution * widthPx / heightPx, fit.Resolution, heightPx / fit.Resolution);
    }

    // The corner rank reaches 32.4 units below a card's top edge (measured from a render).
    private const float CornerIndexDepth = 32.4f;

    [Theory]
    [InlineData(800, 370)]   // 19.5:9 phone
    [InlineData(800, 360)]
    [InlineData(915, 412)]   // Galaxy landscape
    [InlineData(844, 340)]   // iPhone Safari landscape with toolbars
    public void Fit_WideLandscape_FlanksTheTableau(int w, int h)
    {
        Open(w, h).Shape.ShouldBe(BoardShape.LandscapeSides);
    }

    // Flanking columns cost two card widths, so on a 16:9 or squarer window a card row above the
    // tableau gives bigger cards.
    [Theory]
    [InlineData(800, 450)]
    [InlineData(800, 640)]   // desktop default window
    [InlineData(1280, 720)]
    public void Fit_SquarishLandscape_UsesTopBar(int w, int h)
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
    [InlineData(800, 370)]
    [InlineData(844, 340)]
    [InlineData(412, 915)]
    [InlineData(800, 450)]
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

    // Before the flanking layout, an 800x370 phone showed cards 66 px wide.
    [Theory]
    [InlineData(800, 370, 71f)]
    [InlineData(800, 360, 71f)]
    [InlineData(844, 340, 67f)]   // was 65 px
    public void Fit_PhoneLandscape_CardsBiggerThanTheOldRail(int w, int h, float minCardWidthPx)
    {
        var win = Open(w, h);

        (BoardLayout.CardWidth * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(minCardWidthPx);
    }

    [Theory]
    [InlineData(800, 370)]
    [InlineData(844, 340)]
    public void Arrange_Sides_StockWasteLeftAndFoundationsRightOfAFullHeightTableau(int w, int h)
    {
        var board = Open(w, h).Arrange();

        (board.Stock.X + BoardLayout.CardWidth).ShouldBeLessThan(board.ColumnLeft(0));
        board.Waste.X.ShouldBe(board.Stock.X);
        board.Waste.Y.ShouldBeGreaterThan(board.Stock.Y + BoardLayout.CardHeight);
        foreach (var foundation in board.Foundations)
            foundation.X.ShouldBeGreaterThan(board.TableauRight);
        board.TableauTop.ShouldBe(board.Stock.Y);
        board.WasteFanStep.X.ShouldBe(0f);
    }

    [Theory]
    [InlineData(800, 370)]
    [InlineData(844, 340)]
    public void Arrange_Sides_EverythingFitsWithReadableFoundationsAndWaste(int w, int h)
    {
        var win = Open(w, h);
        var board = win.Arrange();

        // The waste fans down: its third card's bottom stays above the bottom margin.
        (board.Waste.Y + 2 * board.WasteFanStep.Y + BoardLayout.CardHeight).ShouldBeLessThanOrEqualTo(board.TableauBottom);
        board.WasteFanStep.Y.ShouldBeGreaterThanOrEqualTo(CornerIndexDepth);
        // Foundations overlap down the column, each showing at least its corner rank.
        for (int i = 0; i < 3; i++)
        {
            board.FoundationVisibleHeight(i).ShouldBe(board.Foundations[i + 1].Y - board.Foundations[i].Y, 0.01f);
            board.FoundationVisibleHeight(i).ShouldBeGreaterThanOrEqualTo(CornerIndexDepth);
        }
        board.FoundationVisibleHeight(3).ShouldBe(BoardLayout.CardHeight);
        // HUD buttons sit below the last foundation, inside the canvas, touch sized.
        var hud = board.Hud;
        hud.ShowsCaption.ShouldBeFalse();
        hud.SlotTop(1).ShouldBeGreaterThanOrEqualTo(board.Foundations[3].Y + BoardLayout.CardHeight);
        hud.SlotTop(0).ShouldBeGreaterThanOrEqualTo(hud.SlotTop(1) + hud.Height);
        (hud.SlotTop(0) + hud.Height).ShouldBeLessThanOrEqualTo(board.TableauBottom);
        hud.SlotLeft(0).ShouldBeGreaterThanOrEqualTo(board.Foundations[0].X);
        (hud.SlotLeft(0) + hud.Width).ShouldBeLessThanOrEqualTo(board.Foundations[0].X + BoardLayout.CardWidth);
        (hud.Height * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
    }

    [Theory]
    [InlineData(800, 370)]
    [InlineData(915, 412)]
    [InlineData(844, 340)]
    public void Arrange_Sides_ClearOfANotchOnEitherSide(int w, int h)
    {
        var win = Open(w, h);
        var board = win.Arrange();

        // A 47 CSS px notch, whichever way the phone is turned.
        (board.Stock.X * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
        ((win.CanvasWidth - board.Foundations[0].X - BoardLayout.CardWidth) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
    }

    // Card size comes from the window alone (Fit takes no column data), so a growing column has to
    // fit by compressing its fan.
    [Theory]
    [InlineData(800, 370)]
    [InlineData(844, 340)]
    [InlineData(800, 450)]
    [InlineData(450, 800)]
    [InlineData(800, 640)]
    public void FanSpacing_WorstCaseColumn_FitsAboveTheBottomMargin(int w, int h)
    {
        var board = Open(w, h).Arrange();

        // 6 face-down + 13 face-up, the tallest column Klondike allows.
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 13, board.TableauRoom);

        (BoardLayout.CardHeight + 6 * fan.FaceDown + 12 * fan.FaceUp).ShouldBeLessThanOrEqualTo(board.TableauRoom + 0.01f);
        fan.FaceUp.ShouldBeGreaterThan(0f);
    }

    [Fact]
    public void FanSpacing_ShortColumn_UsesNaturalOffsets()
    {
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 1, room: 240f);

        fan.FaceDown.ShouldBe(BoardLayout.FaceDownOffset);
        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
    }

    [Fact]
    public void FanSpacing_FaceDownSqueezesFirst()
    {
        // Natural: 112 + 6*12 + 5*34 = 354.
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 6, room: 320f);

        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
        fan.FaceDown.ShouldBe((320f - 112f - 5 * 34f) / 6f, 0.01f);
    }

    [Fact]
    public void FanSpacing_FaceDownAtMinimum_FaceUpCompressesToFillTheRoom()
    {
        // At the face-down minimum: 112 + 6*4 = 136, leaving 104 for 12 face-up steps.
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 13, room: 240f);

        fan.FaceDown.ShouldBe(BoardLayout.MinFaceDownOffset);
        fan.FaceUp.ShouldBe(104f / 12f, 0.01f);
    }

    [Fact]
    public void Hud_DesktopLandscape_CompactRowRightAlignedToBoardAboveCards()
    {
        var win = Open(800, 640);
        var board = win.Arrange();

        board.Hud.ShowsCaption.ShouldBeTrue();
        (board.Hud.SlotLeft(0) + board.Hud.Width).ShouldBe(board.TableauRight, 0.01f);
        board.Hud.SlotTop(0).ShouldBeGreaterThan(0f);
        (board.Hud.SlotTop(0) + board.Hud.Height).ShouldBeLessThan(board.Stock.Y);
    }

    [Fact]
    public void Arrange_TopBar_CentersColumnsAndPutsTheCardRowAboveTheTableau()
    {
        var win = Open(800, 640);
        var board = win.Arrange();

        board.ColumnLeft(0).ShouldBe(win.CanvasWidth - board.TableauRight, 0.01f);
        board.Stock.X.ShouldBe(board.ColumnLeft(0));
        board.Foundations[0].X.ShouldBe(board.ColumnLeft(3));
        board.FoundationVisibleHeight(0).ShouldBe(BoardLayout.CardHeight);
        board.TableauTop.ShouldBeGreaterThan(board.Stock.Y + BoardLayout.CardHeight);
    }

    // A phone at 375 CSS px wide shows the portrait board width, so one canvas unit is
    // 375/PortraitBoardWidth CSS px.
    private const float PhonePortraitCssPerUnit = 375f / BoardLayout.PortraitBoardWidth;

    [Fact]
    public void Portrait_PhoneBoardSpansTheWidth()
    {
        var win = Open(412, 915);

        win.CanvasWidth.ShouldBe(BoardLayout.PortraitBoardWidth);
    }

    // Rounded screen corners and edge-swipe gestures clip cards hugging the edge.
    [Fact]
    public void Portrait_SideMarginClearsRoundedCornersAndExceedsColumnGap()
    {
        var win = Open(412, 915);
        var board = win.Arrange();

        board.ColumnLeft(0).ShouldBeGreaterThan(board.ColumnSpacing);
        (board.ColumnLeft(0) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(12f);
    }

    [Theory]
    [InlineData(BoardLayout.PortraitBoardWidth)]  // phone: width pinned
    [InlineData(822f)]  // squat portrait window: height pinned, felt on both sides of the board
    public void Hud_Portrait_TouchRowSpansExactlyTheBoardWidth(float canvasWidth)
    {
        var board = BoardLayout.Arrange(BoardShape.Portrait, canvasWidth, canvasHeight: 1000f);

        board.Hud.ShowsCaption.ShouldBeTrue();
        (board.Hud.SlotLeft(0) + board.Hud.Width).ShouldBe(board.TableauRight, 0.01f);
        board.Hud.SlotLeft(1).ShouldBe(board.ColumnLeft(0), 0.01f);
        (board.Hud.Height * PhonePortraitCssPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
    }

    [Fact]
    public void Hud_Portrait_RowSitsBelowSafeTopAndAboveTheBoard()
    {
        var board = BoardLayout.Arrange(BoardShape.Portrait, BoardLayout.PortraitBoardWidth, canvasHeight: 1000f);

        board.Hud.SlotTop(0).ShouldBeGreaterThanOrEqualTo(BoardLayout.PortraitSafeTop);
        (board.Hud.SlotTop(0) + board.Hud.Height).ShouldBeLessThan(board.Stock.Y);
    }

    [Fact]
    public void PortraitSafeTop_ClearsAPhoneStatusBar()
    {
        // iPhone Dynamic Island top inset is 59 CSS px.
        (BoardLayout.PortraitSafeTop * PhonePortraitCssPerUnit).ShouldBeGreaterThanOrEqualTo(59f);
    }
}
