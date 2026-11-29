using FlatRedBall2.Math;
using System.Numerics;

namespace IGB4.Logic;

/// <summary>A cell that held a ball, and the ball's color index.</summary>
public readonly record struct GridBall(HexCoordinate Cell, int Color);

/// <summary>What a shot did when it attached to the grid.</summary>
public sealed class ShotResolution
{
    public HexCoordinate AttachedCell { get; init; }

    /// <summary>The same-color group, when it reached 3+ and was removed. Empty when the shot only attached.</summary>
    public List<GridBall> Matched { get; } = new();

    /// <summary>Balls that lost their connection to the top row after the match was removed.</summary>
    public List<GridBall> Unconnected { get; } = new();

    public bool IsMatch => Matched.Count > 0;
}

/// <summary>
/// Pointy-top hex grid of balls in grid-local space (cell (0,0) at the origin, Y up). Even rows hold
/// <see cref="Width"/> balls, odd rows sit half a ball to the right and hold one fewer, so both row
/// kinds fit between the same walls. Rows are added at the top with increasing index; the highest
/// row is the ceiling every other ball must connect to.
/// </summary>
public sealed class BallGrid
{
    private readonly Dictionary<HexCoordinate, int> _cells = new();

    public BallGrid(int width, float ballRadius)
    {
        Width = width;
        BallRadius = ballRadius;
        // Neighboring pointy-top centers are sqrt(3) * radius apart; balls touch at 2 * ballRadius.
        Layout = new HexGrid(2f * ballRadius / MathF.Sqrt(3f), HexOrientation.PointyTop, Vector2.Zero);
        RowHeight = MathF.Sqrt(3f) * ballRadius;
    }

    public int Width { get; }
    public float BallRadius { get; }
    public HexGrid Layout { get; }
    public float RowHeight { get; }

    /// <summary>Index of the highest row added so far. Its balls anchor the grid.</summary>
    public int TopRow { get; private set; } = int.MinValue;

    public IReadOnlyDictionary<HexCoordinate, int> Cells => _cells;

    public static HexCoordinate CellAt(int row, int column) => new(column - (row >> 1), row);

    public static int ColumnOf(HexCoordinate cell) => cell.Q + (cell.R >> 1);

    public int ColumnCount(int row) => (row & 1) == 0 ? Width : Width - 1;

    public bool IsInBounds(HexCoordinate cell)
    {
        int column = ColumnOf(cell);
        return column >= 0 && column < ColumnCount(cell.R);
    }

    public Vector2 GetLocalPosition(HexCoordinate cell) => Layout.GetCellCenter(cell);

    public bool TryGetColor(HexCoordinate cell, out int color) => _cells.TryGetValue(cell, out color);

    public void Set(HexCoordinate cell, int color)
    {
        _cells[cell] = color;
        if (cell.R > TopRow) TopRow = cell.R;
    }

    public void AddRow(int row, Func<int> nextColor)
    {
        for (int column = 0; column < ColumnCount(row); column++)
            Set(CellAt(row, column), nextColor());
        if (row > TopRow) TopRow = row;
    }

    /// <summary>True when a ball centered at <paramref name="localPosition"/> is within <paramref name="distance"/> of any grid ball's center.</summary>
    public bool AnyBallWithin(Vector2 localPosition, float distance)
    {
        float distanceSquared = distance * distance;
        foreach (var cell in _cells.Keys)
        {
            if (Vector2.DistanceSquared(GetLocalPosition(cell), localPosition) < distanceSquared)
                return true;
        }
        return false;
    }

    /// <summary>
    /// The empty in-bounds cell nearest to <paramref name="localPosition"/>, looking at the cell the
    /// position falls in and its neighbors. Null only if all of them are taken or out of bounds.
    /// </summary>
    public HexCoordinate? FindAttachCell(Vector2 localPosition)
    {
        var center = Layout.GetCellAt(localPosition);
        HexCoordinate? best = null;
        float bestDistance = float.MaxValue;

        void Consider(HexCoordinate cell)
        {
            if (!IsInBounds(cell) || _cells.ContainsKey(cell)) return;
            float distance = Vector2.DistanceSquared(GetLocalPosition(cell), localPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = cell;
            }
        }

        Consider(center);
        foreach (var neighbor in center.GetNeighbors())
            Consider(neighbor);
        return best;
    }

    /// <summary>
    /// Places a ball and, if it completes a same-color group of 3+, removes the group plus every
    /// ball that no longer connects to the top row.
    /// </summary>
    public ShotResolution Attach(HexCoordinate cell, int color)
    {
        Set(cell, color);
        var resolution = new ShotResolution { AttachedCell = cell };

        var group = FloodFill(cell, c => _cells.TryGetValue(c, out var other) && other == color);
        if (group.Count < 3)
            return resolution;

        foreach (var matched in group)
        {
            resolution.Matched.Add(new GridBall(matched, _cells[matched]));
            _cells.Remove(matched);
        }

        resolution.Unconnected.AddRange(RemoveUnconnected());
        return resolution;
    }

    /// <summary>Removes and returns every ball with no path of neighbors to a ball in <see cref="TopRow"/>.</summary>
    public List<GridBall> RemoveUnconnected()
    {
        var connected = new HashSet<HexCoordinate>();
        var frontier = new Queue<HexCoordinate>();
        foreach (var cell in _cells.Keys)
        {
            if (cell.R == TopRow && connected.Add(cell))
                frontier.Enqueue(cell);
        }
        while (frontier.Count > 0)
        {
            foreach (var neighbor in frontier.Dequeue().GetNeighbors())
            {
                if (_cells.ContainsKey(neighbor) && connected.Add(neighbor))
                    frontier.Enqueue(neighbor);
            }
        }

        var removed = new List<GridBall>();
        foreach (var (cell, color) in _cells)
        {
            if (!connected.Contains(cell))
                removed.Add(new GridBall(cell, color));
        }
        foreach (var ball in removed)
            _cells.Remove(ball.Cell);
        return removed;
    }

    private List<HexCoordinate> FloodFill(HexCoordinate start, Func<HexCoordinate, bool> include)
    {
        var visited = new HashSet<HexCoordinate> { start };
        var result = new List<HexCoordinate>();
        var frontier = new Queue<HexCoordinate>();
        frontier.Enqueue(start);
        while (frontier.Count > 0)
        {
            var cell = frontier.Dequeue();
            result.Add(cell);
            foreach (var neighbor in cell.GetNeighbors())
            {
                if (visited.Add(neighbor) && include(neighbor))
                    frontier.Enqueue(neighbor);
            }
        }
        return result;
    }
}
