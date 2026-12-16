using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using FlatRedBall2.Collision;
using FlatRedBall2.Rendering;

namespace FlatRedBall2.Input;

/// <summary>
/// Default <see cref="ICursor"/> implementation. Reports either the system mouse or the first
/// touch. A touch's position takes precedence while it is held and after it lifts, until the
/// mouse moves. Created and updated by
/// <see cref="InputManager"/> — game code should access the cursor via <c>Engine.Input.Cursor</c>
/// rather than constructing this directly.
/// </summary>
/// <remarks>
/// <see cref="WorldPosition"/> requires <see cref="Camera"/>s to be registered (injected by the
/// engine via <c>InputManager.SetCameras</c>); until at least one is set, world coordinates fall
/// back to screen coordinates. With multiple cameras (split-screen), the cursor sticks to whichever
/// camera's viewport contains the cursor's pixel position; if the cursor enters a letterbox gap,
/// the previous active camera continues to be used.
/// On platforms without a touch panel (most desktop runs), touch polling is permanently disabled
/// after the first failure and the cursor reports mouse state only.
/// </remarks>
public class Cursor : ICursor
{
    private MouseState _currentMouse;
    private MouseState _previousMouse;
    private IReadOnlyList<Camera>? _cameras;
    private Camera? _activeCamera;
    private bool _isInWindow;
    private bool _hasUpdated;
    private int _scrollWheelDelta;

    private bool _touchActive;
    private bool _touchActivePrev;
    private Vector2 _touchScreenPos;
    private bool _touchOwnsPosition;
    private bool _touchAvailable = true;

    // Synthetic state from automation injection. Once _injectedOnly is set (at automation startup,
    // or by the first Inject), the live mouse is ignored and touch polling is skipped — the cursor
    // reads exclusively from these fields. Sticky across frames; Inject() updates them in place.
    private bool _injectedOnly;
    private int _injectedX;
    private int _injectedY;
    private ButtonState _injectedPrimary = ButtonState.Released;
    private ButtonState _injectedSecondary = ButtonState.Released;

    // Wall-clock timestamps of the last detected press/release per button.
    // null means "never seen" — guarantees the first transition cannot accidentally register as a
    // double. Using nullable instead of TimeSpan.MinValue because the latter overflows on subtraction.
    private TimeSpan? _lastPrimaryPressTime;
    private TimeSpan? _lastPrimaryClickTime;
    private TimeSpan? _lastSecondaryPressTime;
    private TimeSpan? _lastSecondaryClickTime;

    private bool _primaryDoublePressed;
    private bool _primaryDoubleClick;
    private bool _secondaryDoublePressed;
    private bool _secondaryDoubleClick;

    /// <inheritdoc/>
    public TimeSpan DoubleClickThreshold { get; set; } = TimeSpan.FromMilliseconds(250);

    // Set by the engine each frame from the game window. Null (headless) disables the
    // press-starts-outside-the-window filter.
    internal (int Width, int Height)? WindowClientSize { get; set; }

    // Maps hardware pointer positions to back-buffer pixels. On the web the browser reports CSS
    // pixels while the buffer is CSS size times devicePixelRatio; (1,1) everywhere else.
    internal System.Numerics.Vector2 PointerScale { get; set; } = System.Numerics.Vector2.One;

    // Set by the engine each frame from Game.IsActive.
    internal bool IsWindowFocused { get; set; } = true;

    // Null where the mouse can't be held (headless, web), which keeps relative mode disengaged.
    internal ICursorWindow? Window { get; set; }

    /// <inheritdoc/>
    public bool IsRelativeMode { get; set; }

    private bool _relativeActive;
    private bool _visibleBeforeRelative = true;
    private Vector2 _screenPositionDelta;
    private Vector2 _previousScreenPosition;

    /// <inheritdoc/>
    public bool IsRelativeModeActive => _relativeActive;

    /// <inheritdoc/>
    public Vector2 ScreenPositionDelta => _screenPositionDelta;

    internal void SetCameras(IReadOnlyList<Camera> cameras)
    {
        _cameras = cameras;
        _activeCamera = null;
    }

