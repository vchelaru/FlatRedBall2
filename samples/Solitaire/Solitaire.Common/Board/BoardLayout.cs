using System;
using System.Collections.Generic;
using System.Numerics;
using FlatRedBall2.Rendering;

namespace Solitaire.Board;

/// <summary>
/// The board arrangements. <see cref="Portrait"/> puts a button row and the card row above the
/// tableau. <see cref="LandscapeSides"/> (wide phones) flanks a full-height tableau with stock and
/// waste on the left and the foundations on the right. <see cref="LandscapeTopBar"/> (16:9 and
/// squarer windows) puts a compact button row and the card row above the tableau.
/// </summary>
public enum BoardShape { Portrait, LandscapeSides, LandscapeTopBar }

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
/// Where everything goes for one shape and canvas size, in Gum canvas units from the canvas's
/// top-left corner. Points are a card's top-left corner. Foundations are in suit order; in
/// <see cref="BoardShape.LandscapeSides"/> they overlap down the column, each later one drawn over
/// the one above it.
/// </summary>
public sealed record BoardGeometry(BoardShape Shape, Vector2 Stock, Vector2 Waste, Vector2 WasteFanStep,
    IReadOnlyList<Vector2> Foundations, float TableauLeft, float TableauTop, float TableauBottom,
    float ColumnSpacing, HudLayout Hud)
{
    /// <summary>Left edge of tableau column <paramref name="column"/> (0-6).</summary>
    public float ColumnLeft(int column) => TableauLeft + column * (BoardLayout.CardWidth + ColumnSpacing);

    public float TableauRight => ColumnLeft(6) + BoardLayout.CardWidth;

    /// <summary>
    /// How much of foundation <paramref name="index"/> shows: the whole card, or in an overlapping
    /// column the band above the next foundation.
    /// </summary>
    public float FoundationVisibleHeight(int index)
    {
        if (index + 1 >= Foundations.Count || Foundations[index + 1].X != Foundations[index].X)
            return BoardLayout.CardHeight;
        return MathF.Min(BoardLayout.CardHeight, Foundations[index + 1].Y - Foundations[index].Y);
    }

    /// <summary>Height a column can use, from the tableau top to <see cref="TableauBottom"/>.</summary>
    public float TableauRoom => TableauBottom - TableauTop;
}

