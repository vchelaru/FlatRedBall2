---
name: input-system
description: "Input System in FlatRedBall2. Use when working with keyboard, mouse, cursor, gamepad, touch input, key bindings, or input handling. Covers IKeyboard, ICursor, IGamepad, KeyboardInput2D, KeyboardPressableInput, GamepadInput2D, GamepadDPadInput2D, GamepadPressableInput, and I2DInput/IPressableInput interfaces."
---

# Input System in FlatRedBall2

All input is accessed through `Engine.Input` from inside any entity or screen. The input manager exposes keyboard, cursor (mouse/touch), and up to four gamepads.

## Accessing Input Devices

```csharp
// Works in Entity.CustomActivity, Screen.CustomActivity, or anywhere Engine is available:
var keyboard = Engine.Input.Keyboard;       // IKeyboard
var cursor   = Engine.Input.Cursor;         // ICursor
var gamepad0 = Engine.Input.GetGamepad(0);  // IGamepad, index 0–3
```

`GetGamepad(int index)` throws `ArgumentOutOfRangeException` for index values outside 0–3.

## IKeyboard

```csharp
IKeyboard kb = Engine.Input.Keyboard;

bool held       = kb.IsKeyDown(Keys.Space);         // true every frame while held
bool pressed    = kb.WasKeyPressed(Keys.Space);     // true only on first frame down
bool released   = kb.WasKeyJustReleased(Keys.Space);// true only on first frame up
```

## ICursor (Mouse / Touch)

```csharp
ICursor cursor = Engine.Input.Cursor;

bool clicking       = cursor.PrimaryDown;           // left mouse button or touch held
bool justClicked    = cursor.PrimaryPressed;        // left mouse button or touch just started
Vector2 worldPos    = cursor.WorldPosition;         // position in world space (Y+ up)
Vector2 screenPos   = cursor.ScreenPosition;        // position in screen pixels
int wheel           = cursor.ScrollWheelDelta;      // wheel change this frame, + is up; ~120/notch but trackpads send smaller steps, so use the sign; 0 on first frame

bool overShape  = cursor.IsOver(myCircle);          // hit-test against any IShape
bool overEntity = cursor.IsOver(this);              // hit-test against an entity's shapes
```