    /// <summary>
    /// Called by automation mode to set the cursor's position and buttons. The cursor then reads
    /// exclusively from injected state (see <see cref="UseInjectedInputOnly"/>). The values persist
    /// across frames; subsequent calls update them in place.
    /// </summary>
    internal void Inject(int screenX, int screenY, bool primary, bool secondary)
    {
        _injectedOnly = true;
        _injectedX = screenX;
        _injectedY = screenY;
        _injectedPrimary = primary ? ButtonState.Pressed : ButtonState.Released;
        _injectedSecondary = secondary ? ButtonState.Pressed : ButtonState.Released;
    }

    // Inverse of GetWorldPosition: takes a world position, projects it to viewport-local pixels
    // through the camera, then offsets by the viewport origin to land in window-screen space.
    internal Vector2 WorldToScreen(Vector2 worldPosition, Camera camera)
    {
        var local = camera.WorldToScreen(worldPosition);
        var vp = camera.Viewport;
        return local + new Vector2(vp.X, vp.Y);
    }

    // First registered camera, or null. Used by automation to pick a camera for world-space
    // cursor injection without exposing the cameras list publicly.
    internal Camera? PrimaryCamera => _cameras != null && _cameras.Count > 0 ? _cameras[0] : null;

    /// <summary>
    /// Stops reading the real mouse and touch panel for good; until something is injected the
    /// cursor sits at (0,0) with no buttons down. Automation mode calls this at startup.
    /// </summary>
    internal void UseInjectedInputOnly() => _injectedOnly = true;

    // Called once per frame by InputManager before entity/screen logic runs.
    internal void Update(TimeSpan realTimeSinceStart) =>
        Update(_injectedOnly ? default : Mouse.GetState(), realTimeSinceStart);

    // Test seam: hardwareState stands in for Mouse.GetState(), and is ignored once input is injected-only.
    internal void Update(MouseState hardwareState, TimeSpan realTimeSinceStart) =>
        Update(hardwareState, ReadTouchPanel(), realTimeSinceStart);

    // Test seam: touches stands in for TouchPanel.GetState(). Both are ignored once input is injected-only.
    internal void Update(MouseState hardwareState, TouchCollection touches, TimeSpan realTimeSinceStart)
    {
        _previousMouse = _currentMouse;
        _currentMouse = _injectedOnly
            // Hold the wheel at its last value so injection never reports a spurious scroll.
            ? new MouseState(_injectedX, _injectedY, _currentMouse.ScrollWheelValue,
                _injectedPrimary, ButtonState.Released, _injectedSecondary,
                ButtonState.Released, ButtonState.Released)
            : FilterForeignPresses(ScaleToBuffer(ApplyButtonEvents(hardwareState)));

        // ScrollWheelValue is cumulative since startup, so the first frame has no baseline.
        _scrollWheelDelta = _hasUpdated
            ? _currentMouse.ScrollWheelValue - _previousMouse.ScrollWheelValue
            : 0;
        _hasUpdated = true;

        _touchActivePrev = _touchActive;
        _touchActive = false;

        // Automation drives the cursor exclusively through the synthetic mouse state.
        if (!_injectedOnly && touches.Count > 0)
        {
            var first = touches[0];
            if (first.State != TouchLocationState.Released)
            {
                _touchActive = true;
                _touchScreenPos = new Vector2(first.Position.X, first.Position.Y) * PointerScale;
            }
        }

        // The last touch keeps the position until the mouse moves on a frame with no touch, so the
        // release frame (and every frame after it) still reports where the finger lifted. Mouse
        // movement while a finger is down (browsers may synthesize mouse events from touches)
        // does not count.
        if (_touchActive)
            _touchOwnsPosition = true;
        else if (_currentMouse.X != _previousMouse.X || _currentMouse.Y != _previousMouse.Y)
            _touchOwnsPosition = false;

        UpdateRelativeMode();
        UpdateActiveCamera();
        UpdateClickSuppression();
        UpdateDoubleClicks(realTimeSinceStart);
    }

