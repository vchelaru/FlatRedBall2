using System;
using System.Collections.Generic;

namespace Solitaire.Cards;

public class GameState
{
    public StockPile Stock { get; } = new();
    public WastePile Waste { get; } = new();
    public FoundationPile[] Foundations { get; } =
    [
        new(Suit.Spades),
        new(Suit.Hearts),
        new(Suit.Clubs),
        new(Suit.Diamonds),
    ];
    public TableauPile[] Tableaus { get; } =
    [
        new(), new(), new(), new(), new(), new(), new(),
    ];

    public bool IsWon
    {
        get
        {
            int total = 0;
            foreach (var f in Foundations) total += f.Count;
            return total == 52;
        }
    }

    public void Deal(Random random)
    {
        Stock.Clear();
        Waste.Clear();
        foreach (var f in Foundations) f.Clear();
        foreach (var t in Tableaus) t.Clear();

        var deck = new Deck();
        deck.Shuffle(random);

        for (int col = 0; col < 7; col++)
        {
            for (int row = 0; row <= col; row++)
            {
                var card = deck.DrawTop();
                card.IsFaceUp = (row == col);
                Tableaus[col].Push(card);
            }
        }

        while (deck.Count > 0)
        {
            var card = deck.DrawTop();
            card.IsFaceUp = false;
            Stock.Push(card);
        }
    }

    /// <summary>
    /// Debug staging: deals the tallest column Klondike allows (6 face-down cards under a face-up
    /// King-to-Ace run) into the last tableau column, so the layout's worst case can be checked.
    /// The other columns are dealt as usual and the rest goes to the stock.
    /// </summary>
    public void DealWorstCaseColumn(Random random)
    {
        Stock.Clear();
        Waste.Clear();
        foreach (var f in Foundations) f.Clear();
        foreach (var t in Tableaus) t.Clear();

        var deck = new Deck();
        deck.Shuffle(random);
        var cards = new List<Card>(deck.Cards);

        var run = new List<Card>();
        for (int rank = 13; rank >= 1; rank--)
        {
            var suit = rank % 2 == 1 ? Suit.Spades : Suit.Hearts;
            var card = cards.Find(c => c.Suit == suit && (int)c.Rank == rank)!;
            cards.Remove(card);
            card.IsFaceUp = true;
            run.Add(card);
        }

        int next = 0;
        for (int col = 0; col < 6; col++)
        {
            for (int row = 0; row <= col; row++)
            {
                var card = cards[next++];
                card.IsFaceUp = row == col;
                Tableaus[col].Push(card);
            }
        }
        for (int i = 0; i < 6; i++)
        {
            var card = cards[next++];
            card.IsFaceUp = false;
            Tableaus[6].Push(card);
        }
        foreach (var card in run) Tableaus[6].Push(card);

        while (next < cards.Count)
        {
            var card = cards[next++];
            card.IsFaceUp = false;
            Stock.Push(card);
        }
    }

    public void DrawThree()
    {
        if (Stock.IsEmpty)
        {
            while (!Waste.IsEmpty)
            {
                var card = Waste.Pop();
                card.IsFaceUp = false;
                Stock.Push(card);
            }
            return;
        }

        int toDraw = Math.Min(3, Stock.Count);
        for (int i = 0; i < toDraw; i++)
        {
            var card = Stock.Pop();
            card.IsFaceUp = true;
            Waste.Push(card);
        }
    }
}