**Mouse vs touch per press:** `cursor.LastInputDevice` (Gum's `Gum.Wireframe.InputDevice`) says which device drove this press, e.g. fire on `PrimaryPressed` for `Mouse` but on `PrimaryClick` for `TouchScreen`. Don't use `TouchPanel.GetCapabilities().IsConnected`; it's device-wide and wrong on touchscreen laptops. Reads `Mouse` before any input.

**Outside the window (desktop):** `ScreenPosition` keeps updating while the mouse is outside the window, so don't gate pointer aim on `IsInWindow`. Presses that start outside the window or while it's unfocused are ignored; a press that starts inside still releases normally outside.

**Relative mode (mouse-held aiming):** set `cursor.IsRelativeMode = true` during play to hide the mouse and hold it at the window center; read movement from `ScreenPositionDelta`. Branch on `IsRelativeModeActive`, not the request: it's false while unfocused and on web. Turn it off for menus and pause.

## IGamepad

```csharp
IGamepad pad = Engine.Input.GetGamepad(0);

bool held       = pad.IsButtonDown(Buttons.A);
bool justPressed  = pad.WasButtonJustPressed(Buttons.A);
bool justReleased = pad.WasButtonJustReleased(Buttons.A);

float axisValue = pad.GetAxis(GamepadAxis.LeftStickX);  // -1.0 to 1.0
```

Also on `IGamepad` (`src/Input/IGamepad.cs`): `IsConnected`, `SetVibration(left, right)`, and `Deadzone` / `DeadzoneType` for the sticks. Leaving `Deadzone` null keeps MonoGame's default thresholds. `Engine.Input.GamepadConnectionChanged(index, connected)` fires on plug and unplug, and also once at startup for pads already plugged in. It lives as long as the engine, so unsubscribe in `CustomDestroy`.

**"Press any button/key"** (`src/Input/AnyInputExtensions.cs`): `pad.WasAnyButtonJustPressed()` / `GetButtonJustPressed()` and `keyboard.WasAnyKeyPressed()` / `GetKeyPressed()`. For a title-screen wait, `await Engine.Time.DelayUntil(() => pad.WasAnyButtonJustPressed())`.

## KeyboardInput2D — Directional Movement from Four Keys

`KeyboardInput2D` implements `I2DInput` and maps four keys to a normalized X/Y pair.

```csharp
using FlatRedBall2.Input;
using Microsoft.Xna.Framework.Input;

public class Player : Entity
{
    private KeyboardInput2D _movement = null!;

    public override void CustomInitialize()
    {
        _movement = new KeyboardInput2D(
            Engine.Input.Keyboard,
            Keys.Left,   // left  → X = -1
            Keys.Right,  // right → X = +1
            Keys.Up,     // up    → Y = +1
            Keys.Down);  // down  → Y = -1
    }

    public override void CustomActivity(FrameTime time)
    {
        const float Speed = 200f;
        VelocityX = _movement.X * Speed;
        VelocityY = _movement.Y * Speed;
    }
}
```

`_movement.X` and `_movement.Y` return `-1`, `0`, or `1`. Y+ is **up** (matching world-space coordinates).

## KeyboardPressableInput — Single Key as IPressableInput

Wraps one key as a standard `IPressableInput` (useful when passing input to a system that expects a button).

```csharp
using FlatRedBall2.Input;

var jumpKey = new KeyboardPressableInput(Engine.Input.Keyboard, Keys.Space);

bool held      = jumpKey.IsDown;
bool pressed   = jumpKey.WasJustPressed;
bool released  = jumpKey.WasJustReleased;
```

## GamepadInput2D — Directional Movement from Two Axes

Maps two `GamepadAxis` values to `I2DInput`:

```csharp
var stick = new GamepadInput2D(
    Engine.Input.GetGamepad(0),
    GamepadAxis.LeftStickX,
    GamepadAxis.LeftStickY);

VelocityX = stick.X * Speed;
VelocityY = stick.Y * Speed;
```

## GamepadPressableInput — Single Button as IPressableInput

```csharp
var jumpButton = new GamepadPressableInput(
    Engine.Input.GetGamepad(0),
    Buttons.A);

if (jumpButton.WasJustPressed) { /* jump */ }
```

## Combining Inputs with Or

Any two `I2DInput` values can be merged with `.Or(other)`. The result reads whichever source has the larger magnitude on each frame — so both inputs work simultaneously without one suppressing the other.

```csharp
// Keyboard and gamepad both drive the same movement
_movement = new KeyboardInput2D(kb, Keys.Left, Keys.Right, Keys.Up, Keys.Down)
    .Or(new GamepadInput2D(pad, GamepadAxis.LeftStickX, GamepadAxis.LeftStickY));

// Two gamepads on the same input (local co-op, shared control)
_movement = new GamepadInput2D(pad0, GamepadAxis.LeftStickX, GamepadAxis.LeftStickY)
    .Or(new GamepadInput2D(pad1, GamepadAxis.LeftStickX, GamepadAxis.LeftStickY));
```

The d-pad is exposed as four buttons (`Buttons.DPadLeft/Right/Up/Down`), not as axes — there is no `GamepadAxis.DPadX/Y`. Use `GamepadDPadInput2D` for d-pad movement, and `.Or()` it with `GamepadInput2D` so the analog stick and d-pad both work:

```csharp
_movement = new GamepadInput2D(pad, GamepadAxis.LeftStickX, GamepadAxis.LeftStickY)
    .Or(new GamepadDPadInput2D(pad));
```

The same applies to `IPressableInput` via `.Or(other)` — any two pressable inputs merge into one.

```csharp
// Space bar or gamepad A trigger the same action
_jump = new KeyboardPressableInput(kb, Keys.Space)
    .Or(new GamepadPressableInput(pad, Buttons.A));
```

The concrete types on each side of `.Or` do not matter — anything implementing `I2DInput` or `IPressableInput` can be combined.

## Best Practices

- **Create input objects once in `CustomInitialize`, not in `CustomActivity`.** Constructing them every frame allocates garbage and is wasteful.
- **`Engine` is not available in the constructor** — see `engine-overview` Key Design Rules. Always initialize input in `CustomInitialize`.
- **Y+ is up** — `KeyboardInput2D` already accounts for this. Up key → `Y = +1`.
- **Check `ICursor.WorldPosition` for click-to-move logic** — it returns coordinates in the same world space as entity positions.

## Common Pitfalls

- **Input feels one frame late** — Input state is captured once at the start of each frame, before any entity logic runs. This is by design.
- **A disconnected pad reads as unpressed and is safe to poll.** Use `IsConnected` only for join prompts and "controller unplugged" messages.
- **Gamepad index out of range** — `GetGamepad` only accepts 0–3. Wrap in a try/catch or validate the index if it comes from user data.
- **`WasKeyPressed` fires repeatedly** — This means you're checking `IsKeyDown` instead of `WasKeyPressed`. Use `WasKeyPressed` for one-shot actions.
- **Mouse cursor is invisible** — MonoGame defaults `IsMouseVisible` to `false`. If the game uses `cursor.WorldPosition` or any click input, set `IsMouseVisible = true;` in the `Game1` constructor. Forgetting this makes the game appear unresponsive to mouse input since players cannot see where they are clicking.