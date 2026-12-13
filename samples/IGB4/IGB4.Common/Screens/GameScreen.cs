using System.Numerics;
using FlatRedBall2;
using FlatRedBall2.Math;
using FlatRedBall2.Rendering;
using FlatRedBall2.Tweening;
using FlatRedBall.Glue.StateInterpolation;
using Gum.Forms.Controls;
using IGB4.Components;
using IGB4.Diagnostics;
using IGB4.Entities;
using IGB4.Logic;
using IGB4.Visuals;
using Microsoft.Xna.Framework.Input;
using Color = Microsoft.Xna.Framework.Color;

namespace IGB4.Screens;

/// <summary>
/// Hosts a <see cref="GameSimulation"/>: feeds it shooter commands on a fixed step, then mirrors its
/// state and events into entities and Gum. All game rules live in the simulation.
/// </summary>
public class GameScreen : Screen
{
    private const int DesignWidth = 540;
    private const int DesignHeight = 900;
    private const float ViewTop = DesignHeight / 2f;
    private const string PlayUrl = "https://vchelaru.github.io/FlatRedBall2/IGB4/";
    private const float ShooterY = -330f;
    private const float FieldBottomY = -378f;
    private const float FrameThickness = 14f;
    // Must match PlayfieldGum's Field height offset and PlayfieldFrameGum's band; the HUD pills sit in this band.
    private const float BottomFrameThickness = 62f;

    private GameTuning _tuning = null!;
    private GameSimulation _sim = null!;
    private float _stepAccumulator;
    private float _glintTimer;
    private float _lastGridOriginY;

    private BallAtlas _ballAtlas = null!;
    // In the pause menu, so one player can hand the game to another by showing their screen.
    private QrCodeSprite _playQr = null!;
    private Factory<Ball> _ballFactory = null!;
    private Factory<PopEffect> _popFactory = null!;
    private readonly List<Shooter> _shooters = new();
    private readonly List<AimGuide> _aimGuides = new();
    private readonly List<List<Ball>> _queues = new();
    private readonly Dictionary<HexCoordinate, Ball> _gridBalls = new();
    private readonly Dictionary<int, Ball> _shotBalls = new();
    private readonly List<ShooterCommand> _commands = new();
    // Seconds since each newly joined next-ball appeared; removed once it has grown in.
    private readonly Dictionary<Ball, float> _queueGrowAge = new();

    private HudGum _hud = null!;
    private GameOverGum _gameOver = null!;
    private PauseGum _pause = null!;
    private FrameworkElement? _openOverlay;
    private float _overlayOpenSeconds;
    private int _shownScore = -1;
    private float _shownMultiplier = -1f;
    private Layer _hudLayer = null!;
    private readonly List<ScorePopup> _popups = new();
    // ScorePopupGum's authored full sizes and outlines, in design units.
    private float _popupFontSize;
    private float _popupOutline;
    private float _tagFontSize;
    private float _tagOutline;

    private sealed class ScorePopup
    {
        public required ScorePopupGum Visual { get; init; }
        /// <summary>World position of the popped group the points came from.</summary>
        public required Vector2 Anchor { get; init; }
        public float Age { get; set; }
        public float Scale { get; set; } = 1f;
    }

    // Desktop --window WxH overrides the starting window size (phone-shaped screenshots).
    private static readonly (int Width, int Height) StartWindow =
        WindowSizeArg.Parse(Environment.GetCommandLineArgs()) ?? (DesignWidth, DesignHeight);

    public override DisplaySettings? PreferredDisplaySettings => new()
    {
        ResolutionWidth = DesignWidth,
        ResolutionHeight = DesignHeight,
        PreferredWindowWidth = StartWindow.Width,
        PreferredWindowHeight = StartWindow.Height,
        AllowUserResizing = true,
        // Ball sprites are scaled (next-ball line, pops) and sit between pixels; Point sampling makes them jagged.
        TextureFilterMode = TextureFilterMode.Linear,
    };

    private float VisualRadius => _tuning.BallRadius * _tuning.BallVisualScale;

