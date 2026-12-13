---
name: automation-mode
description: "Automation mode in FlatRedBall2. Use when an external agent (AI or script) needs to drive a running game: stepping frames, injecting input, querying entity state, or forcing entity values over stdin/stdout. Covers EnableAutomationMode, the NDJSON command protocol, reflection-based entity introspection, and optional RegisterStateProvider for derived state."
---

# Automation Mode in FlatRedBall2

Automation mode lets an external process control a running game via NDJSON (newline-delimited JSON) over stdin/stdout — one command per line in, one response per line out. The primary use case is AI agents that need to observe and interact with the game the way Playwright interacts with a browser.

**Debug builds only — gated on your own project's configuration.** `EnableAutomationMode()` is a `[Conditional("DEBUG")]` call: the C# compiler strips the call site entirely when your project builds Release, regardless of how the FlatRedBall2 package itself was built. It's safe to leave the call in unconditionally. This is intentional — automation mode exposes internal state and allows arbitrary value forcing.

## Setup

```csharp
// Game.Initialize, after base.Initialize():
var engine = FlatRedBallService.Default;
engine.EnableAutomationMode();
engine.Initialize<GameScreen>(this);
```

**Landmine: call it before the first screen starts**, either before or after `Initialize`. It swaps in the seeded `Random` at the moment it is called, so a call after `Initialize<TScreen>` or `Start<TScreen>` is too late: that screen's `CustomInitialize` already drew from the time-seeded instance (a level seed, a starting layout), and runs don't reproduce.

Apart from content overrides (below), the call does nothing unless `--frb-auto` is present in the command-line args. Ship the call unconditionally; the flag controls activation.

That's the entire required wiring. Entities and their public properties are auto-discovered — no per-property registration.

## Running a Session

Write the commands to a `.jsonl` file, one per line, ending with `quit`, and pipe it into the built exe in one shell call. No driver script is needed: commands run in order, frames advance only on `step`, and every screenshot is written before `quit` exits.

```
{"cmd":"step","count":2}
{"cmd":"input","type":"key","key":"Right","down":true}
{"cmd":"step","count":20}
{"cmd":"input","type":"key","key":"Right","down":false}
{"cmd":"record_next_screenshot","path":"C:/scratch/aimed.png"}
{"cmd":"step"}
{"cmd":"query","target":"Player"}
{"cmd":"quit"}
```

```
Game.exe --frb-auto --frb-auto-hide --frb-auto-out replies.jsonl < steps.jsonl
```

`--frb-auto-out <file>` writes the replies to that file, which then holds only JSON lines. Without it, replies go to stdout behind KNI's own startup lines, which no game setting turns off. Give screenshot paths as absolute paths; relative ones resolve against the game's working directory.

### Hiding the window (Windows)

`dotnet run -- --frb-auto --frb-auto-hide` parks the game window off-screen at the back of the z-order and hands focus back to the window beneath it, so an agent-driven run does not cover the user's work. Pass it whenever you launch the game on a person's machine. The window still renders, so screenshots work, and without the flag the window shows as usual. Focus handback is best-effort (`src/Automation/AutomationWindowParker.cs`); the flag does nothing without `--frb-auto` and is ignored on other platforms.

### Swapping a content file for one run

`--frb-content-override Content/tuning.json=C:\path\test.json` (repeatable; works with or without `--frb-auto`) makes every load of that content path, as the game names it relative to the exe folder, read the given file instead, and hot reload watches that file. Engine loaders honor it; game code must read its own data through `FlatRedBall2.IO.TitleContent.OpenStream`, not `TitleContainer.OpenStream`. It is active from the `EnableAutomationMode()` call on (Debug only) and throws there if an override file is missing. Gum reads its own project files, so those are not redirected. Web builds have no command line, so it does nothing there.

### Deterministic randomness

When automation activates, `FlatRedBallService.Random` is replaced with a deterministic `GameRandom` so recorded NDJSON sessions reproduce exactly. Pass an explicit seed to choose which run.

```csharp
FlatRedBallService.Default.EnableAutomationMode(seed: 1234);
```

| `--frb-auto` flag | `seed:` param | Result |
|---|---|---|
| absent | (any) | time-based — automation off, seed param ignored |
| present | omitted | seed `0` |
| present | `1234` | seed `1234` |

The seed is only applied when `--frb-auto` activates automation; without the flag, ship-time seed values have no effect on a normal run.