    // While active, the mouse is warped back to the client center every frame, so this frame's
    // position minus the center is the movement since last frame.
    private void UpdateRelativeMode()
    {
        bool wasActive = _relativeActive;
        _relativeActive = IsRelativeMode && IsWindowFocused && !_injectedOnly &&
            Window != null && WindowClientSize != null;

        var position = ScreenPosition;
        if (_relativeActive)
        {
            var (width, height) = WindowClientSize!.Value;
            var center = new Vector2(width / 2, height / 2);
            _screenPositionDelta = wasActive ? position - center : Vector2.Zero;
            Window!.WarpMouse((int)center.X, (int)center.Y);
        }
        else
        {
            // Also zero on the frame relative mode lets go, so the jump back to wherever the
            // mouse was is not reported as movement.
            _screenPositionDelta = wasActive || !_hasPreviousScreenPosition
                ? Vector2.Zero
                : position - _previousScreenPosition;
        }
        _previousScreenPosition = position;
        _hasPreviousScreenPosition = true;

        if (_relativeActive == wasActive || Window == null) return;
        if (_relativeActive)
        {
            _visibleBeforeRelative = Window.IsMouseVisible;
            Window.IsMouseVisible = false;
        }
        else
        {
            Window.IsMouseVisible = _visibleBeforeRelative;
        }
    }

    private bool _hasPreviousScreenPosition;

    // Button changes the web host recorded from browser events, played one per frame, in order.
    private readonly record struct ButtonEvent(MouseButton Button, bool IsDown, int? X, int? Y);
    private readonly Queue<ButtonEvent> _buttonEvents = new();
    private bool _leftAfterEvents;
    private bool _rightAfterEvents;
    private ButtonState _rawLeftPrev = ButtonState.Released;
    private ButtonState _rawRightPrev = ButtonState.Released;

    /// <summary>
    /// Records a button change from a platform that raises button events (the web host). Browser
    /// input keeps only the latest mouse state, so a press and release between two frames would
    /// otherwise never be seen; recorded changes play out one per frame, in order, each reporting
    /// the position it happened at (<paramref name="x"/>/<paramref name="y"/>, in the same units as
    /// the polled mouse; null keeps the polled position). A change that matches the button's
    /// current state is ignored.
    /// </summary>
    internal void RecordButtonEvent(MouseButton button, bool isDown, int? x = null, int? y = null)
    {
        bool isLeft = button == MouseButton.Left;
        bool held = HasQueuedEvent(button)
            ? (isLeft ? _leftAfterEvents : _rightAfterEvents)
            : (isLeft ? _rawLeftPrev : _rawRightPrev) == ButtonState.Pressed;
        if (held == isDown) return;
        _buttonEvents.Enqueue(new ButtonEvent(button, isDown, x, y));
        if (isLeft) _leftAfterEvents = isDown; else _rightAfterEvents = isDown;
    }

    /// <summary>
    /// Records a button change from Gum's <c>BrowserInputEvents.MouseButtonChanged</c>, whose
    /// <paramref name="buttons"/> are those held after a press or up after a release, not just the
    /// one that changed. Changes caused by a touch are ignored: touches arrive through TouchPanel,
    /// and the mouse events a browser fires after a tap would press the cursor a second time.
    /// </summary>
    internal void RecordBrowserButtonChange(Gum.Input.Cursor.MouseButtonFlags buttons, bool isDown,
        int? x, int? y, Gum.Wireframe.InputDevice? device)
    {
        if (device == Gum.Wireframe.InputDevice.TouchScreen) return;
        if ((buttons & Gum.Input.Cursor.MouseButtonFlags.Left) != 0)
            RecordButtonEvent(MouseButton.Left, isDown, x, y);
        if ((buttons & Gum.Input.Cursor.MouseButtonFlags.Right) != 0)
            RecordButtonEvent(MouseButton.Right, isDown, x, y);
    }

    private bool HasQueuedEvent(MouseButton button)
    {
        foreach (var e in _buttonEvents)
            if (e.Button == button) return true;
        return false;
    }