    public override void CustomInitialize()
    {
        _tuning = GameTuning.Load();
        WatchContentDirectory("Content", _ => RestartScreen(RestartMode.HotReload));
        Camera.BackgroundColor = new Color(0x12, 0x18, 0x30);

        // One shooter today; the simulation and this screen both take a list.
        var shooterPositions = new[] { new Vector2(0f, ShooterY) };
        _sim = new GameSimulation(_tuning, Engine.Random.Next(), shooterPositions, ViewTop);
        _lastGridOriginY = _sim.GridOriginY;

        CreatePlayfield();
        _ballAtlas = new BallAtlas(Engine.GraphicsDevice, _tuning.ColorCount, VisualRadius * 2f);
        _ballAtlas.EnsureScale(Camera.PixelsPerUnit);
        _ballFactory = new Factory<Ball>(this);
        _popFactory = new Factory<PopEffect>(this);
        new Factory<PopParticle>(this);
        var guideFactory = new Factory<AimGuide>(this);
        var shooterFactory = new Factory<Shooter>(this);

        foreach (var state in _sim.Shooters)
        {
            var guide = guideFactory.Create();
            guide.X = state.Position.X;
            guide.Y = state.Position.Y;
            _aimGuides.Add(guide);

            var shooter = shooterFactory.Create(s =>
            {
                s.Tuning = _tuning;
                s.IsPointerOverUi = IsPointerOverPauseButton;
            });
            shooter.X = state.Position.X;
            shooter.Y = state.Position.Y;
            _shooters.Add(shooter);

            _queues.Add(state.Queue.Select(CreateBall).ToList());
            _commands.Add(default);
        }

        foreach (var (cell, color) in _sim.Grid.Cells)
            _gridBalls[cell] = CreateBall(color);

        CreateUi();
        if (FrameStatsProbe.Active is { } stats)
            stats.Counts = FrameStatsCounts;
        SyncVisuals(0f);
        // Hold the mouse during play so aiming doesn't stop at the window edge; menus turn it off.
        Engine.Input.Cursor.IsRelativeMode = true;
    }

    public override void CustomDestroy()
    {
        Engine.Input.Cursor.IsRelativeMode = false;
        _ballAtlas.Dispose();
        _playQr.Dispose();
    }

    private void CreatePlayfield()
    {
        float halfField = _tuning.GridWidth * _tuning.BallRadius;
        float top = ViewTop + 20f;
        float bottom = FieldBottomY - BottomFrameThickness;
        // First named layer: above the balls (default layer), below the HUD and menus.
        var frameLayer = new Layer("Frame");
        Layers.Add(frameLayer);
        var playfield = new Factory<Playfield>(this).Create(p => p.FrameLayer = frameLayer);
        playfield.Z = -1f;
        playfield.Y = (top + bottom) / 2f;
        playfield.SetSize((halfField + FrameThickness) * 2f, top - bottom);
    }

    private Ball CreateBall(int color)
    {
        var ball = _ballFactory.Create(b =>
        {
            b.Atlas = _ballAtlas;
            b.VisualRadius = VisualRadius;
        });
        ball.ColorIndex = color;
        return ball;
    }

    private void CreateUi()
    {
        _hudLayer = new Layer("HUD");
        var topLayer = new Layer("TopUI");
        Layers.Add(_hudLayer);
        Layers.Add(topLayer);

        _hud = new HudGum();
        Add(_hud, _hudLayer);
        // Touch has no Esc key. Tapping it again while paused resumes.
        _hud.PauseButton.Click += (_, _) =>
        {
            if (!_sim.IsGameOver) SetPaused(!IsPaused);
        };

        _gameOver = new GameOverGum { IsVisible = false };
        _gameOver.PlayAgainButton.Click += (_, _) => RestartScreen();
        Add(_gameOver, topLayer);

        _pause = new PauseGum { IsVisible = false };
        // The full-screen panel would swallow taps meant for the HUD pause button (tap again to resume).
        // Its own buttons still take clicks.
        _pause.Visual.HasEvents = false;
        _pause.ResumeButton.Click += (_, _) => SetPaused(false);
        _pause.RestartButton.Click += (_, _) => RestartScreen();
        Add(_pause, topLayer);
        _playQr = new QrCodeSprite(_pause.QrCode, PlayUrl);

        // Builds all popup rasters now; the first scoring shot would otherwise stall on them.
        var warm = new ScorePopupGum();
        _popupFontSize = warm.AmountText.FontSize;
        _popupOutline = warm.AmountText.OutlineThickness;
        _tagFontSize = warm.TagsText.FontSize;
        _tagOutline = warm.TagsText.OutlineThickness;
        ApplyPopupFonts(warm, ScorePopupPlacement.MaxPopScale);
        ApplyPopupFonts(new ScorePopupGum(), 1f);
    }

