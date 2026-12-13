using FlatRedBall2.Rendering;

namespace Solitaire.Board;

/// <summary>How the camera should be pinned so the whole board fits the window.</summary>
public readonly record struct BoardFit(bool IsPortrait, DominantAxis DominantAxis, int Resolution);

/// <summary>
/// Board geometry for both orientations, in Gum canvas units (equal to world units at Zoom 1).
/// Both layouts use the classic Klondike grid: stock and waste over columns 0-1, foundations over
/// columns 3-6, tableau below. Portrait packs the columns tighter so the cards stay as wide as the
/// narrow screen allows.
/// </summary>
public static class BoardLayout
{
    public const float CardWidth = 80f;
    public const float CardHeight = 112f;

    public const int LandscapeBoardWidth = 800;
    public const int LandscapeBoardHeight = 640;
    // 7 cards + 6 gaps of 8 + 8 margin each side.
    public const int PortraitBoardWidth = 624;
    // Room for the top row and a worst-case tableau column (6 face-down + 13 face-up).
    public const int PortraitBoardHeight = 760;

    public const float SlotTop = 51f;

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

    public static float TableauTop(bool isPortrait) => SlotTop + CardHeight + (isPortrait ? 16f : 29f);

    /// <summary>Left edge of column 0, centering the seven columns in <paramref name="canvasWidth"/>.</summary>
    public static float LeftMargin(bool isPortrait, float canvasWidth) =>
        (canvasWidth - (7 * CardWidth + 6 * ColumnSpacing(isPortrait))) / 2f;

    /// <summary>Left edge of column <paramref name="column"/> (0-6).</summary>
    public static float ColumnLeft(bool isPortrait, float canvasWidth, int column) =>
        LeftMargin(isPortrait, canvasWidth) + column * (CardWidth + ColumnSpacing(isPortrait));
}