Game code that constructs its own `Random`/`GameRandom` is **not** seeded by the engine — route gameplay randomness through `FlatRedBallService.Random` (or derive your own seed from it) if you want it included in the deterministic run.

## Command Protocol

Each command is a JSON object terminated by `\n`. Each response is a JSON object on its own line, always containing `ok`, `frame` and `tag`.

`tag` names the request a reply answers. Add an `"id"` to any command and its replies echo it as `tag` (a numeric id comes back as its string form). Without an `id`, the tag is the command name plus the request's 1-based line number: the second line sent, a `step`, answers with `"tag":"step#2"`. A line that is not valid JSON answers with `#<line>`. Match replies by `tag` rather than by order: a screenshot answers from a later draw than the commands around it.

| Command | JSON |
|---------|------|
| Step N frames | `{"cmd":"step"}` or `{"cmd":"step","count":5}` |
| Key down/up | `{"cmd":"input","type":"key","key":"Space","down":true}` |
| Gamepad button | `{"cmd":"input","type":"gamepad","player":0,"button":"A","down":true}` |
| Gamepad axis | `{"cmd":"input","type":"axis","player":0,"axis":"LeftStickX","value":0.8}` |
| Cursor (screen px) | `{"cmd":"input","type":"cursor","x":120,"y":80,"primary":true}` |
| Cursor (world coords) | `{"cmd":"input","type":"cursor","x":0,"y":0,"space":"world","primary":true}` |
| Type text | `{"cmd":"input","type":"text","text":"MATCH-7F2A"}` |
| Query active screen | `{"cmd":"query","target":"screen"}` |
| Query all entities | `{"cmd":"query","target":"entities"}` |
| Query one entity type | `{"cmd":"query","target":"Player"}` |
| Force a value | `{"cmd":"set","entity":"Player","prop":"X","value":100.0}` |
| Arm a screenshot | `{"cmd":"record_next_screenshot","path":"out.png"}` |
| Quit | `{"cmd":"quit"}` |

### Frame stepping

The game loop gates each frame on pending step commands. Without a `step` the game does not advance — it returns from `Update` early and suppresses Draw each tick.

Commands process **in the order they were sent**. A query that follows a step observes the post-step frame. This makes a recorded NDJSON file fully reproducible — replay produces the same responses regardless of how fast the reader pumps lines.

A `step count:N` produces one response per frame (N total), each carrying the resulting frame number and the step's tag.

### Input injection

Synthetic state replaces MonoGame hardware polling from the moment automation starts: real keyboard, mouse, touch and gamepads never reach the game, so a person cannot play the window alongside the agent. Until a device gets its first injection it reads idle, and a gamepad nobody injected into reports disconnected. The injected state persists across frames until explicitly changed — send `"down":false` to clear.

Key names resolve via `Enum.Parse<Keys>()` — use MonoGame's `Keys` enum names verbatim (`Space`, `W`, `Left`, `LeftShift`). Same for gamepad buttons (`Buttons` enum) and axes (`GamepadAxis` enum: `LeftStickX`, `LeftStickY`, `RightStickX`, `RightStickY`, `LeftTrigger`, `RightTrigger`).

Input commands produce no response — query if you need confirmation. `WasKeyPressed` style inputs require the down state to span at least one stepped frame between the down and up commands; combine `input down:true` → `step` → `input down:false` to register a press.

Cursor injection takes screen pixels by default (origin top-left, Y+ down) or world coordinates with `"space":"world"`. World-space injection back-projects through the primary camera; use screen coordinates when camera choice must be explicit. Button states are sticky until the next cursor command.

The injected cursor also drives Gum Forms. Each frame automation installs its own Gum cursor and keyboard through `FormsUtilities.SetCursor`/`SetKeyboard`, so a `cursor` command hovers, pushes, clicks and focuses real controls through Gum's normal handling. Click a control in three stepped frames: `cursor` at the position with the button up → `step` → same position with `"primary":true` → `step` → `"primary":false` → `step`. Gum raises `Click` on the release frame; holding across extra steps is one push, not one per frame.

Automation keeps `Game.IsActive` true every frame (`FlatRedBallService.TickAutomationWindow`), so injected input reaches Gum whether or not the window has OS focus, `FocusLost` and `Screen.CustomFocusLost` never fire, and several automated clients can run side by side.