    public override void CustomActivity(FrameTime time)
    {
        RefreshBallAtlas();
        _playQr.Update(Engine.GraphicsDevice, Camera.PixelsPerUnit);
        HandlePauseToggle();
        UpdateOverlayInputGate(time);
        UpdateHud();

        // Screen activity keeps running while paused; the game must not.
        if (IsPaused) return;

        StepSimulation(time.DeltaSeconds);
        SyncVisuals(time.DeltaSeconds);
        UpdateScorePopups(time.DeltaSeconds);
    }

    // Re-renders the balls at the new size when the window is resized, so they stay pixel-sharp.
    private void RefreshBallAtlas()
    {
        if (!_ballAtlas.EnsureScale(Camera.PixelsPerUnit)) return;
        foreach (var ball in _ballFactory.Instances) ball.RefreshAtlas();
        foreach (var pop in _popFactory.Instances) pop.RefreshAtlas();
        foreach (var particle in Engine.GetFactory<PopParticle>().Instances) particle.RefreshAtlas();
    }

    // On the overlay the font is in screen pixels; see ScorePopupPlacement.OverlayFont for the two rasters.
    // Font setters re-resolve the font even for an equal value, so only changed values are written.
    private void ApplyPopupFonts(ScorePopupGum popup, float popScale)
    {
        ApplyPopupFont(popup.AmountText, popScale, _popupFontSize, _popupOutline);
        ApplyPopupFont(popup.TagsText, popScale, _tagFontSize, _tagOutline);
    }

    private void ApplyPopupFont(Gum.GueDeriving.TextRuntime text, float popScale, float fontSize, float outline)
    {
        var font = ScorePopupPlacement.OverlayFont(popScale, fontSize, outline, Camera.PixelsPerUnit);
        if (text.FontSize != font.FontSize) text.FontSize = font.FontSize;
        if (text.OutlineThickness != font.Outline) text.OutlineThickness = font.Outline;
        text.FontScale = font.FontScale;
    }

    private void SpawnScorePopup(ShotScore score, Vector2 anchor)
    {
        var visual = new ScorePopupGum();
        visual.AmountText.Text = $"+{score.Points:N0}";
        // Bank, split and combo lines under the points; hidden when the shot earned none, so the stack holds only the points.
        string tags = ShotBonus.Label(score.Tags, score.Combo);
        visual.TagsText.Text = tags;
        visual.TagsText.Visible = tags.Length > 0;
        var popup = new ScorePopup
        {
            Visual = visual,
            Anchor = anchor,
            // The tween's first setter call comes a frame later; start small so nothing draws full size first.
            Scale = _tuning.ScorePopupStartScale,
        };
        _popups.Add(popup);
        AddOverlay(visual);
        this.Tween(v => popup.Scale = v, _tuning.ScorePopupStartScale, 1f,
            TimeSpan.FromSeconds(_tuning.ScorePopupScaleInSeconds), InterpolationType.Elastic, Easing.Out);
        UpdateScorePopup(popup);
    }

