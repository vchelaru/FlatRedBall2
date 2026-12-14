using FlatRedBall2;
using FlatRedBall2.Rendering;
using Mahjong.Components;
using Mahjong.Diagnostics;
using Mahjong.Entities;
using Mahjong.Logic;
using Mahjong.Rendering;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong.Screens;

public class GameScreen : Screen
{
    /// <summary>Behind the felt gradient; only shows in letterbox bars.</summary>
    public static readonly Color LetterboxFelt = new(0x13, 0x4D, 0x33);

    private Factory<Tile> _tileFactory = null!;
    private readonly List<Tile> _tiles = new();
    private Tuning _tuning = null!;
    private BoardGeometry _geometry = null!;
    private Board _board = null!;
    private Deal _deal = null!;
    private GameScreenGum _gum = null!;
    private (int A, int B)? _hint;
    private int _hoveredIndex = -1;
    private double _elapsedSeconds;
    private double _messageSecondsLeft;
    private int _shownTiles = -1, _shownMoves = -1;

    /// <summary>Deal seed; null picks one from the engine's random. Set through MoveToScreen's configure.</summary>
    public int? Seed { get; set; }
    /// <summary>0-based index into <see cref="Levels"/>. Set through MoveToScreen's configure.</summary>
    public int Level { get; set; }
    public int HintsUsed { get; private set; }
    public int ShufflesUsed { get; private set; }
    private Layer _boardLayer = null!;
    private Layer _outlineLayer = null!;
    private Layer _removingLayer = null!;
    private Factory<MatchBurst> _burstFactory = null!;
    private PixelTextSizer _textSizer = null!;

    // The pause panel's QR code opens the web build, so a player can carry the game to a phone.
    private const string PlayUrl = "https://vchelaru.github.io/FlatRedBall2/Mahjong/";
    private QrCodeSprite _playQr = null!;
    private FeltGum _felt = null!;
    private const float MinAtlasScale = 0.25f;
    private float _atlasScale;
    private TileAtlas _atlas = null!;

    /// <summary>The tile atlas at the current zoom, for <see cref="ScreenshotScript"/>'s face sheet.</summary>
    internal TileAtlas Atlas => _atlas;
    private float _iconScale;
    private BoardView? _view;
    private (int Width, int Height) _viewSize;
    private TapGesture _tap = null!;
    private bool _pressOnBoard, _tapReleased;
    private (System.Numerics.Vector2 Mid, float Distance)? _pinch;
    private System.Numerics.Vector2 _lastScreen;
    private int _lastTouchCount;
    private const float ZoomSettleSeconds = 0.15f;
    private float _zoomSettleSeconds;
    private (Gum.Wireframe.GraphicalUiElement Art, HudIcon Icon)[] _iconArts = [];
    public Board Board => _board;
    public Deal Deal => _deal;

