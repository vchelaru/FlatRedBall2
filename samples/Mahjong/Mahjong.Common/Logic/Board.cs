namespace Mahjong.Logic;

/// <summary>
/// Mahjong solitaire rules: free-tile test, selection and pair removal, undo, hints and shuffle.
/// Indices are positions in the list the board was built from. No engine dependencies.
/// </summary>
public sealed class Board
{
    private readonly TilePosition[] _positions;
    private readonly int[] _kinds;
    private readonly bool[] _removed;
    private readonly Stack<(int A, int B)> _history = new();

    public Board(IReadOnlyList<TilePosition> positions, IReadOnlyList<int> kinds)
    {
        if (positions.Count != kinds.Count) throw new ArgumentException("One kind per position is required.");
        _positions = positions.ToArray();
        _kinds = kinds.ToArray();
        _removed = new bool[_positions.Length];
        RemainingCount = _positions.Length;
    }

    public int Count => _positions.Length;
    public int RemainingCount { get; private set; }
    public bool IsWon => RemainingCount == 0;
    public int? SelectedIndex { get; private set; }
    public TilePosition GetPosition(int index) => _positions[index];
    public int GetKind(int index) => _kinds[index];
    public bool IsRemoved(int index) => _removed[index];

    public bool IsFree(int index) => !_removed[index] && FreeRules.IsFree(_positions, _removed, index);

    public TapResult Tap(int index)
    {
        if (_removed[index]) return TapResult.Ignored;
        if (!IsFree(index)) return TapResult.Blocked;

        if (SelectedIndex is not int selected)
        {
            SelectedIndex = index;
            return TapResult.Selected;
        }
        if (selected == index)
        {
            SelectedIndex = null;
            return TapResult.Deselected;
        }
        if (!TileKinds.Matches(_kinds[selected], _kinds[index]))
        {
            SelectedIndex = index;
            return TapResult.SelectionChanged;
        }

        _removed[selected] = _removed[index] = true;
        RemainingCount -= 2;
        _history.Push((selected, index));
        SelectedIndex = null;
        return TapResult.Matched;
    }

    /// <summary>Restores the most recently removed pair and returns it, or null when nothing was removed.</summary>
    public (int A, int B)? Undo()
    {
        if (_history.Count == 0) return null;
        var pair = _history.Pop();
        _removed[pair.A] = _removed[pair.B] = false;
        RemainingCount += 2;
        SelectedIndex = null;
        return pair;
    }

    /// <summary>One pair of free matching tiles (<see cref="TileKinds.Matches"/>), or null when no move exists.</summary>
    public (int A, int B)? FindAvailablePair()
    {
        var firstFreeByKind = new Dictionary<int, int>();
        for (int i = 0; i < _positions.Length; i++)
        {
            if (!IsFree(i)) continue;
            int group = TileKinds.MatchGroup(_kinds[i]);
            if (firstFreeByKind.TryGetValue(group, out var other)) return (other, i);
            firstFreeByKind[group] = i;
        }
        return null;
    }

    /// <summary>Number of distinct matching pairs among the free tiles.</summary>
    public int AvailableMoveCount
    {
        get
        {
            var freeByKind = new Dictionary<int, int>();
            for (int i = 0; i < _positions.Length; i++)
                if (IsFree(i)) freeByKind[TileKinds.MatchGroup(_kinds[i])] = freeByKind.GetValueOrDefault(TileKinds.MatchGroup(_kinds[i])) + 1;
            return freeByKind.Values.Sum(c => c * (c - 1) / 2);
        }
    }

    /// <summary>
    /// Re-deals the faces of the remaining tiles among their positions so the rest is solvable, and returns a
    /// solution. Returns null and leaves faces unchanged when no solvable re-deal exists for the remaining shape.
    /// Undo history is kept: removed tiles keep their faces.
    /// </summary>
    public IReadOnlyList<(int A, int B)>? Shuffle(Random random)
    {
        if (!TryRedeal(random, out var remaining, out var kinds, out var solution)) return null;
        foreach (var i in remaining) _kinds[i] = kinds[i];
        SelectedIndex = null;
        return solution;
    }

    /// <summary>
    /// Whether the player has a move, has won, or is stuck; when stuck, also whether <see cref="Shuffle"/> can
    /// help. Tries a re-deal to answer that but leaves faces unchanged.
    /// </summary>
    public MoveState GetMoveState(Random random)
    {
        if (IsWon) return MoveState.Won;
        if (FindAvailablePair() != null) return MoveState.HasMoves;
        return TryRedeal(random, out _, out _, out _) ? MoveState.NoMovesCanShuffle : MoveState.NoMovesCannotShuffle;
    }

    private bool TryRedeal(Random random, out int[] remaining, out int[] kinds, out IReadOnlyList<(int A, int B)> solution)
    {
        remaining = Enumerable.Range(0, _positions.Length).Where(i => !_removed[i]).ToArray();
        // Sorting keeps each match group contiguous (flowers 34-37, seasons 38-41), so neighbors pair up within a group.
        var pairKinds = remaining.Select(i => _kinds[i]).Order().Chunk(2).Select(c => (c[0], c[1])).ToList();
        return DealGenerator.TryDeal(_positions, remaining, pairKinds, random, DealGenerator.DefaultAttempts, out kinds, out solution);
    }
}
