namespace Mahjong.Logic;

public enum Suit { Dots, Bamboo, Characters, Wind, Dragon, Flower, Season }

/// <summary>
/// The 42 standard kinds as ids 0-41: dots 1-9 (0-8), bamboo 1-9 (9-17), characters 1-9 (18-26),
/// winds E/S/W/N (27-30), dragons red/green/white (31-33), flowers plum/orchid/chrysanthemum/bamboo (34-37),
/// seasons spring/summer/autumn/winter (38-41). A set holds four of each of the first 34 and one of each bonus
/// tile; any flower matches any flower and any season any season.
/// </summary>
public static class TileKinds
{
    public const int Count = 42;
    public const int FirstFlower = 34;
    public const int FirstSeason = 38;

    public static Suit GetSuit(int kind) => kind switch
    {
        < 9 => Suit.Dots,
        < 18 => Suit.Bamboo,
        < 27 => Suit.Characters,
        < 31 => Suit.Wind,
        < FirstFlower => Suit.Dragon,
        < FirstSeason => Suit.Flower,
        _ => Suit.Season,
    };

    /// <summary>1-9 for numbered suits, 1-4 for winds (E,S,W,N), flowers and seasons, 1-3 for dragons (red, green, white).</summary>
    public static int GetRank(int kind) => kind switch
    {
        < 27 => kind % 9 + 1,
        < 31 => kind - 27 + 1,
        < FirstFlower => kind - 31 + 1,
        < FirstSeason => kind - FirstFlower + 1,
        _ => kind - FirstSeason + 1,
    };

    /// <summary>The kind tiles must share to match: the kind itself, or the first flower or season for bonus tiles.</summary>
    public static int MatchGroup(int kind) => kind switch
    {
        < FirstFlower => kind,
        < FirstSeason => FirstFlower,
        _ => FirstSeason,
    };

    public static bool Matches(int a, int b) => MatchGroup(a) == MatchGroup(b);

    /// <summary>The 144-tile set: four of each suit, wind and dragon kind, one of each flower and season.</summary>
    public static List<int> StandardSet()
    {
        var set = new List<int>(144);
        for (int kind = 0; kind < FirstFlower; kind++) set.AddRange([kind, kind, kind, kind]);
        for (int kind = FirstFlower; kind < Count; kind++) set.Add(kind);
        return set;
    }
}