    public override void CustomInitialize()
    {
        Camera.BackgroundColor = LetterboxFelt;
        // The felt and the HUD are screen space: board zoom never moves or scales them.
        var background = new Layer("Background") { IsScreenSpace = true };
        var board = _boardLayer = new Layer("Board");
        // Selected, hinted and hovered outlines draw above the whole board, so stacked neighbors never cover them.
        var outlines = _outlineLayer = new Layer("Outlines");
        // A matched pair and its burst draw above every outline for the whole removal.
        var removing = _removingLayer = new Layer("Removing");
        var hud = new Layer("Hud") { IsScreenSpace = true };
        Layers.AddRange([background, board, outlines, removing, hud]);
        Add(_felt = new FeltGum(), background);
        var timing = Engine.StartupTiming;
        timing.BeginPhase("Tuning, layout, deal");
        _tuning = Tuning.Load();
        _tap = new TapGesture(_tuning.TapSlopPoints);
        using (var reader = new StreamReader(FlatRedBall2.IO.TitleContent.OpenStream(Levels.LayoutPath(Level))))
        {
            var layout = LayoutFile.Parse(reader.ReadToEnd());
            Seed ??= Engine.Random.Next();
            _deal = DealGenerator.Generate(layout.Positions, Seed.Value);
            _board = new Board(layout.Positions, _deal.Kinds);
        }

        timing.EndPhase();

        _tileFactory = new Factory<Tile>(this);
        _burstFactory = new Factory<MatchBurst>(this);
        using (timing.Phase("Create tiles")) CreateTiles();

        // Fonts are built once, at the pixel size PixelTextSizer picks, not first at the design size.
        timing.BeginPhase("GameScreenGum and fonts");
        Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = true;
        _gum = new GameScreenGum();
        _gum.HintButton.Click += (_, _) => ShowHint();
        _gum.UndoButton.Click += (_, _) => Undo();
        _gum.ShuffleButton.Click += (_, _) => Shuffle("Shuffled");
        WirePause();
        _playQr = new QrCodeSprite(_gum.PauseOverlay.QrCode, PlayUrl);
        WireSettings();
        _gum.WinOverlay.MenuButton.Click += (_, _) => MoveToScreen<TitleScreen>();
        _gum.LevelText.Text = $"Level {Level + 1}";
        int level = Level, nextLevel = Levels.Next(Level);
        _gum.WinOverlay.ReplayButton.Text = nextLevel == 0 ? "Level 1" : "Next level";
        _gum.WinOverlay.ReplayButton.Click += (_, _) => this.RestartScreen(s => { s.Seed = null; s.Level = nextLevel; });
        int dealSeed = Seed.Value;
        _gum.NoMovesOverlay.ShuffleButton.Click += (_, _) => Shuffle("Shuffled");
        _gum.NoMovesOverlay.UndoButton.Click += (_, _) => Undo();
        _gum.NoMovesOverlay.RestartButton.Click += (_, _) => this.RestartScreen(s => { s.Seed = dealSeed; s.Level = level; });
        Add(_gum, hud);
        _textSizer = new PixelTextSizer(_gum.Visual);
        _textSizer.Update(HudScale);
        Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = false;
        _gum.Visual.UpdateFontRecursive();
        _gum.Visual.UpdateLayout();
        // The icon atlas renders the icon arts, which need the layout just resumed.
        DrawIcons();
        _iconArts = IconArts();
        timing.EndPhase();

        // The atlas is baked at the opening zoom, so the board doesn't re-bake it once the first frame fits the view.
        ResetView();
        using (timing.Phase("Tile atlas"))
        {
            var atlas = GetAtlas();
            foreach (var tile in _tiles)
            {
                tile.UseAtlas(atlas);
                tile.SetKind(_board.GetKind(tile.Index));
            }
        }

        RefreshTiles();
        // Automation-mode view of the board (no-op without --frb-auto), so a driver can play by clicking.
        Engine.RegisterStateProvider("board", () => new
        {
            Seed = Seed ?? -1,
            Level,
            Remaining = _board.RemainingCount,
            Prompt = _gum.NoMovesOverlay.IsVisible ? _gum.NoMovesOverlay.ShuffleAvailabilityState?.ToString() : null,
            Won = _board.IsWon,
            Paused = _gum.PauseOverlay.IsVisible,
            Elapsed = _elapsedSeconds,
            Moves = _board.AvailableMoveCount,
            Selected = _board.SelectedIndex ?? -1,
            Tiles = _tiles.Select(t => new
            {
                t.Index, Kind = _board.GetKind(t.Index), Free = _board.IsFree(t.Index), Removed = _board.IsRemoved(t.Index),
                CenterX = t.RestX + _geometry.TileWidth / 2, CenterY = t.RestY - _geometry.TileHeight / 2,
            }).ToArray(),
        });
        var noMoves = _gum.NoMovesOverlay;
        (string Name, Gum.Forms.Controls.FrameworkElement Button)[] automationButtons =
        [
            ("PauseButton", _gum.PauseButton), ("SettingsButton", _gum.SettingsButton), ("HintButton", _gum.HintButton),
            ("UndoButton", _gum.UndoButton), ("ShuffleButton", _gum.ShuffleButton),
            ("ReplayButton", _gum.WinOverlay.ReplayButton), ("MenuButton", _gum.WinOverlay.MenuButton),
            ("NoMoves.ShuffleButton", noMoves.ShuffleButton), ("NoMoves.UndoButton", noMoves.UndoButton),
            ("NoMoves.RestartButton", noMoves.RestartButton),
            ("Settings.PairsCheckBox", _gum.SettingsOverlay.PairsCheckBox), ("Settings.DimCheckBox", _gum.SettingsOverlay.DimCheckBox),
            ("Settings.DoneButton", _gum.SettingsOverlay.DoneButton),
            ("Pause.ResumeButton", _gum.PauseOverlay.ResumeButton), ("Pause.RestartButton", _gum.PauseOverlay.RestartButton),
            ("Pause.QuitButton", _gum.PauseOverlay.QuitButton),
        ];
        Engine.RegisterStateProvider("buttons", () => automationButtons.Select(b => new
        {
            b.Name,
            X = b.Button.Visual.AbsoluteLeft + b.Button.Visual.GetAbsoluteWidth() / 2,
            Y = b.Button.Visual.AbsoluteTop + b.Button.Visual.GetAbsoluteHeight() / 2,
        }).ToArray());
        // Content edits rebuild the board with the same deal; progress restarts.
        int seed = Seed.Value;
        if (DiagnosticHideGroup != null) HideForDiagnostics(DiagnosticHideGroup);
        WatchContentDirectory("Content", _ =>
        {
            TileAtlas.Invalidate();
            IconAtlas.Invalidate();
            this.RestartScreen(s => { s.Seed = seed; s.Level = level; });
        });
    }


