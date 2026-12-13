using System;
using FlatRedBall2.Rendering;

namespace Solitaire.Board;

/// <summary>
/// The board arrangements. <see cref="Portrait"/> puts a button row above the board.
/// <see cref="LandscapeRail"/> puts a round icon button in the felt on each side of the board (wide phones).
/// <see cref="LandscapeTopBar"/> puts a compact button row above the board (desktop-shaped windows).
/// </summary>
public enum BoardShape { Portrait, LandscapeRail, LandscapeTopBar }

/// <summary>How the camera should be pinned so the whole board fits the window.</summary>
public readonly record struct BoardFit(BoardShape Shape, DominantAxis DominantAxis, int Resolution)
{
    public bool IsPortrait => Shape == BoardShape.Portrait;
}

/// <summary>Vertical distance between fanned tableau cards, in canvas units.</summary>
public readonly record struct TableauFan(float FaceDown, float FaceUp);

/// <summary>
/// Where the two HUD buttons go, in Gum canvas units from the canvas's top-left corner: slot 0 is
/// Restart, slot 1 Fullscreen. Without <see cref="ShowsCaption"/> they are round icon buttons.
/// </summary>
public readonly record struct HudLayout(float Slot0Left, float Slot1Left, float Top, float Width, float Height,
    int FontSize, bool ShowsCaption)
{
    public float SlotLeft(int slot) => slot == 0 ? Slot0Left : Slot1Left;
}

/// <summary>
/// Board geometry, in Gum canvas units (equal to world units at Zoom 1). Cards are always
/// <see cref="CardWidth"/> x <see cref="CardHeight"/> units; the camera's resolution sets how big
/// they are on screen. Each shape has a required box (<see cref="RequiredWidth"/> x
/// <see cref="RequiredHeight"/>): margins, buttons, the card row and <see cref="MinTableauRoom"/>
/// for the tableau. <see cref="Fit"/> picks the shape whose box gives the biggest cards and pins
/// the tight axis, so the box touches the window on that axis. Extra height becomes tableau room,
/// extra width is split evenly as felt on both sides. The tableau room fits the tallest legal
/// column with every face-up rank readable (<see cref="FanSpacing"/>), so cards shrink to make room.
/// </summary>
/// <remarks>
/// Safe margins are fixed in canvas units, sized so they clear a notch, status bar or gesture bar
/// at phone sizes; they are not read from CSS <c>env(safe-area-inset-*)</c>.
/// </remarks>
public static class BoardLayout
{
    public const float CardWidth = 80f;
    public const float CardHeight = 112f;

    public const float FaceDownOffset = 12f;
    public const float MinFaceDownOffset = 4f;

    /// <summary>
    /// Spacing between fanned face-up cards. Never compressed: the card art's corner rank reaches
    /// 32.4 units below the card's top edge (a Q's tail at FontSize 26, Y 4), so this keeps every
    /// face-up rank fully readable.
    /// </summary>
    public const float FaceUpOffset = 34f;

    /// <summary>
    /// Tableau height every shape guarantees: the tallest column Klondike allows (6 face-down cards
    /// squeezed to <see cref="MinFaceDownOffset"/> under a 13-card face-up run).
    /// </summary>
    public const float MinTableauRoom = CardHeight + 6 * MinFaceDownOffset + 12 * FaceUpOffset;

    // Portrait: 7 cards + 6 gaps of 8 + 20 margin each side, clear of rounded screen corners.
    public const int PortraitBoardWidth = 648;
    private const float PortraitColumnSpacing = 8f;
    private const float PortraitRowGap = 16f;

    /// <summary>Space kept clear at the top in portrait for a notch or status bar: about 60 CSS px on a phone.</summary>
    public const float PortraitSafeTop = 104f;

    // Above the home-indicator / gesture bar: about 34 CSS px on a phone.
    private const float PortraitSafeBottom = 56f;

    /// <summary>Touch button height: 48 CSS px on a 375 px wide phone in portrait.</summary>
    public const float TouchButtonHeight = 80f;

    private const float HudSpacing = 16f;

    private const float LandscapeColumnSpacing = 16f;
    private const float LandscapeRowGap = 20f;
    private const float LandscapeBottomMargin = 28f;

    // Rail: on each side, notch-clear felt, a round touch button, then the board.
    private const float RailSafeSide = 58f;
    private const float RailTop = 20f;
    // Round rail button: about 46 CSS px on an 800x360 phone, where cards are smallest.
    private const float RailButtonSize = 92f;

    // Top bar: thin side felt and a compact button row above the board.
    private const float TopBarSide = 24f;
    private const float TopBarButtonTop = 16f;
    private const float CompactButtonWidth = 140f;
    private const float CompactButtonHeight = 34f;

    private static float BoardWidth(BoardShape shape) => 7 * CardWidth + 6 * ColumnSpacing(shape);

    private static float BottomMargin(BoardShape shape) =>
        shape == BoardShape.Portrait ? PortraitSafeBottom : LandscapeBottomMargin;

    /// <summary>Width of the shape's required box: margins, board and (rail) button column.</summary>
    public static float RequiredWidth(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitBoardWidth,
        BoardShape.LandscapeRail => 2 * (RailSafeSide + RailButtonSize + HudSpacing) + BoardWidth(shape),
        _ => 2 * TopBarSide + BoardWidth(shape),
    };

    /// <summary>Height of the shape's required box: top margin, buttons, card row, tableau room, bottom margin.</summary>
    public static float RequiredHeight(BoardShape shape) =>
        TableauTop(shape) + MinTableauRoom + BottomMargin(shape);

