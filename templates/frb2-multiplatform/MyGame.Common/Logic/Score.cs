namespace GameNamespace.Logic;

// Example of game logic kept free of engine types, so the Tests project covers it without a window.
public class Score
{
    public int Points { get; private set; }
    public int Best { get; private set; }

    public void Add(int points)
    {
        Points += points;
        Best = Math.Max(Best, Points);
    }

    public void Reset() => Points = 0;
}