    private void CreateTiles()
    {
        var positions = Enumerable.Range(0, _board.Count).Select(_board.GetPosition).ToList();
        _geometry = new BoardGeometry(positions, _tuning.BoardWidth, _tuning.BoardMaxHeight,
            _tuning.TileAspect, _tuning.LayerLiftRatio, _tuning.BoardOffsetY);
        int topLayer = positions.Max(p => p.Layer);

        for (int i = 0; i < _board.Count; i++)
        {
            var p = positions[i];
            int index = i;
            var tile = _tileFactory.Create(t => t.Index = index);
            tile.Layer = _boardLayer;
            tile.OutlineLayer = _outlineLayer;
            (tile.RestX, tile.RestY) = _geometry.TopLeft(p);
            tile.X = tile.RestX;
            tile.Y = tile.RestY;
            // Draw order: layer, then row (top row first, so lower rows cover the band above), then column.
            tile.Z = p.Layer * 10000 + p.Y * 100 + p.X;
            tile.Shade = BoardGeometry.LayerShade(p.Layer, topLayer, _tuning.LayerShadeStep);
            // Left and bottom edges on whole pixels, so the atlas is sampled 1:1 and stays sharp.
            foreach (var sprite in tile.Sprites) Camera.SnappedSprites.Add(sprite);
            _tiles.Add(tile);
        }
    }

    private (Gum.Wireframe.GraphicalUiElement Art, HudIcon Icon)[] IconArts() =>
    [
        (_gum.PauseButton.IconArt, HudIcon.Pause), (_gum.SettingsButton.IconArt, HudIcon.Settings),
        (_gum.HintButton.IconArt, HudIcon.Hint), (_gum.UndoButton.IconArt, HudIcon.Undo),
        (_gum.ShuffleButton.IconArt, HudIcon.Shuffle),
    ];

    private void DrawIcons()
    {
        var arts = IconArts();
        var atlas = IconAtlas.GetOrCreate(Engine.GraphicsDevice,
            arts.Select(a => (a.Icon, Icons.DrawnSize(a.Art.Width))).ToArray(), _iconScale = Math.Max(MinAtlasScale, HudScale));
        foreach (var (art, icon) in arts) Icons.Draw(art, icon, atlas);
    }

    private TileAtlas GetAtlas()
    {
        _atlasScale = Math.Max(MinAtlasScale, Camera.PixelsPerUnit);
        return _atlas = TileAtlas.GetOrCreate(Engine.GraphicsDevice,
            _geometry.TileWidth - _tuning.TileGap, _geometry.TileHeight - _tuning.TileGap, _geometry.LayerLift, _tuning.BlockedDimAlpha, _atlasScale);
    }

    /// <summary>Screen pixels per world unit for the screen-space felt and HUD: the camera's, without board zoom.</summary>
    private float HudScale => Camera.PixelsPerUnit / Camera.Zoom;

    public override void CustomDestroy() => _playQr.Dispose();

