namespace FlatRedBall2.Input;

// The window operations relative mouse mode needs. The engine supplies a Game-backed one on
// platforms that can warp the mouse; tests supply a fake.
internal interface ICursorWindow
{
    bool IsMouseVisible { get; set; }

    // Moves the system mouse to client-area pixel coordinates.
    void WarpMouse(int x, int y);
}

internal sealed class GameCursorWindow : ICursorWindow
{
    private readonly Microsoft.Xna.Framework.Game _game;

    internal GameCursorWindow(Microsoft.Xna.Framework.Game game) => _game = game;

    public bool IsMouseVisible
    {
        get => _game.IsMouseVisible;
        set => _game.IsMouseVisible = value;
    }

    public void WarpMouse(int x, int y) => Microsoft.Xna.Framework.Input.Mouse.SetPosition(x, y);
}