    // Plays the oldest recorded change. A button it does not touch keeps last frame's state while
    // later changes for it are still queued, and otherwise takes the polled state.
    private MouseState ApplyButtonEvents(MouseState hw)
    {
        if (_buttonEvents.Count == 0)
        {
            (_rawLeftPrev, _rawRightPrev) = (hw.LeftButton, hw.RightButton);
            return hw;
        }
        var played = _buttonEvents.Dequeue();
        _rawLeftPrev = Resolve(MouseButton.Left, played, _rawLeftPrev, hw.LeftButton);
        _rawRightPrev = Resolve(MouseButton.Right, played, _rawRightPrev, hw.RightButton);
        return WithPositionAndButtons(hw, played.X ?? hw.X, played.Y ?? hw.Y, _rawLeftPrev, _rawRightPrev);
    }

    // Copies hw with a new position and left/right buttons. KNI's MouseState also carries RawX/RawY
    // and takes them in its constructor; MonoGame's has neither.
    private static MouseState WithPositionAndButtons(MouseState hw, int x, int y, ButtonState left, ButtonState right) =>
#if MONOGAME
        new MouseState(x, y, hw.ScrollWheelValue, left, hw.MiddleButton, right, hw.XButton1, hw.XButton2,
            hw.HorizontalScrollWheelValue);
#else
        new MouseState(x, y, hw.ScrollWheelValue, hw.HorizontalScrollWheelValue, hw.RawX, hw.RawY,
            left, hw.MiddleButton, right, hw.XButton1, hw.XButton2);
#endif

    private ButtonState Resolve(MouseButton button, ButtonEvent played, ButtonState last, ButtonState polled)
    {
        if (played.Button == button) return played.IsDown ? ButtonState.Pressed : ButtonState.Released;
        return HasQueuedEvent(button) ? last : polled;
    }

    private ButtonState _hardwareLeftPrev = ButtonState.Released;
    private ButtonState _hardwareRightPrev = ButtonState.Released;
    private bool _leftOwned;
    private bool _rightOwned;

    // Desktop (SDL2) reports global button state, so presses made outside the window or while
    // another app has focus show up here too. A press belongs to the game only if it starts
    // inside the client area while focused; it then stays owned until release, wherever the
    // mouse goes. Foreign presses read as Released.
    private MouseState ScaleToBuffer(MouseState hw)
    {
        if (PointerScale == System.Numerics.Vector2.One) return hw;
        return WithPositionAndButtons(hw, (int)MathF.Round(hw.X * PointerScale.X), (int)MathF.Round(hw.Y * PointerScale.Y),
            hw.LeftButton, hw.RightButton);
    }

    private MouseState FilterForeignPresses(MouseState hw)
    {
        bool startsInside = IsWindowFocused && (WindowClientSize is not { } size ||
            (hw.X >= 0 && hw.Y >= 0 && hw.X < size.Width && hw.Y < size.Height));

        _leftOwned = Owns(hw.LeftButton, _hardwareLeftPrev, _leftOwned, startsInside);
        _rightOwned = Owns(hw.RightButton, _hardwareRightPrev, _rightOwned, startsInside);
        _hardwareLeftPrev = hw.LeftButton;
        _hardwareRightPrev = hw.RightButton;

        return WithPositionAndButtons(hw, hw.X, hw.Y,
            _leftOwned ? ButtonState.Pressed : ButtonState.Released,
            _rightOwned ? ButtonState.Pressed : ButtonState.Released);
    }

    private static bool Owns(ButtonState now, ButtonState prev, bool owned, bool startsInside) =>
        now == ButtonState.Pressed && (prev == ButtonState.Pressed ? owned : startsInside);

    // A button/touch held at the moment SuppressHeldReleases() was called (e.g. a screen
    // transition) must not have its eventual release reported as a click — that press belongs
    // to whichever screen was active when it started, not whatever's active when it ends.
    private bool _primaryClickSuppressed;
    private bool _secondaryClickSuppressed;
    private bool _primaryClickComputed;
    private bool _secondaryClickComputed;