    public override void CustomActivity(FrameTime time)
    {
        UpdateView(time);
        // The window was resized or the zoom changed: re-render the atlas at the new pixel size, once the
        // zoom has settled (until then the old atlas just draws scaled).
        _zoomSettleSeconds += time.DeltaSeconds;
        if (Math.Max(MinAtlasScale, Camera.PixelsPerUnit) != _atlasScale && _zoomSettleSeconds >= ZoomSettleSeconds)
        {
            var atlas = GetAtlas();
            foreach (var tile in _tiles) tile.UseAtlas(atlas);
        }
        if (Math.Max(MinAtlasScale, HudScale) != _iconScale) DrawIcons();
        _textSizer.Update(HudScale);
        if (_gum.PauseOverlay.IsVisible) _playQr.Update(Engine.GraphicsDevice, HudScale);
        foreach (var (art, _) in _iconArts) Icons.SnapToPixels(art, _iconScale);

        if (!_board.IsWon && !_gum.PauseOverlay.IsVisible) _elapsedSeconds += time.DeltaSeconds;
        UpdatePauseOutsideTap();
        if (_messageSecondsLeft > 0)
        {
            _messageSecondsLeft -= time.DeltaSeconds;
            if (_messageSecondsLeft <= 0) _gum.MessageText.Text = "";
        }

        var cursor = Engine.Input.Cursor;
        var under = _board.IsWon || _gum.NoMovesOverlay.IsVisible || _gum.SettingsOverlay.IsVisible || _gum.PauseOverlay.IsVisible || _pressOnBoard && _tap.IsDragging
            ? null : TileUnder(cursor.WorldPosition);
        if (_tapReleased && under != null)
            TapTile(under);

        int hovered = under != null && _board.IsFree(under.Index) ? under.Index : -1;
        if (hovered != _hoveredIndex)
        {
            _hoveredIndex = hovered;
            RefreshTiles();
        }
    }

    /// <summary>
    /// Board zoom and pan: wheel zoom and drag pan with the mouse, pinch and drag with touch. Sets
    /// <see cref="_tapReleased"/> when a press on the board ended as a tap rather than a drag or pinch.
    /// </summary>
    private void UpdateView(FrameTime time)
    {
        if (_view == null || (Camera.OrthogonalWidth, Camera.OrthogonalHeight) != _viewSize) ResetView();
        _view!.MaxZoom = _tuning.MaxZoomTilePoints / (_geometry.TileWidth * HudScale);
        float zoomBefore = _view.Zoom;

        var cursor = Engine.Input.Cursor;
        var screen = cursor.ScreenPosition;
        // A HUD control under the cursor takes the press; the full-screen Gum root itself does not count.
        bool blocked = _board.IsWon || _gum.NoMovesOverlay.IsVisible || _gum.SettingsOverlay.IsVisible || _gum.PauseOverlay.IsVisible
            || Gum.Forms.FormsUtilities.Cursor?.WindowOver is { } over && over != _gum.Visual;
        _tapReleased = false;

        var touches = ReadTouches();
        if (touches.Count >= 2 && !blocked)
        {
            var mid = (touches[0] + touches[1]) / 2;
            float distance = System.Numerics.Vector2.Distance(touches[0], touches[1]);
            if (_pinch is { } last && last.Distance > 0)
            {
                var pan = Camera.ScreenToWorld(last.Mid) - Camera.ScreenToWorld(mid);
                _view.Pan(pan.X, pan.Y);
                _view.ZoomAt(distance / last.Distance, Camera.ScreenToWorld(mid) + pan);
            }
            _pinch = (mid, distance);
            _tap.Cancel();
        }
        else
        {
            _pinch = null;
        }

        if (cursor.PrimaryPressed)
        {
            _pressOnBoard = !blocked;
            if (_pressOnBoard) _tap.Press(screen);
        }
        else if (cursor.PrimaryDown && _pressOnBoard)
        {
            _tap.Move(screen);
            // A finger lifting or landing moves the primary point between fingers: no pan for that frame.
            if (_tap.IsDragging && _pinch == null && touches.Count == _lastTouchCount)
            {
                var pan = Camera.ScreenToWorld(_lastScreen) - Camera.ScreenToWorld(screen);
                _view.Pan(pan.X, pan.Y);
            }
        }
        else if (!cursor.PrimaryDown && _pressOnBoard)
        {
            _tapReleased = _tap.Release();
            _pressOnBoard = false;
        }

        if (cursor.ScrollWheelDelta != 0 && !blocked)
            _view.ZoomAt(MathF.Pow(_tuning.WheelZoomStep, MathF.Sign(cursor.ScrollWheelDelta)), cursor.WorldPosition);

        _lastScreen = screen;
        _lastTouchCount = touches.Count;
        if (_view.Zoom != zoomBefore) _zoomSettleSeconds = 0;
        Camera.Zoom = _view.Zoom;
        Camera.X = _view.X;
        Camera.Y = _view.Y;
    }

