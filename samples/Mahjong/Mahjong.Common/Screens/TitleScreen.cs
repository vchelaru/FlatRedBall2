using FlatRedBall2;
using Gum.Wireframe;
using Mahjong.Logic;

namespace Mahjong.Screens;

public class TitleScreen : Screen
{
    private int _level;
    private Rendering.PixelTextSizer _textSizer = null!;

    public override void CustomInitialize()
    {
        Camera.BackgroundColor = GameScreen.LetterboxFelt;
        // Fonts are built once, at the pixel size PixelTextSizer picks, not first at the design size.
        Engine.StartupTiming.BeginPhase("Title Gum and fonts");
        GraphicalUiElement.IsAllLayoutSuspended = true;
        var gum = new TitleScreenGum();
        // Fanned tiles: one of dots, the red dragon, one of bamboo.
        TileFaces.Apply(gum.TileLeft, 0);
        TileFaces.Apply(gum.TileCenter, TileKinds.Count - 3);
        TileFaces.Apply(gum.TileRight, 9);
        _textSizer = new Rendering.PixelTextSizer(gum.Visual);
        _textSizer.Update(Camera.PixelsPerUnit);
        GraphicalUiElement.IsAllLayoutSuspended = false;
        gum.Visual.UpdateFontRecursive();
        gum.Visual.UpdateLayout();
        Engine.StartupTiming.EndPhase();
        _ = LoadProgressAsync();
        gum.PlayButton.Click += (_, _) => MoveToScreen<GameScreen>(s => s.Level = _level);
        Add(gum);
        // Automation-mode view (no-op without --frb-auto): Play button center in canvas units.
        var play = gum.PlayButton.Visual;
        Engine.RegisterStateProvider("buttons", () => new[]
        {
            new { play.Name, X = play.AbsoluteLeft + play.GetAbsoluteWidth() / 2, Y = play.AbsoluteTop + play.GetAbsoluteHeight() / 2 },
        });
    }

    // Play starts at the saved level. The read is async (web storage is), but it finishes long before a click.
    public override void CustomActivity(FrameTime time) => _textSizer.Update(Camera.PixelsPerUnit);

    private async Task LoadProgressAsync()
    {
        try { _level = Levels.ParseProgress(await Engine.Storage.ReadTextAsync(Levels.ProgressKey)); }
        catch (Exception e) when (e is FlatRedBall2.IO.StorageException or InvalidOperationException) { }
    }
}