    /// <summary>
    /// Marks any button (or touch) currently held so its next release is not reported through
    /// <see cref="PrimaryClick"/>/<see cref="SecondaryClick"/>. Called by the engine on every
    /// screen transition; a button that was already up is unaffected, and the very next fresh
    /// press/release cycle after the suppressed release behaves normally again.
    /// </summary>
    internal void SuppressHeldReleases()
    {
        if (PrimaryDown) _primaryClickSuppressed = true;
        if (SecondaryDown) _secondaryClickSuppressed = true;
    }

    // Computes this frame's raw click edges once (so PrimaryClick/SecondaryClick are pure reads
    // with no risk of a getter-order dependency) and consumes a pending suppression exactly when
    // the release it was guarding actually fires.
    private void UpdateClickSuppression()
    {
        bool primaryRaw = _touchActive
            ? false
            : _touchActivePrev
                ? true
                : _currentMouse.LeftButton == ButtonState.Released &&
                  _previousMouse.LeftButton == ButtonState.Pressed;
        _primaryClickComputed = primaryRaw && !_primaryClickSuppressed;
        if (primaryRaw) _primaryClickSuppressed = false;

        bool secondaryRaw = _currentMouse.RightButton == ButtonState.Released &&
            _previousMouse.RightButton == ButtonState.Pressed;
        _secondaryClickComputed = secondaryRaw && !_secondaryClickSuppressed;
        if (secondaryRaw) _secondaryClickSuppressed = false;
    }

    // Sticky pick: keep the previously-chosen camera when the cursor leaves all viewports
    // (e.g., a letterbox gap between split-screen viewports). On first registration with no
    // hit yet, default to _cameras[0] so a freshly-set-up cursor has a sensible camera.
    private void UpdateActiveCamera()
    {
        if (_cameras == null || _cameras.Count == 0)
        {
            _activeCamera = null;
            _isInWindow = false;
            return;
        }

        var screen = ScreenPosition;
        int sx = (int)screen.X;
        int sy = (int)screen.Y;
        for (int i = 0; i < _cameras.Count; i++)
        {
            var vp = _cameras[i].Viewport;
            if (sx >= vp.X && sx < vp.X + vp.Width &&
                sy >= vp.Y && sy < vp.Y + vp.Height)
            {
                _activeCamera = _cameras[i];
                _isInWindow = true;
                return;
            }
        }

        _isInWindow = false;
        _activeCamera ??= _cameras[0];
    }

    private void UpdateDoubleClicks(TimeSpan now)
    {
        TimeSpan threshold = DoubleClickThreshold;

        _primaryDoublePressed = false;
        _primaryDoubleClick = false;
        _secondaryDoublePressed = false;
        _secondaryDoubleClick = false;

        if (PrimaryPressed)
        {
            if (_lastPrimaryPressTime is { } prev && now - prev <= threshold) _primaryDoublePressed = true;
            _lastPrimaryPressTime = now;
        }
        if (PrimaryClick)
        {
            if (_lastPrimaryClickTime is { } prev && now - prev <= threshold) _primaryDoubleClick = true;
            _lastPrimaryClickTime = now;
        }
        if (SecondaryPressed)
        {
            if (_lastSecondaryPressTime is { } prev && now - prev <= threshold) _secondaryDoublePressed = true;
            _lastSecondaryPressTime = now;
        }
        if (SecondaryClick)
        {
            if (_lastSecondaryClickTime is { } prev && now - prev <= threshold) _secondaryDoubleClick = true;
            _lastSecondaryClickTime = now;
        }
    }