    // Open fitted when fitted tiles are readable, else zoomed in on the free tiles' center with the board running
    // past the edges. A resize or rotation lands here too, re-fitting to the new play area.
    private void ResetView()
    {
        _viewSize = (Camera.OrthogonalWidth, Camera.OrthogonalHeight);
        _view = CreateView();
        _view.MaxZoom = _tuning.MaxZoomTilePoints / (_geometry.TileWidth * HudScale);
        float fitTilePoints = _geometry.TileWidth * HudScale * _view.FitZoom;
        _view.Show(ScreenLayout.StartZoom(_view.FitZoom, fitTilePoints, _tuning.ReadableTilePoints, _tuning.StartZoomTilePoints),
            FreeTilesCenter());
        Camera.Zoom = _view.Zoom;
        Camera.X = _view.X;
        Camera.Y = _view.Y;
    }

    /// <summary>The board's drawn extent (tile faces, thickness bands and layer lift) plus the margin, fitted.</summary>
    private BoardView CreateView()
    {
        float left = float.MaxValue, right = float.MinValue, top = float.MinValue, bottom = float.MaxValue;
        foreach (var tile in _tiles)
        {
            left = MathF.Min(left, tile.RestX);
            right = MathF.Max(right, tile.RestX + _geometry.TileWidth);
            top = MathF.Max(top, tile.RestY);
            bottom = MathF.Min(bottom, tile.RestY - (_geometry.TileHeight - _tuning.TileGap));
        }
        float m = _tuning.BoardMargin;
        bool landscape = ScreenLayout.IsLandscape(Camera.OrthogonalWidth, Camera.OrthogonalHeight);
        _gum.OrientationState = landscape ? GameScreenGum.Orientation.Landscape : GameScreenGum.Orientation.Portrait;
        var view = new BoardView(new BoardRect(left - m, bottom - m, right + m, top + m), Camera.OrthogonalWidth,
            Camera.OrthogonalHeight, ScreenLayout.Insets(landscape, _tuning.PortraitHud, _tuning.LandscapeHud), maxZoom: 1);
        view.Fit();
        return view;
    }

    private System.Numerics.Vector2 FreeTilesCenter()
    {
        var free = _tiles.Where(t => !_board.IsRemoved(t.Index) && _board.IsFree(t.Index)).Select(t => TileCenter(t.Index)).ToList();
        return free.Count == 0 ? System.Numerics.Vector2.Zero : free.Aggregate((a, b) => a + b) / free.Count;
    }

    /// <summary>Shows the whole board.</summary>
    public void FitBoard()
    {
        _view?.Fit();
        _zoomSettleSeconds = 0;
    }

    /// <summary>Zooms the board by <paramref name="factor"/> about a world point, within the zoom limits.</summary>
    public void ZoomBy(float factor, System.Numerics.Vector2 worldFocus)
    {
        _view?.ZoomAt(factor, worldFocus);
        _zoomSettleSeconds = 0;
    }

    /// <summary>World-space center of a tile's face.</summary>
    public System.Numerics.Vector2 TileCenter(int index) =>
        new(_tiles[index].RestX + _geometry.TileWidth / 2, _tiles[index].RestY - _geometry.TileHeight / 2);

    private readonly List<System.Numerics.Vector2> _touches = new();

