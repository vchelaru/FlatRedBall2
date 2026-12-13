using FlatRedBall2;
using Mahjong.Logic;

namespace Mahjong.Screens;

public class TitleScreen : Screen
{
    public override void CustomInitialize()
    {
        Camera.BackgroundColor = GameScreen.LetterboxFelt;
        var gum = new TitleScreenGum();
        // Fanned tiles: one of dots, the red dragon, one of bamboo.
        TileFaces.Apply(gum.TileLeft, 0);
        TileFaces.Apply(gum.TileCenter, TileKinds.Count - 3);
        TileFaces.Apply(gum.TileRight, 9);
        gum.PlayButton.Click += (_, _) => MoveToScreen<GameScreen>();
        Add(gum);
    }
}
