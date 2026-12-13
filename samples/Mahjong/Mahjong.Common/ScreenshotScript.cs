using FlatRedBall2;
using Mahjong.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Mahjong;

/// <summary>
/// Diagnostic path: <c>--screenshot &lt;folder&gt;</c> saves back-buffer PNGs of the title screen, a game in
/// progress at the opening zoom (three matches made, one tile selected, a hint shown), the same game fitted and
/// at max zoom on the selected tile, the window resized to the other orientation (live relayout), the pause panel, then the win
/// overlay, and exits. <c>--level N</c> picks the level (1-based, default 1). At max zoom it also saves <c>faces.png</c>: every tile kind as baked in the atlas. <c>--window WxH</c> sets the starting window size. <c>--select N</c> selects tile index N when it is free.
/// </summary>
internal sealed class ScreenshotScript
{
    private const int SettleFrames = 30;
    private readonly string _folder;
    private int _step;
    private int _frame;

    private readonly int _level;
    private readonly int? _select;

    private ScreenshotScript(string folder, int level, int? select) => (_folder, _level, _select) = (folder, level, select);

    public static ScreenshotScript? FromArgs(string[] args)
    {
        if (OperatingSystem.IsBrowser()) return null;
        int i = Array.IndexOf(args, "--screenshot");
        if (i < 0 || i + 1 >= args.Length) return null;
        Directory.CreateDirectory(args[i + 1]);
        int l = Array.IndexOf(args, "--level");
        int level = l >= 0 && l + 1 < args.Length && int.TryParse(args[l + 1], out int n) ? n - 1 : 0;
        int t = Array.IndexOf(args, "--select");
        int? select = t >= 0 && t + 1 < args.Length && int.TryParse(args[t + 1], out int s) ? s : null;
        return new ScreenshotScript(args[i + 1], level, select);
    }

    /// <summary>The <c>--window WxH</c> size, or null.</summary>
    public static (int Width, int Height)? WindowSize(string[] args)
    {
        int i = Array.IndexOf(args, "--window");
        if (i < 0 || i + 1 >= args.Length) return null;
        var parts = args[i + 1].Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) ? (w, h) : null;
    }

    public void AfterDraw(Game game)
    {
        var engine = FlatRedBallService.Default;
        if (++_frame < SettleFrames) return;
        _frame = 0;
        switch (_step++)
        {
            case 0:
                Save(game, "title.png");
                engine.CurrentScreen.MoveToScreen<GameScreen>(s => (s.Seed, s.Level) = (12345, _level));
                break;
            case 1:
                if (engine.CurrentScreen is GameScreen game1)
                {
                    for (int m = 0; m < 3; m++)
                    {
                        var (a, b) = game1.Deal.Solution[m];
                        game1.TapTile(a);
                        game1.TapTile(b);
                    }
                    // Select a free tile outside the hinted pair so both highlights show. Prefer one with tiles
                    // drawn over its edges (a higher layer beside it, the row below it), to show the outline on top.
                    var board = game1.Board;
                    var hint = board.FindAvailablePair();
                    var select = Enumerable.Range(0, board.Count)
                        .Where(i => board.IsFree(i) && i != hint?.A && i != hint?.B)
                        .OrderByDescending(i => Enumerable.Range(0, board.Count).Count(j => j != i && !board.IsRemoved(j)
                            && Math.Abs(board.GetPosition(j).X - board.GetPosition(i).X) <= 2
                            && board.GetPosition(j).Y - board.GetPosition(i).Y is >= 0 and <= 2
                            && board.GetPosition(j).Layer >= board.GetPosition(i).Layer))
                        .First();
                    if (_select is int chosen && board.IsFree(chosen)) select = chosen;
                    game1.TapTile(select);
                    game1.ShowHint();
                }
                break;
            case 2:
                Save(game, "game.png");
                (engine.CurrentScreen as GameScreen)?.FitBoard();
                break;
            case 3:
                Save(game, "fit.png");
                if (engine.CurrentScreen is GameScreen game2 && game2.Board.SelectedIndex is int selected)
                    game2.ZoomBy(100, game2.TileCenter(selected));
                break;
            case 4:
                Save(game, "zoomed.png");
                if (engine.CurrentScreen is GameScreen game3) SaveFaceSheet(game, game3.Atlas, "faces.png");
                // Swap the window to the other orientation; the next shot shows the live relayout.
                var pp = game.GraphicsDevice.PresentationParameters;
                ((Game1)game).ResizeWindow(pp.BackBufferHeight, pp.BackBufferWidth);
                break;
            case 5:
                Save(game, "resized.png");
                if (engine.CurrentScreen is GameScreen game4) game4.ShowPause(true);
                break;
            case 6:
                Save(game, "pause.png");
                if (engine.CurrentScreen is GameScreen game5)
                {
                    game5.ShowPause(false);
                    game5.PlayOutSolution();
                }
                break;
            case 7:
                Save(game, "win.png");
                game.Exit();
                break;
        }
    }

    // Every kind's body and face from the atlas, 7 to a row, at the atlas's own pixel size.
    private void SaveFaceSheet(Game game, Rendering.TileAtlas atlas, string name)
    {
        const int columns = 7;
        var layout = atlas.Layout;
        int cellW = layout.CellPixelWidth, cellH = layout.CellPixelHeight;
        int rows = (Logic.TileKinds.Count + columns - 1) / columns;
        var gd = game.GraphicsDevice;
        using var target = new RenderTarget2D(gd, cellW * columns, cellH * rows);
        using var batch = new SpriteBatch(gd);
        gd.SetRenderTarget(target);
        gd.Clear(new Color(0x2E, 0x6B, 0x4A));
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        var body = layout.GetCell(Rendering.TileAtlasLayout.BodyCell(Rendering.TileLook.None));
        for (int kind = 0; kind < Logic.TileKinds.Count; kind++)
        {
            var at = new Vector2(kind % columns * cellW, kind / columns * cellH);
            batch.Draw(atlas.Texture, at, body, Color.White);
            batch.Draw(atlas.Texture, at, layout.GetCell(Rendering.TileAtlasLayout.FaceCell(kind)), Color.White);
        }
        batch.End();
        gd.SetRenderTarget(null);
        using var stream = File.Create(Path.Combine(_folder, name));
        target.SaveAsPng(stream, target.Width, target.Height);
    }

    private void Save(Game game, string name)
    {
        var gd = game.GraphicsDevice;
        int w = gd.PresentationParameters.BackBufferWidth, h = gd.PresentationParameters.BackBufferHeight;
        var data = new Color[w * h];
        gd.GetBackBufferData(data);
        using var texture = new Texture2D(gd, w, h);
        texture.SetData(data);
        using var stream = File.Create(Path.Combine(_folder, name));
        texture.SaveAsPng(stream, w, h);
    }
}