    private List<System.Numerics.Vector2> ReadTouches()
    {
        _touches.Clear();
        foreach (var touch in Microsoft.Xna.Framework.Input.Touch.TouchPanel.GetState())
        {
            if (touch.State != Microsoft.Xna.Framework.Input.Touch.TouchLocationState.Released)
                _touches.Add(new(touch.Position.X, touch.Position.Y));
        }
        return _touches;
    }

    private Tile? TileUnder(System.Numerics.Vector2 world)
    {
        Tile? best = null;
        foreach (var tile in _tiles)
        {
            if (_board.IsRemoved(tile.Index)) continue;
            bool inside = world.X >= tile.RestX && world.X <= tile.RestX + _geometry.TileWidth
                && world.Y <= tile.RestY && world.Y >= tile.RestY - _geometry.TileHeight;
            if (inside && (best == null || tile.Z > best.Z)) best = tile;
        }
        return best;
    }

    /// <summary>For a <see cref="Diagnostics.PerfScript"/> run: icons, hud, board or felt, hidden from the first frame.</summary>
    public string? DiagnosticHideGroup { get; set; }

    private void HideForDiagnostics(string group)
    {
        switch (group)
        {
            case "icons":
                foreach (var button in new[] { _gum.PauseButton.IconArt, _gum.SettingsButton.IconArt, _gum.HintButton.IconArt, _gum.UndoButton.IconArt, _gum.ShuffleButton.IconArt })
                    button.Visible = false;
                break;
            case "hud": _gum.IsVisible = false; break;
            case "board": foreach (var tile in _tiles) tile.IsVisible = false; break;
            case "felt": _felt.IsVisible = false; break;
        }
    }

    /// <summary>Taps a tile by board index, as a player would. Public for the screenshot script.</summary>
    public void TapTile(int index) => TapTile(_tiles[index]);

    private void TapTile(Tile tile)
    {
        var selectedBefore = _board.SelectedIndex;
        var result = _board.Tap(tile.Index);
        _hint = null;
        switch (result)
        {
            case TapResult.Blocked:
                tile.Shake(_tuning);
                break;
            case TapResult.Matched:
                PlayMatch(_tiles[selectedBefore!.Value], tile);
                _outlines.Clear();
                if (_board.IsWon) ShowWin();
                else UpdateNoMovesPrompt();
                break;
        }
        RefreshTiles();
    }

    // The pair flies together above the outlines and flares where it meets. Input stays live throughout.
    private void PlayMatch(Tile a, Tile b)
    {
        float w = _geometry.TileWidth, h = _geometry.TileHeight;
        var centerA = new System.Numerics.Vector2(a.RestX + w / 2, a.RestY - h / 2);
        var centerB = new System.Numerics.Vector2(b.RestX + w / 2, b.RestY - h / 2);
        a.PlayRemove(_tuning.MatchSeconds, _removingLayer, MatchAnimation.MeetTarget(centerA, centerB, w, h) - centerA);
        b.PlayRemove(_tuning.MatchSeconds, _removingLayer, MatchAnimation.MeetTarget(centerB, centerA, w, h) - centerB);
        var burst = _burstFactory.Create();
        burst.Layer = _removingLayer;
        (burst.X, burst.Y) = ((centerA.X + centerB.X) / 2, (centerA.Y + centerB.Y) / 2);
        // Above both tiles (their Z tops out near 10000 per layer).
        burst.Z = 100000;
        burst.Play(w, _tuning.MatchSeconds);
    }

    public void ShowHint()
    {
        if (_board.IsWon) return;
        _hint = _board.FindAvailablePair();
        if (_hint != null) HintsUsed++;
        RefreshTiles();
    }

    private void Undo()
    {
        if (_board.IsWon || _board.Undo() is not (int a, int b)) return;
        _tiles[a].Restore();
        _tiles[b].Restore();
        _outlines.Clear();
        _hint = null;
        UpdateNoMovesPrompt();
        RefreshTiles();
    }

    /// <summary>Shows the no-moves prompt while the player is stuck, with Shuffle only when a re-deal can help.</summary>
    private void UpdateNoMovesPrompt()
    {
        var state = _board.GetMoveState(new Random(Engine.Random.Next()));
        var overlay = _gum.NoMovesOverlay;
        overlay.IsVisible = state is MoveState.NoMovesCanShuffle or MoveState.NoMovesCannotShuffle;
        if (overlay.IsVisible)
            overlay.ShuffleAvailabilityState = state == MoveState.NoMovesCanShuffle
                ? NoMovesOverlayGum.ShuffleAvailability.CanShuffle
                : NoMovesOverlayGum.ShuffleAvailability.CannotShuffle;
    }

