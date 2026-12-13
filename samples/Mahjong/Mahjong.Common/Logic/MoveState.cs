namespace Mahjong.Logic;

/// <summary>What the player can do next; see <see cref="Board.GetMoveState"/>.</summary>
public enum MoveState
{
    HasMoves,
    Won,
    /// <summary>No free matching pair, but a re-deal of the remaining faces is solvable.</summary>
    NoMovesCanShuffle,
    /// <summary>No free matching pair, and the remaining shape can't be cleared by any re-deal; only Undo or Restart help.</summary>
    NoMovesCannotShuffle,
}
