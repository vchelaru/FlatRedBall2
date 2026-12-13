namespace Mahjong.Logic;

public enum Suit { Dots, Bamboo, Characters, Wind, Dragon }

/// <summary>
/// The 34 standard kinds as ids 0-33: dots 1-9 (0-8), bamboo 1-9 (9-17), characters 1-9 (18-26),
/// winds E/S/W/N (27-30), dragons red/green/white (31-33).
/// </summary>
public static class TileKinds
{
    public const int Count = 34;

    public static Suit GetSuit(int kind) => kind switch
    {
        < 9 => Suit.Dots,
        < 18 => Suit.Bamboo,
        < 27 => Suit.Characters,
        < 31 => Suit.Wind,
        _ => Suit.Dragon,
    };

    /// <summary>1-9 for numbered suits, 1-4 for winds (E,S,W,N), 1-3 for dragons (red, green, white).</summary>
    public static int GetRank(int kind) => kind switch
    {
        < 27 => kind % 9 + 1,
        < 31 => kind - 27 + 1,
        _ => kind - 31 + 1,
    };
}