    private void Shuffle(string message)
    {
        if (_board.IsWon) return;
        var solution = _board.Shuffle(new Random(Engine.Random.Next()));
        if (solution != null) ShufflesUsed++;
        if (solution == null)
        {
            // Only the HUD button gets here with no solvable re-deal; the prompt hides Shuffle in that case.
            ShowMessage("No solvable shuffle");
            return;
        }
        ShowMessage(message);
        foreach (var tile in _tiles)
            if (!_board.IsRemoved(tile.Index)) tile.SetKind(_board.GetKind(tile.Index));
        _hint = null;
        UpdateNoMovesPrompt();
        RefreshTiles();
    }

    private void ShowMessage(string text)
    {
        _gum.MessageText.Text = text;
        _messageSecondsLeft = _tuning.MessageSeconds;
    }

    private void ShowWin()
    {
        var t = TimeSpan.FromSeconds(_elapsedSeconds);
        _gum.WinOverlay.TimeValue.Text = $"{(int)t.TotalMinutes}:{t.Seconds:00}";
        _gum.WinOverlay.HintsValue.Text = HintsUsed.ToString();
        _gum.WinOverlay.ShufflesValue.Text = ShufflesUsed.ToString();
        if (Level == Levels.Count - 1) _gum.WinOverlay.TitleText.Text = "All levels clear";
        _gum.WinOverlay.IsVisible = true;
        _ = SaveProgressAsync(Levels.Next(Level));
    }

    private GameSettings _settings;
    private bool? _shownPairsSetting;

    // The gear opens the settings panel; each checkbox applies and saves at once.
    // The pause button opens a panel instead of leaving, so a stray tap never throws the game away.
    private void WirePause()
    {
        var pause = _gum.PauseOverlay;
        int seed = Seed!.Value, level = Level;
        _gum.PauseButton.Click += (_, _) => pause.IsVisible = true;
        pause.ResumeButton.Click += (_, _) => pause.IsVisible = false;
        pause.RestartButton.Click += (_, _) => this.RestartScreen(s => { s.Seed = seed; s.Level = level; });
        pause.QuitButton.Click += (_, _) => MoveToScreen<TitleScreen>();
    }

    private bool _pausePressOutside;

    // A tap that starts and ends outside the pause card closes the panel, like Resume.
    private void UpdatePauseOutsideTap()
    {
        var pause = _gum.PauseOverlay;
        if (!pause.IsVisible) { _pausePressOutside = false; return; }
        var cursor = Engine.Input.Cursor;
        if (cursor.PrimaryPressed) _pausePressOutside = !IsOverPauseCard(cursor.ScreenPosition);
        else if (!cursor.PrimaryDown && _pausePressOutside)
        {
            _pausePressOutside = false;
            if (!IsOverPauseCard(cursor.ScreenPosition)) pause.IsVisible = false;
        }
    }

    private bool IsOverPauseCard(System.Numerics.Vector2 screen)
    {
        var card = _gum.PauseOverlay.Card;
        // Gum's canvas is the camera's zoom-1 extents; window pixels map to it by the HUD scale.
        float x = screen.X / HudScale, y = screen.Y / HudScale;
        return x >= card.AbsoluteLeft && x <= card.AbsoluteLeft + card.GetAbsoluteWidth()
            && y >= card.AbsoluteTop && y <= card.AbsoluteTop + card.GetAbsoluteHeight();
    }

