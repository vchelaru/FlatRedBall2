using Solitaire.Cards;

namespace Solitaire.Board;

/// <summary>
/// Where a tapped card goes on a touch screen: a single card goes to its foundation if it can,
/// otherwise the card and everything on it goes to the leftmost tableau pile that takes it,
/// preferring a pile with cards over an empty column.
/// </summary>
public static class TapMovePicker
{
    /// <summary>
    /// The destination for the card at <paramref name="index"/> in <paramref name="source"/>, or
    /// null when there is no legal or useful move. Only face-up tableau cards and the waste's top
    /// card move; foundation cards stay put.
    /// </summary>
    public static Pile? Pick(GameState state, Pile source, int index)
    {
        if (source is not (TableauPile or WastePile)) return null;
        if (index < 0 || index >= source.Count) return null;
        var root = source.Cards[index];
        if (!root.IsFaceUp) return null;
        bool isSingle = index == source.Count - 1;
        if (source is WastePile && !isSingle) return null;

        if (isSingle)
        {
            foreach (var foundation in state.Foundations)
                if (Rules.CanPlaceOnFoundation(root, foundation)) return foundation;
        }

        // A king already at the bottom of its column gains nothing in another empty column.
        bool canUseEmpty = !(source is TableauPile && index == 0);
        TableauPile? empty = null;
        foreach (var pile in state.Tableaus)
        {
            if (pile == source || !Rules.CanPlaceOnTableau(root, pile.Top)) continue;
            if (!pile.IsEmpty) return pile;
            if (canUseEmpty) empty ??= pile;
        }
        return empty;
    }
}