/// <summary>
/// Board geometry, in Gum canvas units (equal to world units at Zoom 1). Cards are always
/// <see cref="CardWidth"/> x <see cref="CardHeight"/> units; the camera's resolution sets how big
/// they are on screen. Each shape has a required box (<see cref="RequiredWidth"/> x
/// <see cref="RequiredHeight"/>). <see cref="Fit"/> picks the shape with the biggest cards for the
/// window's aspect ratio and pins the tight axis of its box. Card size depends on the window alone:
/// a column taller than the room compresses its fan (<see cref="FanSpacing"/>) instead of the board
/// shrinking.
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
    /// Spacing between fanned face-up cards when the column fits. The card art's corner rank reaches
    /// 32.4 units below the card's top edge (a Q's tail at FontSize 26, Y 4), so this keeps every
    /// face-up rank fully readable. Compressed only once face-down cards are at
    /// <see cref="MinFaceDownOffset"/>.
    /// </summary>
    public const float FaceUpOffset = 34f;

    /// <summary>
    /// Tableau room the shapes with a card row above the tableau reserve: a dealt column plus a few
    /// moves. Longer columns compress.
    /// </summary>
    public const float MinTableauRoom = 240f;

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

    // Sides: notch-clear felt, stock/waste column, tableau, foundation column, notch-clear felt.
    private const float SidesSafeSide = 54f;
    private const float SidesTop = 20f;
    private const float SidesBottom = 24f;
    private const float SidesColumnSpacing = 8f;
    private const float SidesFlankGap = 12f;
    private const float SidesStockWasteGap = 12f;
    private const float SidesButtonSize = 60f;
    private const float SidesButtonGap = 10f;
    private const float SidesFoundationGap = 8f;
    // Foundations overlap down their column but always show the corner rank.
    private const float MinFoundationStep = FaceUpOffset;

    // Top bar: thin side felt and a compact button row above the board.
    private const float TopBarSide = 24f;
    private const float TopBarButtonTop = 16f;
    private const float TopBarColumnSpacing = 16f;
    private const float TopBarRowGap = 20f;
    private const float TopBarBottom = 28f;
    private const float CompactButtonWidth = 140f;
    private const float CompactButtonHeight = 34f;

    private const float WasteFanXStep = 22f;

    private static float ColumnSpacing(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitColumnSpacing,
        BoardShape.LandscapeSides => SidesColumnSpacing,
        _ => TopBarColumnSpacing,
    };

    private static float TableauWidth(BoardShape shape) => 7 * CardWidth + 6 * ColumnSpacing(shape);

    private static float SidesContentWidth => 2 * (CardWidth + SidesFlankGap) + TableauWidth(BoardShape.LandscapeSides);

    private static float BottomMargin(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitSafeBottom,
        BoardShape.LandscapeSides => SidesBottom,
        _ => TopBarBottom,
    };

    /// <summary>Gap between the card row's bottom and the tableau's top (no card row in Sides).</summary>
    public static float RowGap(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitRowGap,
        BoardShape.LandscapeSides => 0f,
        _ => TopBarRowGap,
    };

    private static float CardRowTop(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitSafeTop + TouchButtonHeight + HudSpacing,
        BoardShape.LandscapeSides => SidesTop,
        _ => TopBarButtonTop + CompactButtonHeight + TopBarButtonTop,
    };

    private static float TableauTop(BoardShape shape) =>
        shape == BoardShape.LandscapeSides ? SidesTop : CardRowTop(shape) + CardHeight + RowGap(shape);

    // Sides: the waste fans down so the column stays one card wide.
    private static float StockWasteColumnHeight => 2 * CardHeight + SidesStockWasteGap + 2 * FaceUpOffset;

    private static float HudColumnHeight => SidesFoundationGap + 2 * SidesButtonSize + SidesButtonGap;

    /// <summary>Width of the shape's required box.</summary>
    public static float RequiredWidth(BoardShape shape) => shape switch
    {
        BoardShape.Portrait => PortraitBoardWidth,
        BoardShape.LandscapeSides => 2 * SidesSafeSide + SidesContentWidth,
        _ => 2 * TopBarSide + TableauWidth(shape),
    };

    /// <summary>
    /// Height of the shape's required box. Sides: the taller flank (foundations at
    /// their tightest overlap plus the HUD buttons) or <see cref="MinTableauRoom"/>. The others: the
    /// rows above the tableau plus <see cref="MinTableauRoom"/>.
    /// </summary>
    public static float RequiredHeight(BoardShape shape)
    {
        if (shape != BoardShape.LandscapeSides)
            return TableauTop(shape) + MinTableauRoom + BottomMargin(shape);
        float foundations = CardHeight + 3 * MinFoundationStep + HudColumnHeight;
        return SidesTop + MathF.Max(MathF.Max(foundations, StockWasteColumnHeight), MinTableauRoom) + SidesBottom;
    }

    /// <summary>
    /// Portrait when the window is taller than wide; in landscape whichever of the sides and top-bar
    /// shapes makes the cards bigger. Then pins the tight axis of that shape's box.
    /// </summary>
    public static BoardFit Fit(float aspectRatio)
    {
        BoardShape shape;
        if (aspectRatio < 1f)
            shape = BoardShape.Portrait;
        else
            shape = Scale(BoardShape.LandscapeSides, aspectRatio) > Scale(BoardShape.LandscapeTopBar, aspectRatio)
                ? BoardShape.LandscapeSides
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

    /// <summary>
    /// Lays the board out on a canvas at least as big as the shape's required box. Extra width is
    /// split evenly as felt on both sides; extra height goes to the tableau (and, in Sides, to
    /// spreading the foundations).
    /// </summary>
    public static BoardGeometry Arrange(BoardShape shape, float canvasWidth, float canvasHeight)
    {
        float spacing = ColumnSpacing(shape);
        float tableauTop = TableauTop(shape);
        float tableauBottom = canvasHeight - BottomMargin(shape);

        if (shape == BoardShape.LandscapeSides)
        {
            float left = (canvasWidth - SidesContentWidth) / 2f;
            float tableauLeft = left + CardWidth + SidesFlankGap;
            float rightColumn = tableauLeft + TableauWidth(shape) + SidesFlankGap;

            float buttonLeft = rightColumn + (CardWidth - SidesButtonSize) / 2f;
            float restartTop = tableauBottom - SidesButtonSize;
            float fullscreenTop = restartTop - SidesButtonGap - SidesButtonSize;
            var hud = new HudLayout(buttonLeft, restartTop, buttonLeft, fullscreenTop,
                SidesButtonSize, SidesButtonSize, FontSize: 22, ShowsCaption: false);

            float foundationSpan = fullscreenTop - SidesFoundationGap - SidesTop - CardHeight;
            float step = MathF.Min(CardHeight + SidesFoundationGap, foundationSpan / 3f);
            var foundations = new Vector2[4];
            for (int i = 0; i < 4; i++) foundations[i] = new Vector2(rightColumn, SidesTop + i * step);

            return new BoardGeometry(shape,
                Stock: new Vector2(left, SidesTop),
                Waste: new Vector2(left, SidesTop + CardHeight + SidesStockWasteGap),
                WasteFanStep: new Vector2(0f, FaceUpOffset),
                foundations, tableauLeft, tableauTop, tableauBottom, spacing, hud);
        }

        float boardLeft = (canvasWidth - TableauWidth(shape)) / 2f;
        float boardRight = boardLeft + TableauWidth(shape);
        float rowTop = CardRowTop(shape);
        float ColumnX(int column) => boardLeft + column * (CardWidth + spacing);

        HudLayout hudRow;
        if (shape == BoardShape.Portrait)
        {
            float width = (TableauWidth(shape) - HudSpacing) / 2f;
            hudRow = new HudLayout(Slot0Left: boardRight - width, Slot0Top: PortraitSafeTop,
                Slot1Left: boardLeft, Slot1Top: PortraitSafeTop,
                width, TouchButtonHeight, FontSize: 28, ShowsCaption: true);
        }
        else
        {
            hudRow = new HudLayout(Slot0Left: boardRight - CompactButtonWidth, Slot0Top: TopBarButtonTop,
                Slot1Left: boardRight - 2 * CompactButtonWidth - 10f, Slot1Top: TopBarButtonTop,
                CompactButtonWidth, CompactButtonHeight, FontSize: 14, ShowsCaption: true);
        }

        var row = new Vector2[4];
        for (int i = 0; i < 4; i++) row[i] = new Vector2(ColumnX(3 + i), rowTop);

        return new BoardGeometry(shape,
            Stock: new Vector2(ColumnX(0), rowTop),
            Waste: new Vector2(ColumnX(1), rowTop),
            WasteFanStep: new Vector2(WasteFanXStep, 0f),
            row, boardLeft, tableauTop, tableauBottom, spacing, hudRow);
    }

    /// <summary>
    /// Fan offsets for a tableau column in <paramref name="room"/> (see
    /// <see cref="BoardGeometry.TableauRoom"/>). Natural offsets when the column fits; otherwise
    /// face-down cards squeeze toward <see cref="MinFaceDownOffset"/> first, then face-up cards
    /// share whatever room is left, so the last card always ends above the bottom margin.
    /// </summary>
    public static TableauFan FanSpacing(int faceDownCount, int faceUpCount, float room)
    {
        int upSteps = Math.Max(0, faceUpCount - 1);
        float upHeight = upSteps * FaceUpOffset;
        float down = faceDownCount == 0
            ? FaceDownOffset
            : Math.Clamp((room - CardHeight - upHeight) / faceDownCount, MinFaceDownOffset, FaceDownOffset);
        float up = FaceUpOffset;
        if (upSteps > 0 && CardHeight + faceDownCount * down + upHeight > room)
            up = MathF.Max(0f, (room - CardHeight - faceDownCount * down) / upSteps);
        return new TableauFan(down, up);
    }
}