    // TouchPanel.GetState() requires a real window, so it is not polled while injected-only.
    private TouchCollection ReadTouchPanel()
    {
        if (!_touchAvailable || _injectedOnly) return default;
        try
        {
            return TouchPanel.GetState();
        }
        catch (NullReferenceException)
        {
            // TouchPanel requires an initialized GameWindow; permanently disable in this environment.
            _touchAvailable = false;
            return default;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Returns the touch position while a touch is in progress, and keeps returning where the
    /// last touch lifted (including on the release frame) until the mouse moves; otherwise the
    /// mouse position.
    /// </remarks>
    public Vector2 ScreenPosition => _touchOwnsPosition
        ? _touchScreenPos
        : new Vector2(_currentMouse.X, _currentMouse.Y);

    /// <inheritdoc/>
    // Shares the touch-owns-position rule, so the device and ScreenPosition never disagree.
    public Gum.Wireframe.InputDevice LastInputDevice => _touchOwnsPosition
        ? Gum.Wireframe.InputDevice.TouchScreen
        : Gum.Wireframe.InputDevice.Mouse;

    /// <inheritdoc/>
    public bool IsInWindow => _isInWindow;

    /// <inheritdoc/>
    public int ScrollWheelDelta => _scrollWheelDelta;

    /// <inheritdoc/>
    /// <remarks>
    /// Falls back to <see cref="ScreenPosition"/> if no <see cref="Camera"/> has been registered yet
    /// (e.g. very early in startup before the first screen is loaded). With split-screen, picks
    /// whichever camera's viewport currently contains the cursor; sticky in letterbox gaps.
    /// Use <see cref="GetWorldPosition(Camera)"/> to project through a specific camera regardless
    /// of cursor location.
    /// </remarks>
    public Vector2 WorldPosition => _activeCamera != null
        ? GetWorldPosition(_activeCamera)
        : ScreenPosition;

    /// <inheritdoc/>
    public Vector2 GetWorldPosition(Camera camera)
    {
        var vp = camera.Viewport;
        var local = ScreenPosition - new Vector2(vp.X, vp.Y);
        return camera.ScreenToWorld(local);
    }

    /// <inheritdoc/>
    /// <remarks>True whenever a touch is active or the left mouse button is held.</remarks>
    public bool PrimaryDown => _touchActive
        ? true
        : _currentMouse.LeftButton == ButtonState.Pressed;

    /// <inheritdoc/>
    /// <remarks>
    /// True on the frame a touch begins or the frame the left mouse button transitions
    /// from up to down.
    /// </remarks>
    public bool PrimaryPressed => _touchActive
        ? !_touchActivePrev
        : _currentMouse.LeftButton == ButtonState.Pressed &&
          _previousMouse.LeftButton == ButtonState.Released;

    /// <inheritdoc/>
    /// <remarks>
    /// True on the frame a touch ends, or the frame the left mouse button transitions from down
    /// to up. Mirrors <see cref="PrimaryPressed"/> on the release edge.
    /// </remarks>
    public bool PrimaryClick => _primaryClickComputed;

    /// <inheritdoc/>
    public bool PrimaryDoublePressed => _primaryDoublePressed;

    /// <inheritdoc/>
    public bool PrimaryDoubleClick => _primaryDoubleClick;

    /// <inheritdoc/>
    public bool SecondaryDown => _currentMouse.RightButton == ButtonState.Pressed;

    /// <inheritdoc/>
    public bool SecondaryPressed =>
        _currentMouse.RightButton == ButtonState.Pressed &&
        _previousMouse.RightButton == ButtonState.Released;

    /// <inheritdoc/>
    public bool SecondaryClick => _secondaryClickComputed;

    /// <inheritdoc/>
    public bool SecondaryDoublePressed => _secondaryDoublePressed;

    /// <inheritdoc/>
    public bool SecondaryDoubleClick => _secondaryDoubleClick;

    /// <inheritdoc/>
    public bool IsOver(ICollidable shape) => shape.Contains(WorldPosition);

    /// <inheritdoc/>
    public bool IsOver(ICollidable shape, Camera camera) => shape.Contains(GetWorldPosition(camera));

    /// <inheritdoc/>
    public bool IsOver(Entity entity)
    {
        var world = WorldPosition;
        foreach (var leaf in Entity.GetLeafShapes(entity))
        {
            if (leaf.Contains(world)) return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public bool IsOver(Entity entity, Camera camera)
    {
        var world = GetWorldPosition(camera);
        foreach (var leaf in Entity.GetLeafShapes(entity))
        {
            if (leaf.Contains(world)) return true;
        }
        return false;
    }
}