Text goes to the focused Gum control — click it with a `cursor` command first (sequence above) or nothing receives it. `text` rejects control characters with an error rather than dropping them, so Enter/Tab/Backspace go through `input type:key`. Injected keys never repeat: one down/up pair is one keystroke however many frames it spans.

## Querying Entities (Zero Config)

`query target:"<EntityTypeName>"` returns a snapshot list of every live instance of that type. The type name is the simple C# type name — `PlayerShip`, not `ShmupSpace.Entities.PlayerShip`.

`query target:"entities"` returns every factory keyed by type name, plus any registered providers, in one object.

Snapshots include public instance properties whose type is in a small allowlist: numeric primitives, `bool`, `string`, enums (serialized as their name), `Vector2`, `Vector3`, and `Color` (split to `R/G/B/A`). Reference types like `Sprite`, `Layer`, and the engine itself are skipped — no recursion, no circular-ref blowups. Properties whose getter throws are skipped silently.

A property the agent expects but doesn't see in the snapshot is almost always either non-public, of a non-allowlisted type, or throws on read.

## Setting Values (Zero Config)

`set entity:"Player" prop:"X" value:50.0` looks up the factory for `Player`, takes the first live instance, and assigns via reflection. Errors are specific: missing factory, no live instances, non-existent property, non-writable property.

`value` can be a JSON number or a JSON string. A number converts to the target property's type via `Convert.ChangeType` — this covers `int`, `float`, `bool` (nonzero → `true`), and enums (by ordinal). A string also converts via `Convert.ChangeType` — `value:"true"` sets a `bool`, `value:"7"` sets an `int`, and `value:"boss"` sets a `string` directly. Enums only accept a numeric ordinal, not a name string. Registered custom setters (below) only ever receive a `double`, so send a numeric `value` when targeting one.

## Custom Providers and Setters (Optional)

Use these only for state that *isn't* a plain entity property — typically derived values like `Score`, `Lives`, `current wave`, or a curated projection that hides internals.

```csharp
Engine.RegisterStateProvider("hud", () => new { Score = _score, Lives = _lives });
Engine.RegisterValueSetter("Player", "Health", v => player.Health = (int)v);
```

A registered name takes precedence over reflection — handy when you want a concise view rather than the full property dump.

Providers and setters live on the screen that registered them and disappear on screen exit. The agent can detect a screen change with `query target:"screen"`.

## Capturing Screenshots

`record_next_screenshot path:"out.png"` doesn't capture anything by itself — it arms a pending request. The back buffer for the frame you want isn't rendered until `Draw()` runs, so capture is deferred to the end of the *next* `Draw()` call. **Follow it with a `step`** to trigger that draw and write the PNG response. An armed capture prevents draw suppression and delays `quit` until capture completes.

Captures queue: arming several, even one per stepped frame, writes every file in order. While a capture waits for its draw, the step gate grants no further frame, so each capture shows the frame it was armed after even when MonoGame runs several Updates per Draw. Captures armed with no step between them share one draw and get the same image.

## Gotchas

- **stdout carries more than replies.** KNI prints factory-registration lines at startup, and any `Console.WriteLine` in game code lands there too. Use `--frb-auto-out` for a reply-only file; a client reading stdout instead must skip lines that don't start with `{`.
- **Type names, not lowercase aliases.** `query target:"Player"` works; `query target:"player"` returns `unknown query target` unless you explicitly registered a `"player"` provider.
- **Screen-scoped providers.** Custom providers registered in `GameScreen.CustomInitialize` don't exist while on `TitleScreen`. Reflection-based entity queries work only for types whose factories have been created — i.e., on the screen that owns them.
- **`Engine.Gum.Cursor` and `Engine.Gum.Keyboard` are null while automation is active.** Both cast to Gum's concrete types, and automation has installed its own; read `Gum.Forms.FormsUtilities.Cursor`/`Keyboard` instead. Two injected presses within `ICursor.DoubleClickThreshold` of stepped time register as a double press and double click exactly as a real mouse would (a `TextBox` selects all its text on the second push).
- **`quit` calls `Game.Exit()`.** If the game is not yet initialized (e.g. in tests), the call is swallowed silently.
- **The reader survives transient stdin EOF (e.g. a FIFO whose writer disconnects between sends) and keeps listening** rather than dying — it only stops for good on a real read error. Don't wire stdin to a shell-redirected named pipe that closes between commands unless you're relying on this; a persistently-open pipe is still the more predictable setup.
