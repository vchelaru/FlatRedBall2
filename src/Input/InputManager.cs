using System;
using System.Collections.Generic;
using FlatRedBall2.Rendering;
using Microsoft.Xna.Framework.Input;

namespace FlatRedBall2.Input;

/// <summary>
/// Top-level input access point: keyboard, mouse/touch cursor, and up to four gamepads.
/// One instance lives on the engine and is exposed as <c>Engine.Input</c>; all input state
/// is captured once per frame before entity and screen logic runs.
/// </summary>
public class InputManager
{
    private readonly Keyboard _keyboard = new Keyboard();
    private readonly Cursor _cursor = new Cursor();
    private readonly Gamepad[] _gamepads;
    private readonly bool[] _wasConnected = new bool[4];

    /// <summary>
    /// Creates the input manager and allocates four gamepad slots. Called once by the engine
    /// during startup; game code does not construct this directly.
    /// </summary>
    public InputManager() : this(new MonoGameGamepadPlatform()) { }

    internal InputManager(IGamepadPlatform gamepadPlatform)
    {
        _gamepads = new Gamepad[4];
        for (int i = 0; i < 4; i++)
            _gamepads[i] = new Gamepad(i, gamepadPlatform);
    }

    /// <summary>
    /// Raised during the input update when a gamepad is plugged in or unplugged, with the gamepad index (0–3) and
    /// whether it is now connected. Pads already connected at startup raise a "connected" event on the first update.
    /// Handlers run before entity and screen logic, and <see cref="IGamepad.IsConnected"/> already reflects the change.
    /// This lives as long as the engine, so a screen or entity that subscribes must unsubscribe when it is destroyed.
    /// </summary>
    public event Action<int, bool>? GamepadConnectionChanged;

    /// <summary>Keyboard input. State is captured once per frame before entity and screen logic runs.</summary>
    public IKeyboard Keyboard => _keyboard;

    /// <summary>Mouse/touch cursor. <see cref="ICursor.WorldPosition"/> is in Y+ up world space, matching entity coordinates.</summary>
    public ICursor Cursor => _cursor;

    /// <summary>Returns the gamepad at the given index (0–3). Safe to call when no controller is connected — returns zeroed state; check <see cref="IGamepad.IsConnected"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for index values outside 0–3.</exception>
    public IGamepad GetGamepad(int index)
    {
        if (index < 0 || index > 3)
            throw new ArgumentOutOfRangeException(nameof(index), "Gamepad index must be between 0 and 3.");
        return _gamepads[index];
    }

    internal void SetCameras(IReadOnlyList<Camera> cameras) => _cursor.SetCameras(cameras);

    /// <summary>
    /// Marks every currently-held button/key across the cursor, keyboard, and all gamepads so
    /// their next release is not reported as a fresh press-release. Called by the engine on every
    /// screen transition — a button held down at the moment a screen activates belongs to whatever
    /// was on screen when it was pressed, not the new screen, so its eventual release must not be
    /// misread as input intended for the new screen (e.g. a "click to continue" prompt firing
    /// immediately from a leftover mouse-up).
    /// </summary>
    internal void SuppressHeldReleases()
    {
        _cursor.SuppressHeldReleases();
        _keyboard.SuppressHeldReleases();
        foreach (var gp in _gamepads)
            gp.SuppressHeldReleases();
    }

    /// <summary>
    /// Stops every device (keyboard, mouse, touch, gamepads) from reading real hardware, so injected
    /// state is the only input. Called when automation mode starts: an automated run must not react
    /// to the person at the machine, and on SDL2 the mouse reports global button state even while
    /// the window is unfocused.
    /// </summary>
    internal bool IsInjectedInputOnly { get; private set; }

    internal void UseInjectedInputOnly()
    {
        IsInjectedInputOnly = true;
        _keyboard.UseInjectedInputOnly();
        _cursor.UseInjectedInputOnly();
        foreach (var gp in _gamepads)
            gp.UseInjectedInputOnly();
    }

    internal void InjectKey(Keys key, bool down) => _keyboard.InjectKey(key, down);
    internal void InjectGamepadButton(int playerIndex, Buttons button, bool down) => _gamepads[playerIndex].InjectButton(button, down);
    internal void InjectGamepadAxis(int playerIndex, GamepadAxis axis, float value) => _gamepads[playerIndex].InjectAxis(axis, value);
    internal void InjectCursor(int screenX, int screenY, bool primary, bool secondary) => _cursor.Inject(screenX, screenY, primary, secondary);
    internal Cursor InternalCursor => _cursor;

    internal void Update(TimeSpan realTimeSinceStart)
    {
        _keyboard.Update();
        _cursor.Update(realTimeSinceStart);
        for (int i = 0; i < _gamepads.Length; i++)
            _gamepads[i].Update();

        // Raised after every pad has updated so a handler sees consistent state across all four.
        for (int i = 0; i < _gamepads.Length; i++)
        {
            var connected = _gamepads[i].IsConnected;
            if (connected == _wasConnected[i]) continue;
            _wasConnected[i] = connected;
            GamepadConnectionChanged?.Invoke(i, connected);
        }
    }
}
