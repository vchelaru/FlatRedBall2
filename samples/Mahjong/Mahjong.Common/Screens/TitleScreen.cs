using FlatRedBall2;

namespace Mahjong.Screens;

public class TitleScreen : Screen
{
    public override void CustomInitialize()
    {
        Camera.BackgroundColor = GameScreen.FeltColor;
        var gum = new TitleScreenGum();
        gum.PlayButton.Click += (_, _) => MoveToScreen<GameScreen>();
        Add(gum);
    }
}
