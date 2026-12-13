namespace Mahjong.Logic;

/// <summary>
/// A tile slot in half-tile units: a tile covers X..X+2 by Y..Y+2. Y grows downward (rows), Layer grows upward.
/// </summary>
public readonly record struct TilePosition(int X, int Y, int Layer);