    private void WireSettings()
    {
        var panel = _gum.SettingsOverlay;
        _gum.SettingsButton.Click += (_, _) =>
        {
            panel.PairsCheckBox.IsChecked = _settings.ShowPairsAvailable;
            panel.DimCheckBox.IsChecked = _settings.DimBlockedTiles;
            panel.IsVisible = true;
        };
        panel.DoneButton.Click += (_, _) => panel.IsVisible = false;
        void Changed(object? sender, EventArgs e)
        {
            // Only the box that changed: opening the panel sets both boxes one at a time.
            var box = (Gum.Forms.Controls.CheckBox)sender!;
            var updated = box == panel.PairsCheckBox
                ? _settings with { ShowPairsAvailable = box.IsChecked == true }
                : _settings with { DimBlockedTiles = box.IsChecked == true };
            if (updated == _settings) return;
            _settings = updated;
            RefreshTiles();
            _ = SaveSettingsAsync(updated);
        }
        foreach (var box in new[] { panel.PairsCheckBox, panel.DimCheckBox })
        {
            box.Checked += Changed;
            box.Unchecked += Changed;
        }
        _ = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        try { _settings = GameSettings.Parse(await Engine.Storage.ReadTextAsync(GameSettings.StorageKey)); }
        catch (Exception e) when (e is FlatRedBall2.IO.StorageException or InvalidOperationException) { return; }
        RefreshTiles();
    }

    private async Task SaveSettingsAsync(GameSettings settings)
    {
        try { await Engine.Storage.WriteTextAsync(GameSettings.StorageKey, settings.Format()); }
        catch (Exception e) when (e is FlatRedBall2.IO.StorageException or InvalidOperationException) { }
    }

    // Fire and forget: a failed save only costs the player their place, so it must not stop the game.
    private async Task SaveProgressAsync(int level)
    {
        try { await Engine.Storage.WriteTextAsync(Levels.ProgressKey, Levels.FormatProgress(level)); }
        catch (Exception e) when (e is FlatRedBall2.IO.StorageException or InvalidOperationException) { }
    }

    // Each tile's visible outline, kept until a tile is removed or restored (shuffle moves no tiles).
    private readonly Dictionary<int, OutlineBox?> _outlines = new();

    /// <summary>
    /// The outline of the part of <paramref name="tile"/>'s face no later-drawn tile (face or side) covers, in
    /// tile-local units.
    /// </summary>
    private OutlineBox? OutlineOf(Tile tile)
    {
        if (_outlines.TryGetValue(tile.Index, out var cached)) return cached;
        float w = _atlas.FaceWidth, h = _atlas.FaceHeight;
        var covers = _tiles
            .Where(t => t.Z > tile.Z && !_board.IsRemoved(t.Index))
            .SelectMany(t => TileSilhouette.Rects(t.RestX - tile.RestX, t.RestY - tile.RestY, w, h, _atlas.Depth));
        return _outlines[tile.Index] = OutlineBox.Fit(new OutlineRect(0, -h, w, 0), covers);
    }

    private void RefreshTiles()
    {
        foreach (var tile in _tiles)
        {
            int i = tile.Index;
            if (_board.IsRemoved(i)) continue;
            var look =
                _board.SelectedIndex == i ? TileLook.Selected
                : _hint is (int a, int b) && (a == i || b == i) ? TileLook.Hinted
                : _hoveredIndex == i ? TileLook.Hovered
                : TileLook.None;
            tile.SetLook(look, blocked: _settings.DimBlockedTiles && !_board.IsFree(i), look == TileLook.None ? null : OutlineOf(tile));
        }

        int moves = _board.AvailableMoveCount;
        if (_shownTiles != _board.RemainingCount || _shownMoves != moves || _shownPairsSetting != _settings.ShowPairsAvailable)
        {
            _shownTiles = _board.RemainingCount;
            _shownMoves = moves;
            _shownPairsSetting = _settings.ShowPairsAvailable;
            _gum.StatsText.Text = _settings.ShowPairsAvailable ? $"{_shownTiles} tiles \u00b7 {moves} pairs available" : $"{_shownTiles} tiles";
        }
    }

    /// <summary>Opens or closes the pause panel, for the screenshot script.</summary>
    public void ShowPause(bool visible) => _gum.PauseOverlay.IsVisible = visible;

    /// <summary>Plays the rest of the deal's known solution, for the screenshot script.</summary>
    public void PlayOutSolution()
    {
        if (_board.SelectedIndex is int selected) TapTile(selected);
        foreach (var (a, b) in _deal.Solution)
        {
            if (_board.IsRemoved(a)) continue;
            TapTile(a);
            TapTile(b);
        }
    }
}
