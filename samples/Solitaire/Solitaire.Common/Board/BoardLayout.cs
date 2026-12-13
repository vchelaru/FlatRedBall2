using FlatRedBall2.Rendering;

namespace Solitaire.Board;

/// <summary>How the camera should be pinned so the whole board fits the window.</summary>
public readonly record struct BoardFit(bool IsPortrait, DominantAxis DominantAxis, int Resolution);

/// <summary>
/// Where the HUD buttons go, in Gum canvas units from the canvas's top-left corner. Slot 0 is at
/// (<see cref="Left"/>, <see cref="Top"/>); each later slot sits to its left in a row, or under it
/// when <see cref="IsStacked"/>.
/// </summary>
public readonly record struct HudLayout(bool IsStacked, float Left, float Top, float Width, float Height,
    float Spacing, int FontSize)
{
    public float SlotLeft(int slot) => IsStacked ? Left : Left - slot * (Width + Spacing);

    public float SlotTop(int slot) => IsStacked ? Top + slot * (Height + Spacing) : Top;
}

/// <summary>
/// Board geometry for both orientations, in Gum canvas units (equal to world units at Zoom 1).
/// Both layouts use the classic Klondike grid: stock and waste over columns 0-1, foundations over
/// columns 3-6, tableau below. Portrait packs the columns tighter so the cards stay as wide as the
/// narrow screen allows, and puts a row of touch-sized buttons above the board, below a safe margin.
/// </summary>
/// <remarks>
/// Phone sizes are worked out from the portrait design scale: a 375 CSS px wide phone shows the
/// 624-unit portrait board, about 0.6 CSS px per unit (the web canvas buffer is sized in CSS px).
/// The safe margins are fixed, not read from CSS <c>env(safe-area-inset-*)</c>.
/// </remarks>
public static class BoardLayout
{
    public const float CardWidth = 80f;
    public const float CardHeight = 112f;

    public const int LandscapeBoardWidth = 800;
    public const int LandscapeBoardHeight = 640;
    // 7 cards + 6 gaps of 8 + 8 margin each side.
    public const int PortraitBoardWidth = 624;
    // Room for the safe margin, the button row, the top row and a worst-case tableau column
    // (6 face-down + 13 face-up).
    public const int PortraitBoardHeight = 905;

    /// <summary>Space kept clear at the top in portrait for a notch or status bar: about 60 CSS px on a phone.</summary>
    public const float PortraitSafeTop = 100f;

    /// <summary>Space kept clear at the sides in landscape for a notch: about 47 CSS px on a phone.</summary>
    public const float LandscapeSafeSide = 82f;

    /// <summary>Touch button height: 48 CSS px on a 375 px wide phone in portrait.</summary>
    public const float TouchButtonHeight = 80f;

    private const float HudSpacing = 16f;
    private const float LandscapeSlotTop = 51f;
    private const float CompactButtonWidth = 140f;
    private const float CompactButtonHeight = 34f;
    private const float LandscapeButtonWidth = 236f;

    /// <summary>
    /// Picks the orientation from the window's aspect ratio (width / height), then pins whichever
    /// board axis is tight so the whole board is visible; the other axis shows extra felt.
    /// </summary>
    public static BoardFit Fit(float aspectRatio)
    {
        bool isPortrait = aspectRatio < 1f;
        int boardWidth = isPortrait ? PortraitBoardWidth : LandscapeBoardWidth;
        int boardHeight = isPortrait ? PortraitBoardHeight : LandscapeBoardHeight;
        return aspectRatio < boardWidth / (float)boardHeight
            ? new BoardFit(isPortrait, DominantAxis.Width, boardWidth)
            : new BoardFit(isPortrait, DominantAxis.Height, boardHeight);
    }

    public static float ColumnSpacing(bool isPortrait) => isPortrait ? 8f : 25f;

    /// <summary>Top edge of the stock, waste and foundation row.</summary>
    public static float SlotTop(bool isPortrait) =>
        isPortrait ? PortraitSafeTop + TouchButtonHeight + HudSpacing : LandscapeSlotTop;

    public static float TableauTop(bool isPortrait) => SlotTop(isPortrait) + CardHeight + (isPortrait ? 16f : 29f);

    /// <summary>Left edge of column 0, centering the seven columns in <paramref name="canvasWidth"/>.</summary>
    public static float LeftMargin(bool isPortrait, float canvasWidth) =>
        (canvasWidth - (7 * CardWidth + 6 * ColumnSpacing(isPortrait))) / 2f;

    /// <summary>Left edge of column <paramref name="column"/> (0-6).</summary>
    public static float ColumnLeft(bool isPortrait, float canvasWidth, int column) =>
        LeftMargin(isPortrait, canvasWidth) + column * (CardWidth + ColumnSpacing(isPortrait));

    /// <summary>Right edge of column 6, the board's right edge.</summary>
    public static float BoardRight(bool isPortrait, float canvasWidth) =>
        ColumnLeft(isPortrait, canvasWidth, 6) + CardWidth;

    /// <summary>
    /// The two HUD buttons (slot 0 is Restart, slot 1 Fullscreen). Portrait: a touch-sized row
    /// spanning the board's width exactly, below the safe margin. Landscape with room beside the board
    /// (phones): touch-sized, stacked in the right-hand felt clear of a notch, top-aligned with the
    /// card row. Otherwise (desktop-shaped windows): a compact row above the board, right-aligned to it.
    /// </summary>
    public static HudLayout Hud(bool isPortrait, float canvasWidth)
    {
        float boardRight = BoardRight(isPortrait, canvasWidth);
        if (isPortrait)
        {
            float boardWidth = boardRight - LeftMargin(isPortrait: true, canvasWidth);
            float width = (boardWidth - HudSpacing) / 2f;
            return new HudLayout(IsStacked: false, Left: boardRight - width, Top: PortraitSafeTop,
                width, TouchButtonHeight, HudSpacing, FontSize: 28);
        }

        float stackedLeft = canvasWidth - LandscapeSafeSide - LandscapeButtonWidth;
        if (stackedLeft >= boardRight + HudSpacing)
            return new HudLayout(IsStacked: true, Left: stackedLeft, Top: LandscapeSlotTop,
                LandscapeButtonWidth, TouchButtonHeight, HudSpacing, FontSize: 22);

        return new HudLayout(IsStacked: false, Left: boardRight - CompactButtonWidth,
            Top: (LandscapeSlotTop - CompactButtonHeight) / 2f, CompactButtonWidth, CompactButtonHeight,
            Spacing: 10f, FontSize: 14);
    }
}
