using System;
using System.Collections.Generic;
using FlatRedBall2.Rendering;

namespace Solitaire.Board;

/// <summary>
/// The board arrangements. <see cref="Portrait"/> puts a button row above the board.
/// <see cref="LandscapeGutter"/> stacks round icon buttons in a gutter right of the board, so they
/// take no height (wide phones). <see cref="LandscapeTopBar"/> puts a compact button row above the
/// board (16:9 and squarer windows, where width is the tighter axis).
/// </summary>
public enum BoardShape { Portrait, LandscapeGutter, LandscapeTopBar }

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
public readonly record struct HudLayout(float Slot0Left, float Slot0Top, float Slot1Left, float Slot1Top,
    float Width, float Height, int FontSize, bool ShowsCaption)
{
    public float SlotLeft(int slot) => slot == 0 ? Slot0Left : Slot1Left;
    public float SlotTop(int slot) => slot == 0 ? Slot0Top : Slot1Top;
}

/// <summary>
/// Board geometry, in Gum canvas units (equal to world units at Zoom 1). Cards are always
/// <see cref="CardWidth"/> x <see cref="CardHeight"/> units; the camera's resolution sets how big
/// they are on screen. Each shape has a required box (<see cref="RequiredWidth"/> x
/// <see cref="RequiredHeight"/>): margins, buttons, the card row and the tableau room.
/// <see cref="Fit"/> pins the tight axis of that box, so it touches the window on that axis; extra
/// height becomes tableau room, extra width is split evenly as felt on both sides. The tableau room
/// is <see cref="BaseTableauRoom"/> until the tallest actual column needs more at readable offsets
/// (<see cref="TableauRoomFor"/>), and then the cards shrink just enough for it to fit.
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
    /// Tableau room the board reserves while every column is short: the tallest dealt column
    /// (6 face-down) with two more face-up cards, its face-down cards squeezed. Sets the normal card
    /// size, so the opening deal fills the screen height and the board first shrinks when a column
    /// outgrows this.
    /// </summary>
    public const float BaseTableauRoom = CardHeight + 6 * MinFaceDownOffset + 2 * FaceUpOffset;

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

    private const float LandscapeColumnSpacing = 12f;
    private const float LandscapeRowGap = 12f;
    private const float LandscapeTopMargin = 12f;
    private const float LandscapeBottomMargin = 16f;

    // Gutter: notch-clear felt, the board, then a gutter holding round touch buttons. The buttons sit
    // at the top of the gutter, above where a landscape notch is, so only the board side needs the
    // full notch margin.
    private const float GutterSafeSide = 48f;
    private const float GutterGap = 12f;
    private const float GutterButtonSize = 56f;
    private const float GutterButtonSpacing = 10f;
    private const float GutterEdge = 16f;

    // Top bar: thin side felt and a compact button row above the board.
    private const float TopBarSide = 16f;
    private const float TopBarButtonGap = 10f;
    private const float CompactButtonWidth = 140f;
    private const float CompactButtonHeight = 34f;

    private static float BoardWidth(BoardShape shape) => 7 * CardWidth + 6 * ColumnSpacing(shape);

    private static float BottomMargin(BoardShape shape) =>
        shape == BoardShape.Portrait ? PortraitSafeBottom : LandscapeBottomMargin;

    /// <summary>Width of the shape's required box: margins, board and (gutter) buttons.</summary>
    public static float RequiredWidth(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitBoardWidth,
        BoardShape.LandscapeGutter => GutterSafeSide + BoardWidth(shape) + GutterGap + GutterButtonSize + GutterEdge,
        _ => 2 * TopBarSide + BoardWidth(shape),
    };

    /// <summary>Height of the shape's required box: top margin, buttons, card row, tableau room, bottom margin.</summary>
    public static float RequiredHeight(BoardShape shape, float tableauRoom) =>
        TableauTop(shape) + tableauRoom + BottomMargin(shape);

    /// <summary>
    /// Tableau room the columns need: the tallest one with face-down cards at
    /// <see cref="MinFaceDownOffset"/> and face-up cards at <see cref="FaceUpOffset"/>, and never
    /// less than <see cref="BaseTableauRoom"/>. Each column is (face-down count, face-up count).
    /// </summary>
    public static float TableauRoomFor(IEnumerable<(int FaceDown, int FaceUp)> columns)
    {
        float room = BaseTableauRoom;
        foreach (var (faceDown, faceUp) in columns)
        {
            float height = CardHeight + faceDown * MinFaceDownOffset + Math.Max(0, faceUp - 1) * FaceUpOffset;
            room = MathF.Max(room, height);
        }
        return room;
    }

    /// <summary>
    /// Portrait when the window is taller than wide. In landscape, whichever of the gutter and top-bar
    /// shapes makes the cards bigger at <see cref="BaseTableauRoom"/>, so a growing column never
    /// flips the shape. Then pins the tight axis of that shape's box with <paramref name="tableauRoom"/>.
    /// </summary>
    public static BoardFit Fit(float aspectRatio, float tableauRoom)
    {
        BoardShape shape;
        if (aspectRatio < 1f)
            shape = BoardShape.Portrait;
        else
            shape = Scale(BoardShape.LandscapeGutter, aspectRatio) > Scale(BoardShape.LandscapeTopBar, aspectRatio)
                ? BoardShape.LandscapeGutter
                : BoardShape.LandscapeTopBar;

        float width = RequiredWidth(shape);
        float height = RequiredHeight(shape, tableauRoom);
        return aspectRatio < width / height
            ? new BoardFit(shape, DominantAxis.Width, (int)MathF.Ceiling(width))
            : new BoardFit(shape, DominantAxis.Height, (int)MathF.Ceiling(height));
    }

    // Window pixels per canvas unit for a window 1 px tall, so only the ratio between shapes matters.
    private static float Scale(BoardShape shape, float aspectRatio) =>
        MathF.Min(aspectRatio / RequiredWidth(shape), 1f / RequiredHeight(shape, BaseTableauRoom));

    public static float ColumnSpacing(BoardShape shape) =>
        shape == BoardShape.Portrait ? PortraitColumnSpacing : LandscapeColumnSpacing;

    /// <summary>Gap between the card row's bottom and the tableau's top.</summary>
    public static float RowGap(BoardShape shape) =>
        shape == BoardShape.Portrait ? PortraitRowGap : LandscapeRowGap;

    /// <summary>Top edge of the stock, waste and foundation row.</summary>
    public static float SlotTop(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitSafeTop + TouchButtonHeight + HudSpacing,
        BoardShape.LandscapeGutter => LandscapeTopMargin,
        _ => LandscapeTopMargin + CompactButtonHeight + TopBarButtonGap,
    };

    public static float TableauTop(BoardShape shape) => SlotTop(shape) + CardHeight + RowGap(shape);

    /// <summary>Lowest a tableau card may reach, above the bottom margin.</summary>
    public static float TableauBottom(BoardShape shape, float canvasHeight) => canvasHeight - BottomMargin(shape);

    /// <summary>
    /// Left edge of column 0: the board is centered in <paramref name="canvasWidth"/>, or in the gutter
    /// shape the board and its gutter together are.
    /// </summary>
    public static float LeftMargin(BoardShape shape, float canvasWidth) => shape == BoardShape.LandscapeGutter
        ? (canvasWidth - RequiredWidth(shape)) / 2f + GutterSafeSide
        : (canvasWidth - BoardWidth(shape)) / 2f;

    /// <summary>Left edge of column <paramref name="column"/> (0-6).</summary>
    public static float ColumnLeft(BoardShape shape, float canvasWidth, int column) =>
        LeftMargin(shape, canvasWidth) + column * (CardWidth + ColumnSpacing(shape));

    /// <summary>Right edge of column 6, the board's right edge.</summary>
    public static float BoardRight(BoardShape shape, float canvasWidth) =>
        ColumnLeft(shape, canvasWidth, 6) + CardWidth;

    /// <summary>
    /// The two HUD buttons (slot 0 is Restart, slot 1 Fullscreen). Portrait: a touch-sized row
    /// spanning the board's width, below the safe margin. Gutter: round touch-sized icon buttons
    /// stacked right of the board, Restart level with the card row and Fullscreen below it. Top bar:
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
                return new HudLayout(Slot0Left: boardRight - width, Slot0Top: PortraitSafeTop,
                    Slot1Left: boardRight - 2 * width - HudSpacing, Slot1Top: PortraitSafeTop,
                    width, TouchButtonHeight, FontSize: 28, ShowsCaption: true);
            }
            case BoardShape.LandscapeGutter:
            {
                float left = boardRight + GutterGap;
                return new HudLayout(Slot0Left: left, Slot0Top: LandscapeTopMargin,
                    Slot1Left: left, Slot1Top: LandscapeTopMargin + GutterButtonSize + GutterButtonSpacing,
                    GutterButtonSize, GutterButtonSize, FontSize: 22, ShowsCaption: false);
            }
            default:
                return new HudLayout(Slot0Left: boardRight - CompactButtonWidth, Slot0Top: LandscapeTopMargin,
                    Slot1Left: boardRight - 2 * CompactButtonWidth - 10f, Slot1Top: LandscapeTopMargin,
                    CompactButtonWidth, CompactButtonHeight, FontSize: 14, ShowsCaption: true);
        }
    }

    /// <summary>
    /// Fan offsets for a tableau column in <paramref name="room"/> (tableau top to
    /// <see cref="TableauBottom"/>). Face-up cards always use <see cref="FaceUpOffset"/>; face-down
    /// cards squeeze toward <see cref="MinFaceDownOffset"/> when the column would overflow. A board
    /// fitted with <see cref="TableauRoomFor"/> always has room for its tallest column.
    /// </summary>
    public static TableauFan FanSpacing(int faceDownCount, int faceUpCount, float room)
    {
        if (faceDownCount == 0) return new TableauFan(FaceDownOffset, FaceUpOffset);
        float upHeight = Math.Max(0, faceUpCount - 1) * FaceUpOffset;
        float down = (room - CardHeight - upHeight) / faceDownCount;
        return new TableauFan(Math.Clamp(down, MinFaceDownOffset, FaceDownOffset), FaceUpOffset);
    }
}
