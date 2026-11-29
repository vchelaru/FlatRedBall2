# IGB4 — Game Design

Match-3 hex-grid shooter in the Puzzle Bobble genre. New FRB2 sample, shapes only (every visual is a
Gum shape inside an entity, no PNGs).

## Core loop
- Endless hex grid scrolls down **smoothly and continuously**. New rows scroll on from a few buffer
  rows kept above the visible screen (no fade-in).
- Shooter sits at the **bottom, horizontally centered**. In future team mode, shooters spread along
  the bottom.
- Player aims and fires balls upward. Shots **bounce off side walls**. A shot sticks to any grid ball
  it reaches, including off-screen buffer rows; with nothing above, it flies off and is destroyed.
- Matching 3+ same-color removes them, plus any balls left unconnected. The whole removed group pops (nothing falls).
- **Game over**: a ball **attached to the grid** touches the shooter's collision shape (a visible
  circle). Popping balls never trigger it.

## Firing
- Aim guide: dotted line with a tunable length, following wall bounces up to that length. Length
  can be reduced or set to 0 as a handicap later.
- Aim angle clamped ~10° short of horizontal on each side (tunable).
- Can fire while other shots are in flight.
- Fire cooldown: 0.35 s, tunable. Tuning values live in `samples/IGB4/IGB4.Common/Content/igb4.tuning.json` (hot-reloads).
- Next balls are an **in-world line** of 2–3 balls that slide into the shooter on the cooldown (no HUD
  preview).
- Ball colors drawn from the full palette of **5 colors** (no visible-grid filter, no rerolls).

## Scoring
- Popped and dropped balls both score.
- `multiplier = 1 + (streaks + ballsPast3) / 10`
- Points = balls scored × base value × multiplier.
- Streak continues on any shot that matches 3+ (balls leave the grid); a shot that only attaches
  breaks it. With overlapping shots, streak is judged per shot **in landing order**.

## Speed
- Base scroll speed rises smoothly with elapsed time (tunable start, rate, cap).
- Speed-up button is **held**: speed accelerates from base toward a larger value while held, so a
  light tap gives a tiny boost. No score benefit (it matters later in versus mode).

## Grid
- Width tunable, starting at **12** balls.
- Row colors fully random for now; clustering bias only if play needs it.

## Input
- Controls:
  - Mouse: relative mouse mode during play (cursor hidden and held in the window; horizontal movement turns the aim, tunable degrees per pixel); left click fires on press; hold right click to speed up. Released on pause, game over and focus loss.
  - Touch: a held touch aims toward the finger; lifting the finger fires.
  - Keyboard: Left/Right or A/D rotate aim, Space fires, hold Down/S to speed up.
  - Gamepad: left stick or D-pad rotates aim, A fires, hold right trigger to speed up.
- Single player: no device picking; mouse, keyboard, and any gamepad all control the one shooter.
- Multiplayer (later): each player picks their input device (mouse, keyboard, gamepad); all work. Required for
  same-screen multiplayer.

## HUD
- Score (bottom-left) and multiplier (bottom-right) in the thick bottom band of the plum frame, no
  pills: a small uppercase letter-spaced lavender label ("SCORE" / "MULTIPLIER") over a large value
  (score in off-white N0, multiplier in ballerina pink), mirrored with equal margins.
- Score popups: each award shows "+N" (N0) near the score, rising and fading (~0.8 s, pink);
  rapid awards get separate, non-overlapping popups.

## Palette
- Starting palette (more palettes may come later). Ball colors: ballerina pink `#F7B6C8`, cranberry `#B8264A`, sky blue `#5BC0F8`, orange
  `#FF9A3D`, butter yellow `#FFE27A`. Keep them well separated in hue and lightness.

## Game over
- A Gum game-over component drawn over the frozen game screen (could move to its own screen later).
- Shows: final score, best streak, balls cleared, time survived. With multiple players, shows each
  player's stats.
- A "Play again" button (Gum Forms) that is auto-focused, so gamepad alone can restart. Briefly
  ignore input when the overlay opens so a held fire doesn't skip it.

## Pause
- Esc / gamepad Start toggles pause using the built-in `PauseThisScreen()`/`UnpauseThisScreen()`,
  with a Gum Resume/Restart overlay (auto-focused, same as game over).
- `Screen.CustomActivity` keeps running while paused, so grid scroll and speed ramp must live in
  entity activity or check `IsPaused`.

## Visual style (in progress)
- Mood: alive, bubbly, happy.
- Deep navy field `#1B2340` inside a plum frame `#3A2E5C` that wraps all four sides (rounded rect, bottom included); no background bubbles.
- Balls never touch: visual radius ~93% of the cell radius (tunable), leaving a small gap; collision radius unchanged.
- Balls: glossy, with a white highlight ellipse and a soft dark outline.
- Ambient motion (visual only, never affects collision): random sparkle glints on ball highlights.
  No pulsing/breathing (tried and rejected).
- Shooter: plum base, with a small purple triangle pointer orbiting it in the aim direction; collision
  circle shown as faint dots; dotted aim guide.
- Pops: the whole removed group (matched + unconnected) pops one at a time, outward from the impact point (nearest first), with the gap between pops shrinking each time (accelerating
  stagger), so big clears speed up into a rapid chain. Other event effects wait for the final
  background.
- Pop stagger tuning (starting values): first gap 70 ms, each next gap x0.85, minimum gap 12 ms.
- Removal is instant: on a match, the ball entities are destroyed right away (gone from collision,
  gameplay responds immediately) and replaced by visual-only pop entities that carry just the
  staggered pop animation.
- HUD: score and multiplier in plum pills at the bottom corners.
- Overlays (game over, pause): plum `#3A2E5C` rounded panel over the board dimmed ~60%. Buttons are
  pills: focused = ballerina pink fill `#F7B6C8` with plum text and a pink focus ring; unfocused =
  muted purple `#4A3D72` with light text. Stat labels in pale lavender, values right-aligned.

## Tech
- Gum mode 3: `.gumx` project + `gumcli` codegen. Use `gumcli` for as much of the Gum work as
  possible (scaffolding, components, check, codegen). Ball, shooter, and HUD are Gum components.

- Projects: a shared core (Common) project holding all game code + a KNI desktop head. A web
  (BlazorGL) head is wanted and gets added next, on the same core.

## Build constraints (apply from the first version)
- Purpose: the sample is an AI-usability test. Log every friction point in FRB2 *and* Gum (API,
  XML docs, skills, gumcli) and report it with suggested improvements.
- Networked multiplayer later: keep game state separate from visuals, drive the simulation from
  input commands per shooter (not raw device reads), use seeded RNG (no unseeded `Random`), keep
  logic deterministic and frame-rate independent, and never assume a single shooter.
- Web must "just work": every web failure hit while building IGB4 ends in a durable fix (skill,
  engine, or template/project-setup change), never only a one-off patch in the sample.
- Web: no direct file IO, threads, or reflection-heavy code in the core project; stay
  AOT/trim-safe and load content through the engine's content paths.

## Later (not now)
- Sound.
- Same-screen multiplayer (multiple shooters), versus mode where combos speed up the opponent /
  send lines, network multiplayer.
