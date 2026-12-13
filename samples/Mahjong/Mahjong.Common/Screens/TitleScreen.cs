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
        // Automation-mode view (no-op without --frb-auto): Play button center in canvas units.
        var play = gum.PlayButton.Visual;
        Engine.RegisterStateProvider("buttons", () => new[]
        {
            new { play.Name, X = play.AbsoluteLeft + play.GetAbsoluteWidth() / 2, Y = play.AbsoluteTop + play.GetAbsoluteHeight() / 2 },
        });
    }
}
