# Samples Catalog

Every sample under `samples/`, grouped by the `frb-skills/` skill it exercises. A sample appears under each skill it uses. A skill with no samples is marked **gap**: that is where the next sample should go.

`engine-overview` is the cross-cutting start-here skill and is not catalogued.

## Samples

| Sample | Genre | Pitch | Controls |
|---|---|---|---|
| `samples/AnimationChainCommonSample` | tech demo | Plays a `.achj` with only `FlatRedBall.AnimationChain.Common` and a raw `SpriteBatch`, no engine. | Space: toggle Walk/Idle. Escape: quit. |
| `samples/AnimationChainSample` | tech demo | `.achx` playback through `AnimationPlayer`, including Multiply/Add color operations. | Space: cycle chain. R: reload `hero.achx`. Escape: quit. |
| `samples/GlueLoaderScratch` | tech demo | Boots an FRB1 Glue project (`.gluj`) directly, with no Glue codegen. | Escape: quit. No other bindings in code. |
| `samples/GumFormsPopupTest` | test bed | Gum Forms ComboBox, Menu, and TextBox popups/hover added through FRB2 screens. | Mouse: open dropdown/menu, click outside to close, hover text box. Escape: quit. |
| `samples/IGB4` | match-3 shooter | Endless Puzzle Bobble-style hex grid that scrolls down; rules in a seeded fixed-step simulation, visuals in a Gum project (codegen). | Mouse: aim, left click fire, hold right to speed up. Left/Right or A/D: aim. Space: fire. Hold Down/S: speed up. Gamepad: stick/D-pad aim, A fire, right trigger speed up. Escape/Start: pause. |
| `samples/Mahjong` | tile matching | Standard 144-tile Mahjong solitaire (Turtle and four more layouts) with solvable seeded deals, hint/undo/shuffle, board zoom and pan, and a layout that follows any window shape; rules in a plain C# class, tiles are a codegen Gum component, desktop and web. | Click/tap a free tile to select, a matching free tile to remove the pair. Wheel or pinch: zoom. Drag: pan. Hint, Undo, Shuffle, Settings buttons. Escape: quit (desktop). |
| `samples/PlatformKing` | platformer | Two linked Tiled levels with double jump, cloud platforms, ladders, water, enemies, and breakable boxes. | A/D or Left/Right: move. Space: jump (hold higher, double jump). Up/Down: climb ladder, swim. Down: drop through cloud. Gamepad: left stick or D-pad, A to jump. Escape: quit. |
| `samples/ShmupSpace` | vertical shmup | Portrait shooter with hot-reloadable JSON tuning and a code-only Gum HUD. | Arrows/WASD or mouse: move. Space or mouse button: fire (hold to auto-fire). Title: Space/Enter/click to start. Escape: quit. |
| `samples/Solitaire` | card game | Klondike draw 3 built on a Gum project with tweened card moves, desktop and web. | Click stock: draw 3. Drag: move cards. Double-click: send to foundation. Ctrl+W (debug builds): show win screen. Escape: quit. |

## By skill

| Skill | Samples |
|---|---|
| `animation` | AnimationChainCommonSample, AnimationChainSample, PlatformKing, ShmupSpace |
| `audio` | **gap** |
| `automation-mode` | ShmupSpace, GlueLoaderScratch, IGB4, Mahjong |
| `camera` | PlatformKing (`CameraControllingEntity`), Mahjong (free aspect with the short side pinned, runtime `Zoom` with pan clamp) |
| `collision-relationships` | PlatformKing, ShmupSpace |
| `content-and-assets` | AnimationChainSample (`TitleContainer` streams), ShmupSpace (JSON config) |
| `content-hot-reload` | ShmupSpace (per-extension dispatch), PlatformKing, Solitaire (screen restart), Mahjong (screen restart) |
| `desktop-distribution` | **gap** |
| `entities-and-factories` | PlatformKing, ShmupSpace, Solitaire, IGB4, Mahjong |
| `glue-project-loading` | GlueLoaderScratch |
| `grid-movement` | **gap** |
| `gum-integration` | GumFormsPopupTest, ShmupSpace (code-only), Solitaire (Gum project), IGB4 (Gum project, world-space components), Mahjong (Gum project, world-space tile component) |
| `gum-packaging` | Solitaire |
| `gumcli` | Solitaire, IGB4 (`edit` ops, codegen), Mahjong (`edit` ops, codegen, `fonts`) |
| `hex-grid` | IGB4 (`HexGrid` layout math) |
| `input-system` | PlatformKing (keyboard, gamepad), ShmupSpace (keyboard, cursor), Solitaire (cursor drag, double-click), Mahjong (tap vs drag, wheel zoom, pinch through `TouchPanel`) |
| `levels` | PlatformKing |
| `multiplatform-conversion` | PlatformKing, ShmupSpace, Solitaire, Mahjong |
| `path-and-pathfollower` | **gap** |
| `performance` | **gap** |
| `physics-and-movement` | ShmupSpace (velocity) |
| `platformer-movement` | PlatformKing |
| `screens` | PlatformKing (level-to-level), ShmupSpace (title to game), Mahjong (title to game) |
| `shaders` | **gap** |
| `shadowdusk` | **gap** |
| `shapes` | ShmupSpace (`AARect`), PlatformKing (`TileShapes`) |
| `tile-grid` | **gap** |
| `tile-node-network` | **gap** |
| `timing` | ShmupSpace (fire cooldown) |
| `tmx` | PlatformKing |
| `top-down-movement` | ShmupSpace |
| `tweening` | Solitaire, Mahjong (`Bump` shake, removal lift) |

## Adding a sample

Add a row to **Samples**, then add its name to every skill row it exercises. Planned samples go in the skill table too, marked `(planned)`, so they have a home before they are built.
