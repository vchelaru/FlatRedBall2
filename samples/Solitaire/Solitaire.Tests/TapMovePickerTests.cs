using Shouldly;
using Solitaire.Board;
using Solitaire.Cards;
using Xunit;

namespace Solitaire.Tests;

public class TapMovePickerTests
{
    private static Card Up(Suit suit, Rank rank) => new(suit, rank, isFaceUp: true);
    private static Card Down(Suit suit, Rank rank) => new(suit, rank, isFaceUp: false);

    private static FoundationPile Foundation(GameState state, Suit suit) =>
        System.Array.Find(state.Foundations, f => f.Suit == suit)!;

    [Fact]
    public void SingleCard_PrefersFoundationOverTableau()
    {
        var state = new GameState();
        state.Tableaus[0].Push(Up(Suit.Hearts, Rank.Two));
        Foundation(state, Suit.Hearts).Push(Up(Suit.Hearts, Rank.Ace));
        state.Tableaus[3].Push(Up(Suit.Spades, Rank.Three));

        TapMovePicker.Pick(state, state.Tableaus[0], 0).ShouldBe(Foundation(state, Suit.Hearts));
    }

    [Fact]
    public void Ace_GoesToItsFoundation()
    {
        var state = new GameState();
        state.Waste.Push(Up(Suit.Clubs, Rank.Ace));

        TapMovePicker.Pick(state, state.Waste, 0).ShouldBe(Foundation(state, Suit.Clubs));
    }

    [Fact]
    public void NoFoundation_GoesToLegalTableau()
    {
        var state = new GameState();
        state.Waste.Push(Up(Suit.Hearts, Rank.Five));
        state.Tableaus[2].Push(Up(Suit.Hearts, Rank.Six));   // same colour: illegal
        state.Tableaus[5].Push(Up(Suit.Clubs, Rank.Six));

        TapMovePicker.Pick(state, state.Waste, 0).ShouldBe(state.Tableaus[5]);
    }

    [Fact]
    public void Run_MovesWholeRunToTableauNeverToFoundation()
    {
        var state = new GameState();
        state.Tableaus[0].Push(Down(Suit.Spades, Rank.Nine));
        state.Tableaus[0].Push(Up(Suit.Hearts, Rank.Two));
        state.Tableaus[0].Push(Up(Suit.Clubs, Rank.Ace));
        Foundation(state, Suit.Hearts).Push(Up(Suit.Hearts, Rank.Ace));
        state.Tableaus[4].Push(Up(Suit.Spades, Rank.Three));

        // Tapping the Two picks up Two + Ace: a run can't go to a foundation.
        TapMovePicker.Pick(state, state.Tableaus[0], 1).ShouldBe(state.Tableaus[4]);
    }

    [Fact]
    public void PrefersNonEmptyTableauOverEmptyColumn()
    {
        var state = new GameState();
        state.Waste.Push(Up(Suit.Spades, Rank.King));
        // Column 0 empty, column 1 has a card the king can't go on, so the only target is empty.
        state.Tableaus[1].Push(Up(Suit.Hearts, Rank.Two));

        TapMovePicker.Pick(state, state.Waste, 0).ShouldBe(state.Tableaus[0]);
    }

    [Fact]
    public void QueenPrefersAKingOverAnEmptyColumn()
    {
        var state = new GameState();
        state.Waste.Push(Up(Suit.Hearts, Rank.Queen));
        state.Tableaus[3].Push(Up(Suit.Spades, Rank.King));

        TapMovePicker.Pick(state, state.Waste, 0).ShouldBe(state.Tableaus[3]);
    }

    [Fact]
    public void KingAlreadyAtColumnBottom_DoesNotHopToAnotherEmptyColumn()
    {
        var state = new GameState();
        state.Tableaus[2].Push(Up(Suit.Spades, Rank.King));
        state.Tableaus[2].Push(Up(Suit.Hearts, Rank.Queen));

        TapMovePicker.Pick(state, state.Tableaus[2], 0).ShouldBeNull();
    }

    [Fact]
    public void NoLegalMove_ReturnsNull()
    {
        var state = new GameState();
        state.Waste.Push(Up(Suit.Hearts, Rank.Five));
        state.Tableaus[0].Push(Up(Suit.Diamonds, Rank.Six));

        TapMovePicker.Pick(state, state.Waste, 0).ShouldBeNull();
    }

    [Fact]
    public void FaceDownCard_ReturnsNull()
    {
        var state = new GameState();
        state.Tableaus[0].Push(Down(Suit.Hearts, Rank.Ace));
        state.Tableaus[0].Push(Up(Suit.Spades, Rank.Nine));

        TapMovePicker.Pick(state, state.Tableaus[0], 0).ShouldBeNull();
    }

    [Fact]
    public void BuriedWasteCard_ReturnsNull()
    {
        var state = new GameState();
        state.Waste.Push(Up(Suit.Clubs, Rank.Ace));
        state.Waste.Push(Up(Suit.Hearts, Rank.Nine));

        TapMovePicker.Pick(state, state.Waste, 0).ShouldBeNull();
    }

    [Fact]
    public void FoundationCard_StaysPut()
    {
        var state = new GameState();
        Foundation(state, Suit.Hearts).Push(Up(Suit.Hearts, Rank.Ace));
        Foundation(state, Suit.Hearts).Push(Up(Suit.Hearts, Rank.Two));
        state.Tableaus[0].Push(Up(Suit.Spades, Rank.Three));

        TapMovePicker.Pick(state, Foundation(state, Suit.Hearts), 1).ShouldBeNull();
    }
}
