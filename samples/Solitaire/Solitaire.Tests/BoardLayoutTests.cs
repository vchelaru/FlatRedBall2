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

    // tableauRoom defaults to the shape's base room. The shape depends only on the aspect ratio.
    private static Window Open(float widthPx, float heightPx, float? tableauRoom = null)
    {
        var shape = BoardLayout.Fit(widthPx / heightPx, 0f).Shape;
        var fit = BoardLayout.Fit(widthPx / heightPx, tableauRoom ?? BoardLayout.BaseTableauRoom(shape));
        return fit.DominantAxis == DominantAxis.Width
            ? new Window(fit, fit.Resolution, fit.Resolution * heightPx / widthPx, widthPx / fit.Resolution)
            : new Window(fit, fit.Resolution * widthPx / heightPx, fit.Resolution, heightPx / fit.Resolution);
    }

    [Theory]
    [InlineData(800, 370)]   // 19.5:9 phone
    [InlineData(800, 360)]
    [InlineData(915, 412)]   // Galaxy landscape
    [InlineData(844, 340)]   // iPhone Safari landscape with toolbars
    public void Fit_WideLandscape_UsesSideGutter(int w, int h)
    {
        Open(w, h).Shape.ShouldBe(BoardShape.LandscapeGutter);
    }

    [Theory]
    [InlineData(800, 450)]   // 16:9: a gutter costs more width than a button row costs height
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
        float heightUse = BoardLayout.RequiredHeight(win.Shape, BoardLayout.BaseTableauRoom(win.Shape)) / win.CanvasHeight;

        Math.Max(widthUse, heightUse).ShouldBe(1f, 0.001f);
        widthUse.ShouldBeLessThanOrEqualTo(1.001f);
        heightUse.ShouldBeLessThanOrEqualTo(1.001f);
    }

    // The corner rank reaches 32.4 units below a card's top edge at FontSize 26 (measured from a
    // render), drawn from Y 4, so its depth scales with the font size.
    private static float CornerIndexDepth(int fontSize) => 4f + (32.4f - 4f) * fontSize / 26f;

    [Theory]
    [InlineData(800, 360)]
    [InlineData(915, 412)]
    [InlineData(1254, 569)]
    [InlineData(412, 915)]
    [InlineData(450, 800)]
    [InlineData(390, 844)]
    [InlineData(600, 700)]   // squat portrait window: height-bound
    [InlineData(800, 640)]
    [InlineData(1280, 720)]
    public void WorstCaseColumn_ShrinksTheBoardSoItFitsWithEveryFaceUpRankReadable(int w, int h)
    {
        // 6 face-down + 13 face-up, the tallest column Klondike allows.
        var shape = Open(w, h).Shape;
        float needed = BoardLayout.TableauRoomFor(shape, new[] { (6, 13) });
        var win = Open(w, h, needed);
        float room = BoardLayout.TableauBottom(win.Shape, win.CanvasHeight) - BoardLayout.TableauTop(win.Shape);
        float faceUp = BoardLayout.FaceUpSpacing(win.Shape, win.CanvasHeight);

        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 13, room, faceUp);

        (BoardLayout.CardHeight + 6 * fan.FaceDown + 12 * fan.FaceUp).ShouldBeLessThanOrEqualTo(room + 0.01f);
        fan.FaceUp.ShouldBeGreaterThanOrEqualTo(CornerIndexDepth(BoardLayout.Face(win.Shape).RankFontSize));
    }

    // Portrait is width-bound: 7 columns set the card width and a phone has height to spare.
    [Theory]
    [InlineData(450, 800, 57.5f)]   // was 55.6 px
    [InlineData(412, 915, 52.8f)]   // was 50.9 px
    [InlineData(390, 844, 49.9f)]   // was 48.1 px
    public void PhonePortrait_TighterColumnGap_WidensCards(int w, int h, float minCardWidthPx)
    {
        var win = Open(w, h);

        (BoardLayout.CardWidth * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(minCardWidthPx);
    }

    // The spare portrait height goes into the face-up strip, the tap target of every fanned card.
    [Theory]
    [InlineData(450, 800, 36f)]   // was 23.6 px
    [InlineData(412, 915, 33f)]   // was 21.6 px
    [InlineData(390, 844, 31f)]   // was 20.5 px
    public void FaceUpSpacing_PhonePortrait_UsesSpareHeightForTallerStrips(int w, int h, float minStripPx)
    {
        var win = Open(w, h);

        (BoardLayout.FaceUpSpacing(win.Shape, win.CanvasHeight) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(minStripPx);
    }

    // The suit PNGs are padded: at SuitIcon size 20 the visible glyph is 36 units tall (measured
    // from a render), centered on the card plus the face's Y offset. A strip that shows a sliver of
    // it reads as clutter, and the glyph must clear the bottom corner rank on a full card.
    private static float SuitGlyphTop(CardFace face) => BoardLayout.CardHeight / 2f + face.SuitIconY - 0.9f * face.SuitIconSize;
    private static float SuitGlyphBottom(CardFace face) => BoardLayout.CardHeight / 2f + face.SuitIconY + 0.9f * face.SuitIconSize;

    [Theory]
    [InlineData(450, 800)]
    [InlineData(412, 915)]
    [InlineData(300, 1000)]
    public void FaceUpSpacing_Portrait_StripStaysAboveTheSuitIcon(int w, int h)
    {
        var win = Open(w, h);
        var face = BoardLayout.Face(win.Shape);

        BoardLayout.FaceUpSpacing(win.Shape, win.CanvasHeight).ShouldBeLessThanOrEqualTo(SuitGlyphTop(face));
        SuitGlyphBottom(face).ShouldBeLessThanOrEqualTo(BoardLayout.CardHeight - CornerIndexDepth(face.RankFontSize));
    }

    // At 9:16 the tallest column fits at the taller strip without shrinking the cards.
    [Fact]
    public void WorstCaseColumn_Portrait916_KeepsTheCardSize()
    {
        float needed = BoardLayout.TableauRoomFor(BoardShape.Portrait, new[] { (6, 13) });

        Open(450, 800, needed).PxPerUnit.ShouldBe(Open(450, 800).PxPerUnit, 0.0001f);
    }

    [Fact]
    public void Face_Portrait_HasABiggerRankThanLandscape()
    {
        BoardLayout.Face(BoardShape.Portrait).RankFontSize.ShouldBeGreaterThan(BoardLayout.Face(BoardShape.LandscapeGutter).RankFontSize);
    }

    [Theory]
    [InlineData(BoardShape.LandscapeGutter)]
    [InlineData(BoardShape.LandscapeTopBar)]
    public void FaceUpSpacingAndFace_Landscape_AreUnchanged(BoardShape shape)
    {
        BoardLayout.FaceUpSpacing(shape, canvasHeight: 900f).ShouldBe(34f);
        BoardLayout.Face(shape).ShouldBe(new CardFace(RankFontSize: 26, SuitIconSize: 20f, SuitIconY: 0f));
    }

    // Each card's hit box is exactly its width, so a gap between columns means a tap lands on one
    // column only.
    [Theory]
    [InlineData(450, 800)]
    [InlineData(390, 844)]
    public void ColumnLeft_Portrait_NeighborColumnsDoNotOverlap(int w, int h)
    {
        var win = Open(w, h);

        for (int column = 0; column < 6; column++)
        {
            float gap = BoardLayout.ColumnLeft(win.Shape, win.CanvasWidth, column + 1)
                - (BoardLayout.ColumnLeft(win.Shape, win.CanvasWidth, column) + BoardLayout.CardWidth);
            (gap * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(2f);
        }
    }

    [Fact]
    public void TableauRoomFor_FreshDeal_IsTheBaseRoom()
    {
        var dealt = new[] { (0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1) };

        BoardLayout.TableauRoomFor(BoardShape.LandscapeTopBar, dealt).ShouldBe(BoardLayout.BaseTableauRoom(BoardShape.LandscapeTopBar));
    }

    // The base room is the tallest dealt column (6 face-down) with two more face-up cards on it, so
    // the first moves never shrink the board.
    [Fact]
    public void TableauRoomFor_TwoCardsOnTheTallestDealtColumn_IsTheBaseRoom()
    {
        var shape = BoardShape.LandscapeTopBar;
        BoardLayout.TableauRoomFor(shape, new[] { (6, 3) }).ShouldBe(BoardLayout.BaseTableauRoom(shape));
        BoardLayout.TableauRoomFor(shape, new[] { (6, 4) }).ShouldBeGreaterThan(BoardLayout.BaseTableauRoom(shape));
    }

    [Fact]
    public void TableauRoomFor_TallColumn_IsThatColumnAtReadableOffsets()
    {
        var columns = new[] { (0, 1), (6, 13), (2, 4) };

        BoardLayout.TableauRoomFor(BoardShape.LandscapeTopBar, columns).ShouldBe(
            BoardLayout.CardHeight + 6 * BoardLayout.MinFaceDownOffset + 12 * BoardLayout.FaceUpOffset);
    }

    [Fact]
    public void TableauRoomFor_ColumnsShortenAgain_ReturnsToBaseRoom()
    {
        BoardLayout.TableauRoomFor(BoardShape.Portrait, new[] { (2, 3), (0, 3) }).ShouldBe(BoardLayout.BaseTableauRoom(BoardShape.Portrait));
    }

    [Theory]
    [InlineData(800, 370, 82f)]   // was 66 px
    [InlineData(915, 412, 91f)]   // was 76 px
    [InlineData(844, 340, 75f)]   // was 70 px
    [InlineData(800, 450, 89f)]   // was 77 px
    public void PhoneLandscape_NormalBoard_KeepsBigCards(int w, int h, float minCardWidthPx)
    {
        var win = Open(w, h);

        (BoardLayout.CardWidth * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(minCardWidthPx);
    }

    [Fact]
    public void PhoneLandscape_TallColumn_ShrinksCardsOnlyAsMuchAsNeeded()
    {
        float big = Open(915, 412).PxPerUnit;
        float mid = Open(915, 412, BoardLayout.TableauRoomFor(BoardShape.LandscapeGutter, new[] { (3, 8) })).PxPerUnit;
        float worst = Open(915, 412, BoardLayout.TableauRoomFor(BoardShape.LandscapeGutter, new[] { (6, 13) })).PxPerUnit;

        mid.ShouldBeLessThan(big);
        worst.ShouldBeLessThan(mid);
    }

    [Theory]
    [InlineData(800, 370)]
    [InlineData(915, 412)]
    [InlineData(844, 340)]
    public void Hud_PhoneLandscape_RoundButtonsInOneSideGutterTakeNoHeight(int w, int h)
    {
        var win = Open(w, h);
        var hud = BoardLayout.Hud(win.Shape, win.CanvasWidth);
        float boardRight = BoardLayout.BoardRight(win.Shape, win.CanvasWidth);

        hud.ShowsCaption.ShouldBeFalse();
        hud.Width.ShouldBe(hud.Height);
        (hud.Height * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(44f);
        // Both buttons stack right of the board, the first level with the card row.
        hud.SlotLeft(0).ShouldBeGreaterThan(boardRight);
        hud.SlotLeft(1).ShouldBe(hud.SlotLeft(0));
        hud.SlotTop(0).ShouldBe(BoardLayout.SlotTop(win.Shape));
        hud.SlotTop(1).ShouldBeGreaterThan(hud.SlotTop(0) + hud.Height);
        (hud.SlotLeft(0) + hud.Width).ShouldBeLessThan(win.CanvasWidth);
        // Cards clear a 47 CSS px notch on either side.
        (BoardLayout.LeftMargin(win.Shape, win.CanvasWidth) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
        ((win.CanvasWidth - boardRight) * win.PxPerUnit).ShouldBeGreaterThanOrEqualTo(47f);
    }

    [Theory]
    [InlineData(800, 640)]
    public void Hud_DesktopLandscape_CompactRowRightAlignedToBoardAboveCards(int w, int h)
    {
        var win = Open(w, h);
        var hud = BoardLayout.Hud(win.Shape, win.CanvasWidth);

        hud.ShowsCaption.ShouldBeTrue();
        (hud.SlotLeft(0) + hud.Width).ShouldBe(BoardLayout.BoardRight(win.Shape, win.CanvasWidth), 0.01f);
        hud.SlotTop(0).ShouldBeGreaterThan(0f);
        (hud.SlotTop(0) + hud.Height).ShouldBeLessThan(BoardLayout.SlotTop(win.Shape));
    }

    [Fact]
    public void LeftMargin_TopBar_CentersColumns()
    {
        var win = Open(800, 640);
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
    [Theory]
    [InlineData(412, 915)]
    [InlineData(390, 844)]
    public void Portrait_SideMarginClearsRoundedCornersAndExceedsColumnGap(int w, int h)
    {
        var win = Open(w, h);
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

        hud.SlotTop(0).ShouldBeGreaterThanOrEqualTo(BoardLayout.PortraitSafeTop);
        (hud.SlotTop(0) + hud.Height).ShouldBeLessThan(BoardLayout.SlotTop(BoardShape.Portrait));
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
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 1,
            room: BoardLayout.BaseTableauRoom(BoardShape.LandscapeTopBar), BoardLayout.FaceUpOffset);

        fan.FaceDown.ShouldBe(BoardLayout.FaceDownOffset);
        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
    }

    [Fact]
    public void FanSpacing_WorstCaseColumn_FillsItsOwnRoomExactly()
    {
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 13,
            room: BoardLayout.TableauRoomFor(BoardShape.LandscapeTopBar, new[] { (6, 13) }), BoardLayout.FaceUpOffset);

        fan.FaceDown.ShouldBe(BoardLayout.MinFaceDownOffset, 0.01f);
        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
    }

    [Fact]
    public void FanSpacing_OnlyFaceDownCardsCompress()
    {
        // Natural: 112 + 6*12 + 5*34 = 354.
        var fan = BoardLayout.FanSpacing(faceDownCount: 6, faceUpCount: 6, room: 320f, BoardLayout.FaceUpOffset);

        fan.FaceUp.ShouldBe(BoardLayout.FaceUpOffset);
        fan.FaceDown.ShouldBe((320f - 112f - 5 * 34f) / 6f, 0.01f);
    }
}