    private void UpdateScorePopups(float deltaSeconds)
    {
        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            var popup = _popups[i];
            popup.Age += deltaSeconds;
            if (popup.Age >= _tuning.ScorePopupSeconds)
            {
                Remove(popup.Visual);
                _popups.RemoveAt(i);
                continue;
            }
            UpdateScorePopup(popup);
        }
    }

    private void UpdateScorePopup(ScorePopup popup)
    {
        // The popup's origin is its center, so scaling grows it in place.
        ApplyPopupFonts(popup.Visual, popup.Scale);
        // Converted every frame, not once, so the popup stays over its balls when the window resizes.
        var world = ScorePopupPlacement.WorldPositionAt(popup.Anchor, popup.Age, _tuning.ScorePopupSeconds, _tuning.ScorePopupRise);
        var backBuffer = Engine.GraphicsDevice.PresentationParameters;
        float pixelsPerUnit = Camera.PixelsPerUnit;
        var screen = ScorePopupPlacement.ViewportToBackBuffer(Camera.WorldToScreen(world),
            backBuffer.BackBufferWidth, backBuffer.BackBufferHeight,
            Camera.OrthogonalWidth * pixelsPerUnit, Camera.OrthogonalHeight * pixelsPerUnit);
        popup.Visual.Visual.X = screen.X;
        popup.Visual.Visual.Y = screen.Y;
        int alpha = (int)(255 * PopupFade.Alpha(popup.Age, _tuning.ScorePopupSeconds, _tuning.ScorePopupFadeSeconds));
        popup.Visual.AmountText.Alpha = alpha;
        popup.Visual.TagsText.Alpha = alpha;
    }

    private void StepSimulation(float deltaSeconds)
    {
        float step = _tuning.SimulationStepSeconds;
        // Cap the catch-up so a long hitch doesn't run hundreds of steps in one frame.
        _stepAccumulator = System.Math.Min(_stepAccumulator + deltaSeconds, step * 8f);
        while (_stepAccumulator >= step && !_sim.IsGameOver)
        {
            _stepAccumulator -= step;
            for (int i = 0; i < _shooters.Count; i++)
                _commands[i] = _shooters[i].TakeCommand();
            // diag=popframe: the probe plays, so pop timing runs without a person.
            if (PopFrameProbe.Active is { } probe)
                _commands[0] = probe.NextCommand(_tuning.AimClampDegrees * MathF.PI / 180f);
            else if (FrameStatsProbe.Active is { } stats)
                _commands[0] = stats.NextCommand(_sim, _tuning.AimClampDegrees * MathF.PI / 180f, _tuning.BallRadius);
            _sim.Step(step, _commands);
            foreach (var simEvent in _sim.Events)
                Apply(simEvent);
        }
    }

    private void Apply(SimEvent simEvent)
    {
        switch (simEvent)
        {
            case RowAdded added:
                foreach (var (cell, color) in _sim.Grid.Cells)
                {
                    if (cell.R == added.Row) _gridBalls[cell] = CreateBall(color);
                }
                break;
            case ShotFired fired:
                var queue = _queues[fired.Shot.ShooterIndex];
                _shotBalls[fired.Shot.Id] = queue[0];
                _queueGrowAge.Remove(queue[0]);
                queue.RemoveAt(0);
                var joined = CreateBall(_sim.Shooters[fired.Shot.ShooterIndex].Queue[^1]);
                queue.Add(joined);
                _queueGrowAge[joined] = 0f;
                break;
            case ShotLanded landed:
                var ball = _shotBalls[landed.Shot.Id];
                _shotBalls.Remove(landed.Shot.Id);
                _gridBalls[landed.Resolution.AttachedCell] = ball;
                if (landed.Score.Points > 0 && landed.Shot.ShooterIndex == 0)
                {
                    var popped = landed.Resolution.Matched.Select(m => _sim.ToWorld(m.Cell)).ToList();
                    SpawnScorePopup(landed.Score, ScorePopupPlacement.Anchor(popped));
                }
                if (landed.Resolution.IsMatch)
                {
                    PopFrameProbe.Active?.MarkPop();
                    PopRemoved(landed.Resolution, landed.Impact);
                }
                break;
            case ShotEscaped escaped:
                _shotBalls[escaped.Shot.Id].Destroy();
                _shotBalls.Remove(escaped.Shot.Id);
                break;
            case GameEnded:
                ShowGameOver();
                break;
        }
    }

    private void PopRemoved(ShotResolution resolution, Vector2 impact)
    {
        var removed = resolution.Matched.Concat(resolution.Unconnected).ToList();
        var positions = removed.Select(r => _sim.ToWorld(r.Cell)).ToList();
        var order = PopStagger.OrderFromImpact(positions, impact);
        var delays = PopStagger.Delays(order.Length, _tuning.PopFirstGapSeconds, _tuning.PopGapShrink, _tuning.PopMinGapSeconds);

        for (int i = 0; i < order.Length; i++)
        {
            var gone = removed[order[i]];
            _gridBalls[gone.Cell].Destroy();
            _gridBalls.Remove(gone.Cell);
            float delay = delays[i];
            var pop = _popFactory.Create(p =>
            {
                p.Delay = delay;
                p.ColorIndex = gone.Color;
                p.Atlas = _ballAtlas;
                p.Radius = VisualRadius;
                p.Tuning = _tuning;
            });
            pop.X = positions[order[i]].X;
            pop.Y = positions[order[i]].Y;
        }
    }

    private void SyncVisuals(float deltaSeconds)
    {
        float scrolled = _lastGridOriginY - _sim.GridOriginY;
        _lastGridOriginY = _sim.GridOriginY;
        foreach (var (cell, ball) in _gridBalls)
        {
            var position = _sim.ToWorld(cell);
            ball.X = position.X;
            ball.Y = position.Y;
            // The grid only scrolls vertically, so its balls can be crisp horizontally.
            ball.SnapDrawnX(Camera);
        }
        // Pops ride along with the grid they left.
        foreach (var pop in _popFactory.Instances)
            pop.Y -= scrolled;

        foreach (var shot in _sim.Shots)
        {
            var ball = _shotBalls[shot.Id];
            ball.X = shot.Position.X;
            ball.Y = shot.Position.Y;
        }

        for (int i = 0; i < _sim.Shooters.Count; i++)
        {
            var state = _sim.Shooters[i];
            _shooters[i].ShowAim(state.AimAngle);
            _aimGuides[i].SetPoints(AimMath.GuidePoints(state.Position, state.AimAngle, _tuning.AimGuideLength,
                _tuning.AimGuideDotSpacing, _sim.WallMinX, _sim.WallMaxX));
            PlaceQueue(i, state, deltaSeconds);
        }

        SpawnGlints(deltaSeconds);
    }

    private Vector2 QueueSlot(ShooterState shooter, int index)
    {
        if (index == 0) return shooter.Position;
        float firstX = shooter.Position.X - _tuning.ShooterRadius - _tuning.BallRadius * _tuning.NextBallScale - 10f;
        return new Vector2(firstX - (index - 1) * _tuning.NextBallSpacing, shooter.Position.Y + _tuning.NextBallOffsetY);
    }

    private void PlaceQueue(int index, ShooterState shooter, float deltaSeconds)
    {
        // The line slides one slot toward the shooter over the fire cooldown.
        float slide = _tuning.FireCooldownSeconds <= 0f ? 1f : 1f - shooter.Cooldown / _tuning.FireCooldownSeconds;
        var queue = _queues[index];
        for (int i = 0; i < queue.Count; i++)
        {
            var ball = queue[i];
            var position = Vector2.Lerp(QueueSlot(shooter, i + 1), QueueSlot(shooter, i), slide);
            ball.X = position.X;
            ball.Y = position.Y;
            float scale = NextBallLine.ScaleAt(i, slide, _tuning.NextBallScale);
            if (_queueGrowAge.TryGetValue(ball, out float age))
            {
                // Read before advancing, so the frame a ball joins draws it at size 0.
                scale *= NextBallLine.GrowIn(age, _tuning.NextBallGrowSeconds);
                if (age >= _tuning.NextBallGrowSeconds) _queueGrowAge.Remove(ball);
                else _queueGrowAge[ball] = age + deltaSeconds;
            }
            ball.VisualRadius = VisualRadius * scale;
        }
    }

    private void SpawnGlints(float deltaSeconds)
    {
        if (_gridBalls.Count == 0 || _tuning.GlintsPerSecond <= 0f) return;
        _glintTimer -= deltaSeconds;
        while (_glintTimer <= 0f)
        {
            _glintTimer += 1f / _tuning.GlintsPerSecond;
            // Cosmetic randomness: the engine's random is fine here, it never touches game state.
            var ball = _gridBalls.Values.ElementAt(Engine.Random.Next(_gridBalls.Count));
            if (ball.Y < ViewTop) ball.StartGlint();
        }
    }

    // diag=framestats: object counts that could grow as a game goes on.
    private string FrameStatsCounts() =>
        $"\"simSeconds\":{_sim.Speed.Elapsed:0},\"gridBalls\":{_gridBalls.Count},\"entities\":{Entities.Count}," +
        $"\"balls\":{_ballFactory.Instances.Count},\"pops\":{_popFactory.Instances.Count}," +
        $"\"particles\":{Engine.GetFactory<PopParticle>().Instances.Count},\"popups\":{_popups.Count}," +
        $"\"overlayGum\":{CountGum(OverlayRoot)},\"aimGum\":{_aimGuides.Sum(g => g.DotCount)}";

    private static int CountGum(RenderingLibrary.Graphics.IRenderableIpso visual)
    {
        int count = 1;
        foreach (var child in visual.Children) count += CountGum(child);
        return count;
    }

    private bool IsPointerOverPauseButton()
    {
        var target = _hud.PauseButton.Visual;
        for (var over = Gum.Forms.FormsUtilities.Cursor?.VisualOver as Gum.Wireframe.GraphicalUiElement; over != null; over = over.Parent as Gum.Wireframe.GraphicalUiElement)
        {
            if (over == target) return true;
        }
        return false;
    }

    private void HandlePauseToggle()
    {
        if (_sim.IsGameOver) return;
        bool toggle = Engine.Input.Keyboard.WasKeyPressed(Keys.Escape);
        for (int i = 0; i < 4; i++)
            toggle |= Engine.Input.GetGamepad(i).WasButtonJustPressed(Buttons.Start);
        if (toggle) SetPaused(!IsPaused);
    }

    public override void CustomFocusLost()
    {
        if (!_sim.IsGameOver && !IsPaused) SetPaused(true);
    }

    private void SetPaused(bool paused)
    {
        Engine.Input.Cursor.IsRelativeMode = !paused;
        // The overlay draws above the pause and game-over panels, so popups hide while either is up.
        foreach (var popup in _popups) popup.Visual.IsVisible = !paused;
        if (paused)
        {
            PauseThisScreen();
            OpenOverlay(_pause);
        }
        else
        {
            UnpauseThisScreen();
            _pause.IsVisible = false;
            _openOverlay = null;
        }
    }

    private IEnumerable<Button> OverlayButtons(FrameworkElement overlay) => overlay == _gameOver
        ? new Button[] { _gameOver.PlayAgainButton }
        : new Button[] { _pause.ResumeButton, _pause.RestartButton };

    private void OpenOverlay(FrameworkElement overlay)
    {
        overlay.IsVisible = true;
        _openOverlay = overlay;
        _overlayOpenSeconds = 0f;
        // Disabled until the input delay passes, so a held fire button can't click through.
        foreach (var button in OverlayButtons(overlay)) button.IsEnabled = false;
    }

    private void UpdateOverlayInputGate(FrameTime time)
    {
        if (_openOverlay == null || _overlayOpenSeconds >= _tuning.OverlayInputDelaySeconds) return;
        _overlayOpenSeconds += time.UnscaledDeltaSeconds;
        if (_overlayOpenSeconds < _tuning.OverlayInputDelaySeconds) return;

        var buttons = OverlayButtons(_openOverlay).ToList();
        foreach (var button in buttons) button.IsEnabled = true;
        buttons[0].IsFocused = true;
    }

    private void ShowGameOver()
    {
        // diag=popframe keeps playing until it has its sample of pops.
        if (PopFrameProbe.Active is { IsDone: false })
        {
            RestartScreen();
            return;
        }
        if (FrameStatsProbe.Active is { } stats)
        {
            stats.Restarts++;
            RestartScreen();
            return;
        }
        ShowGameOverOverlay();
    }

    private void ShowGameOverOverlay()
    {
        foreach (var popup in _popups) popup.Visual.IsVisible = false;
        Engine.Input.Cursor.IsRelativeMode = false;
        PauseThisScreen();
        var score = _sim.Shooters[0].Score;
        var survived = TimeSpan.FromSeconds(_sim.Speed.Elapsed);
        _gameOver.ScoreValue.Text = score.Score.ToString("N0");
        _gameOver.BestStreakValue.Text = score.BestStreak.ToString();
        _gameOver.BallsClearedValue.Text = score.BallsCleared.ToString("N0");
        _gameOver.TimeSurvivedValue.Text = $"{(int)survived.TotalMinutes}:{survived.Seconds:00}";
        OpenOverlay(_gameOver);
    }

#if DEBUG
    // Tuning aid: shows the live scroll speed (world units/s) while tuning igb4.tuning.json.
    private Gum.GueDeriving.TextRuntime? _scrollDebugText;
#endif

    private void UpdateHud()
    {
#if DEBUG
        if (_scrollDebugText == null)
        {
            _scrollDebugText = new Gum.GueDeriving.TextRuntime
            {
                X = 8, Y = 8, FontSize = 18,
                // A code-made TextRuntime defaults to a system font, which oversampling cannot rebuild on web.
                Font = "Fonts/LiberationSans-Regular.ttf",
            };
            Add(_scrollDebugText, _hudLayer);
        }
        _scrollDebugText.Text = $"scroll {_sim.Speed.Current:0.0}  t={_sim.Speed.Elapsed:0}s";
#endif

        var score = _sim.Shooters[0].Score;
        if (score.Score != _shownScore)
        {
            _shownScore = score.Score;
            _hud.ScoreText.Text = _shownScore.ToString("N0");
        }
        float multiplier = score.StreakMultiplier;
        if (multiplier != _shownMultiplier)
        {
            _shownMultiplier = multiplier;
            _hud.MultiplierText.Text = $"×{multiplier:0.0}";
        }
    }
}