    /// <summary>
    /// Portrait when the window is taller than wide. In landscape, whichever of the rail and top-bar
    /// shapes makes the cards bigger. Then pins the tight axis of that shape's required box.
    /// </summary>
    public static BoardFit Fit(float aspectRatio)
    {
        BoardShape shape;
        if (aspectRatio < 1f)
            shape = BoardShape.Portrait;
        else
            shape = Scale(BoardShape.LandscapeRail, aspectRatio) > Scale(BoardShape.LandscapeTopBar, aspectRatio)
                ? BoardShape.LandscapeRail
                : BoardShape.LandscapeTopBar;

        float width = RequiredWidth(shape);
        float height = RequiredHeight(shape);
        return aspectRatio < width / height
            ? new BoardFit(shape, DominantAxis.Width, (int)MathF.Ceiling(width))
            : new BoardFit(shape, DominantAxis.Height, (int)MathF.Ceiling(height));
    }

    // Window pixels per canvas unit for a window 1 px tall, so only the ratio between shapes matters.
    private static float Scale(BoardShape shape, float aspectRatio) =>
        MathF.Min(aspectRatio / RequiredWidth(shape), 1f / RequiredHeight(shape));

    public static float ColumnSpacing(BoardShape shape) =>
        shape == BoardShape.Portrait ? PortraitColumnSpacing : LandscapeColumnSpacing;

    /// <summary>Gap between the card row's bottom and the tableau's top.</summary>
    public static float RowGap(BoardShape shape) =>
        shape == BoardShape.Portrait ? PortraitRowGap : LandscapeRowGap;

    /// <summary>Top edge of the stock, waste and foundation row.</summary>
    public static float SlotTop(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitSafeTop + TouchButtonHeight + HudSpacing,
        BoardShape.LandscapeRail => RailTop,
        _ => TopBarButtonTop + CompactButtonHeight + TopBarButtonTop,
    };

    public static float TableauTop(BoardShape shape) => SlotTop(shape) + CardHeight + RowGap(shape);

    /// <summary>Lowest a tableau card may reach, above the bottom margin.</summary>
    public static float TableauBottom(BoardShape shape, float canvasHeight) => canvasHeight - BottomMargin(shape);

    /// <summary>Left edge of column 0, centering the board in <paramref name="canvasWidth"/>.</summary>
    public static float LeftMargin(BoardShape shape, float canvasWidth) =>
        (canvasWidth - BoardWidth(shape)) / 2f;

    /// <summary>Left edge of column <paramref name="column"/> (0-6).</summary>
    public static float ColumnLeft(BoardShape shape, float canvasWidth, int column) =>
        LeftMargin(shape, canvasWidth) + column * (CardWidth + ColumnSpacing(shape));

    /// <summary>Right edge of column 6, the board's right edge.</summary>
    public static float BoardRight(BoardShape shape, float canvasWidth) =>
        ColumnLeft(shape, canvasWidth, 6) + CardWidth;

    /// <summary>
    /// The two HUD buttons (slot 0 is Restart, slot 1 Fullscreen). Portrait: a touch-sized row
    /// spanning the board's width, below the safe margin. Rail: round touch-sized icon buttons,
    /// Restart left of the board and Fullscreen right of it, top-aligned with the card row. Top bar:
    /// a compact row above the board, right-aligned to it.
    /// </summary>
    public static HudLayout Hud(BoardShape shape, float canvasWidth)
    {
        float boardRight = BoardRight(shape, canvasWidth);
        switch (shape)
        {
            case BoardShape.Portrait:
            {
                float boardWidth = boardRight - LeftMargin(shape, canvasWidth);
                float width = (boardWidth - HudSpacing) / 2f;
                return new HudLayout(Slot0Left: boardRight - width, Slot1Left: boardRight - 2 * width - HudSpacing,
                    Top: PortraitSafeTop, width, TouchButtonHeight, FontSize: 28, ShowsCaption: true);
            }
            case BoardShape.LandscapeRail:
                return new HudLayout(Slot0Left: LeftMargin(shape, canvasWidth) - HudSpacing - RailButtonSize,
                    Slot1Left: boardRight + HudSpacing, Top: RailTop,
                    RailButtonSize, RailButtonSize, FontSize: 22, ShowsCaption: false);
            default:
                return new HudLayout(Slot0Left: boardRight - CompactButtonWidth,
                    Slot1Left: boardRight - 2 * CompactButtonWidth - 10f, Top: TopBarButtonTop,
                    CompactButtonWidth, CompactButtonHeight, FontSize: 14, ShowsCaption: true);
        }
    }

    /// <summary>
    /// Fan offsets for a tableau column in <paramref name="room"/> (tableau top to
    /// <see cref="TableauBottom"/>). Face-up cards always use <see cref="FaceUpOffset"/>; face-down
    /// cards squeeze toward <see cref="MinFaceDownOffset"/> when the column would overflow. Every
    /// shape guarantees <see cref="MinTableauRoom"/>, so the tallest column fits.
    /// </summary>
    public static TableauFan FanSpacing(int faceDownCount, int faceUpCount, float room)
    {
        if (faceDownCount == 0) return new TableauFan(FaceDownOffset, FaceUpOffset);
        float upHeight = Math.Max(0, faceUpCount - 1) * FaceUpOffset;
        float down = (room - CardHeight - upHeight) / faceDownCount;
        return new TableauFan(Math.Clamp(down, MinFaceDownOffset, FaceDownOffset), FaceUpOffset);
    }
}
