---
name: gum-integration
description: "Gum Integration in FlatRedBall2. Use when working with UI, HUD, menus, buttons, labels, text display, StackPanel, Panel, layout, Gum Forms controls, Add, AddOverlay, screen-space vs world-space UI, blurry or low-res text, FontSize, text opacity/alpha, or any Gum-related question. Also trigger when user asks about displaying text on screen."
---

# Gum Integration in FlatRedBall2

> UI composition is a human task — AI should scaffold named controls in a flat list and let the human compose the layout in the Gum Tool. Do not try to hand-author a polished visual hierarchy in code.

Gum is FlatRedBall2's UI system, backed by the `Gum.MonoGame` NuGet package. It is **automatically initialized** by `FlatRedBallService.Initialize` — no setup required. Gum also bundles `Gum.Shapes` (dashed strokes, gradients, drop shadows) and can render in **world space**, not only screen-space UI — so it's the home for advanced shape visuals that FRB's `AARect`/`Circle`/`Polygon` don't provide (see `shapes`).

## Three Gum Usage Modes

Choose the mode that matches the project setup (see `gumcli` skill for how to create the project):

| Mode | Description | When to use |
|------|-------------|-------------|
| **Code-only** | No `.gumx` file. All controls created in C# with `new Button()` etc. | Prototypes, no Gum editor needed |
| **Project + dynamic access** | `.gumx` loaded; retrieve named elements at runtime via `GetFrameworkElementByName<T>()` | Editor integration, no codegen |
| **Project + codegen** | `.gumx` loaded + gumcli generates strongly-typed C# classes; instantiate and use typed properties directly | Best DX; recommended for new projects |

## Two Levels of Gum API

### Forms Controls — interactive UI (`Gum.Forms.Controls`)

High-level controls with built-in click, hover, focus, and Tab/accessibility keyboard navigation:

| Control | Use for |
|---------|---------|
| `Button` | Clickable buttons |
| `Label` | Display-only text |
| `TextBox` | Text input |
| `CheckBox` | Toggle on/off |
| `StackPanel` | Vertical/horizontal layout container |
| `Panel` | Free-layout container |

Use Forms controls for menus, buttons, and any interactive element. `Label` is also the right choice for simple score/status text.

### Visual Types — non-interactive rendering (`Gum.GueDeriving`)

Raw visual objects with no built-in input handling. Use these for non-interactive HUD elements — health bars, icons, solid-color shapes — when no Forms control fits:

| Type | Use for |
|------|---------|
| `TextRuntime` | Text with custom `FontSize`/`FontScale` not exposed by `Label` |
| `RectangleRuntime` | Rectangle with `FillColor`/`StrokeColor`, optional `CornerRadius`; unfilled by default, so set `IsFilled = true` for a solid fill (health bars, UI frames) |
| `SpriteRuntime` | Textured image |
| `CircleRuntime` | Anti-aliased circle; `IsFilled = true` for a fill, `StrokeColor` for an outline (Gum.Shapes package) |
| `ArcRuntime` | Anti-aliased arc/ring segment (Gum.Shapes package) |
| `SvgRuntime` | Vector SVG drawing (Gum.Shapes package; `Gum.GueDeriving` namespace) |

```csharp
using Gum.GueDeriving;

// Health bar fill
var fill = new RectangleRuntime { Width = 100, Height = 12, IsFilled = true, FillColor = Color.Red };
fill.Anchor(Anchor.TopLeft);
fill.X = 20; fill.Y = 20;
Add(fill);

// Shrink it as health decreases:
fill.Width = _health / _maxHealth * 100f;
```

**Rule: use Forms controls for interactive elements. Use visual types directly for non-interactive HUD (health indicators, icons, status bars).**

**SVG:** `Add(new SvgRuntime { SourceFile = "Art/logo.svg", Width = 128 })` (needs `using Gum.GueDeriving;`). Use `entity.Add(svg)` for world space; it pans and zooms with the camera. Which SVG features and color options work is up to Gum, so check Gum's SVG docs instead of assuming.

## Quick Start

```csharp
// Always import BOTH — Forms controls and Wireframe (Anchor/Dock) live in different namespaces:
using Gum.Forms.Controls;  // Label, Panel, StackPanel, Button, etc.
using Gum.Wireframe;        // Anchor, Dock

// In Screen.CustomInitialize():
var button = new Button();
button.Text = "Click Me";
button.Click += (_, _) => Debug.WriteLine("clicked");

Add(button);   // pass FrameworkElement directly
```

## Add / Remove (Gum elements)

`Add` registers the element for rendering **and** per-frame input updates (cursor, clicks, hover, keyboard). All Forms controls work out of the box — no additional input wiring needed.

Always use `Add` instead of adding directly to `RenderList`:

```csharp
Add(button);          // FrameworkElement
Add(textRuntime);     // GraphicalUiElement (low-level visual)
Remove(button);
Remove(textRuntime);
```

FRB2 draws only Gum elements parented under one of its roots: `Camera.UiRoot` (`Add`), `Camera.ScreenSpaceRoot` (`Add` with a screen-space layer), or `Screen.OverlayRoot` (`AddOverlay`). `element.AddToRoot()` lands in `OverlayRoot` too, because FRB2 makes it Gum's `Root`, but `AddOverlay` says so explicitly.

**`AddToManagers(SystemManagers.Default, null)` renders nothing.** It registers the element with Gum's own renderer layers, which FRB2 never draws, so the element stays invisible with no error.

## Displaying Text (HUD, Score, Labels)

**Option A — `Label` (preferred)**:

```csharp
var scoreLabel = new Label();
scoreLabel.Text = "0";
scoreLabel.Anchor(Anchor.TopRight);
scoreLabel.X = -20;
scoreLabel.Y = 20;
Add(scoreLabel);

// Update at runtime:
scoreLabel.Text = _score.ToString();
```

**Option B — `TextRuntime` (low-level)**: Use only when you need `FontSize`, `FontScale`, etc. not exposed by `Label`.

```csharp
using Gum.GueDeriving;   // TextRuntime lives here, NOT Gum.Wireframe

var scoreText = new TextRuntime { Text = "0", FontSize = 48 };
Add(scoreText);
```

For `Label`, text styling still lives on the underlying `TextRuntime`. Changing `Label.Text` updates content only; change the visual for `FontSize`/`Color`/opacity:

```csharp
using Gum.GueDeriving;

if (scoreLabel.Visual is TextRuntime text)
{
    text.FontSize = 28;
    text.Color = Color.White;
    text.Alpha = 180; // 0..255 opacity
}
```

With Gum codegen, many text instances are already typed as `TextRuntime` properties (for example `mainMenu.TitleText`), so set `FontSize`/`Color`/`Alpha` directly there.

**The `is TextRuntime` cast only holds for the default visual.** A `.gumx`-authored custom Label component makes `Visual` something else, so the cast silently no-ops. Use `scoreLabel.Visual.GetGraphicalUiElementByName("TextInstance")` instead — Gum's own `Label` looks up its text part by that same name, so any custom Label component already needs an instance called `TextInstance` for `Label.Text` to work.

See also: Gum's [controls](https://docs.flatredball.com/gum/code/controls) and [styling individual controls](https://docs.flatredball.com/gum/code/styling/code-only-styling/styling-individual-controls) docs for state-safe styling — a highlight/push/focus state change can revert a color set this way.

## Render Ordering (Layers / Z)

**Unlayered renderables draw behind layered ones.** Gum elements added without a layer will be hidden behind any layered game objects. Always assign Gum UI to an explicit layer.

Within the same layer, items sort by Z. Within the same layer and Z, insertion order is preserved (stable sort).

## UI Layers

Most games need one or more UI layers. Create them in `CustomInitialize` and add them to `Layers` in back-to-front order. Gum elements on a layer draw on top of all unlayered world objects and on top of lower-indexed layers.

**Three common UI layers** (create only what the game needs):

| Layer | Purpose | Examples |
|-------|---------|----------|
| **InGameUI** | Transient visuals attached to world position or floating near entities | Floating damage/heal numbers, "+100" score popups, level-up announcements, entity health bars |
| **HUD** | Persistent screen-anchored status display | Score, health bar, fuel gauge, minimap, timer |
| **TopUI** | Modal overlays that block gameplay | Pause menu, "Exit game?" confirmation, options screen, critical messages |

> For pause menus (TopUI), also call `PauseThisScreen()` / `UnpauseThisScreen()` to actually freeze entity activity — adding the overlay alone does not pause the game. See the `screens` skill.

```csharp
// In CustomInitialize — order matters: later = drawn on top
var hudLayer = new Layer("HUD");
Layers.Add(hudLayer);

// Add Gum elements with the layer: parameter
var scoreLabel = new Label();
scoreLabel.Text = "Score: 0";
scoreLabel.Anchor(Anchor.TopLeft);
scoreLabel.X = 10; scoreLabel.Y = 10;
Add(scoreLabel, layer: hudLayer);
```

**When to create which layers:**
- **HUD only** — most games (score, health, fuel, timer)
- **HUD + TopUI** — games with a pause menu or confirmation dialogs
- **InGameUI + HUD** — games with floating combat text, score popups near enemies, or entity health bars
- **All three** — RPGs, complex action games with both world-space feedback and modal menus

## Screen-Space vs World-Space

**Screen-space (default)**: `screen.Add(element)` places elements in Gum's native coordinate system (pixels, Y-down, origin top-left). Use for HUDs, menus.

**World-space**: `entity.Add(element)` places a Gum element at the entity's world position. It follows the entity, shifts when the camera pans, and scales with `Camera.Zoom` like any world object. With `Camera.PerspectiveDistance` set, the entity's Z also scales and offsets it (see `camera`). The visual is automatically removed when the entity is destroyed. `entity.IsVisible = false` hides it — don't reach into `element.Visible`.

## Overlay vs Camera UI: Rendering Quality

`Add()` parents UI under the camera's `UiRoot`, whose canvas matches the design resolution. Gum generates font bitmaps at `FontSize` design pixels; the render batch upscales them by `Camera.PixelsPerUnit`. At 2× (e.g. 480→960 window), a 22px font bitmap renders at 44px — each source pixel becomes a 2×2 block on screen, visibly lowering quality.

`EngineInitSettings.UseFontOversampling = true` (off by default) turns on Gum's `TextRuntime.UseFontOversampling`, which rebuilds the font at the upscaled size instead of stretching it — this fixes the blur here too, as long as `Font` points at a real `.ttf` rather than a system font name (see the `.ttf` note near the end of this skill).

`AddOverlay()` parents UI under `Screen.OverlayRoot`, sized to the back-buffer and rendered 1:1. `FontSize=22` generates a 22px bitmap rendered at 22px — sharp at any `PixelsPerUnit`. AddOverlay() renders 1:1 regardless and needs no font rebuild — still the simplest option when a system font name is unavoidable.

`Add()`'s `PixelsPerUnit` also bakes in `Camera.Zoom` — so HUD zooms whenever you animate `Zoom` for a cinematic effect. `AddOverlay()` is immune to this too, but it's screen-wide and can't be confined to one camera's viewport in split-screen. For a per-camera, zoom-immune HUD (e.g. one player's minimap border that shouldn't zoom with their camera), pass a `Layer { IsScreenSpace = true }` to `Add()` instead — it parents to `Camera.ScreenSpaceRoot`, which tracks the window-vs-design-resolution scale but not `Zoom`.

**A font is never rebuilt while its size is animating.** A rebuild costs tens of milliseconds and re-rounds every glyph width to whole pixels, so a rebuild mid-animation stalls the frame and visibly shifts letter spacing. Build the largest size the animation will reach and scale the bitmap down from it. Each kind of resizing below says how.

### Three kinds of text resizing

- **The display changes size** (window resize, a phone whose resolution varies per player). Oversampling rasterizes at `FontSize × zoom` (times `GlobalFontScale`), above or below `FontSize`, so `Add()` UI left at its design `FontSize` and `FontScale = 1` is already exact at any window size, from the first frame. `AddOverlay()` renders 1:1.
- **Landmine: oversampling ignores `FontScale`.** The drawn size is `FontSize × FontScale × zoom` but the raster is `FontSize × zoom`, so a `FontScale` other than 1 draws a resampled raster. Never pre-scale text for the zoom (`FontSize = size × zoom`, `FontScale = 1 / zoom`): oversampling then applies the zoom twice and live text comes out blurry. Text rendered into a render target through `GumBatch` is not oversampled at all, so that pre-scaling is right only there, at the target's scale.
- **The text animates its size** (a score popup that grows or bounces, an announcement that scales in). Never animate `FontSize`: every new size builds a new font atlas, stalls the frame and jitters the kerning. Set `FontSize` to the animation's end size (or its largest size), and animate `FontScale` from there, at or below 1. Since oversampling ignores `FontScale`, the animation never rebuilds the font, and a scaled bitmap looks fine in motion.
- **The zoom animates** (a `Camera.Zoom` tween, an eased `DisplaySettings.ResolutionWidth`/`ResolutionHeight`, a window-resize drag). The engine handles this: while any camera's zoom differs from its own previous frame, `FlatRedBallService.Draw` sets `TextRuntime.OversamplingRegenerateThresholdPixels` to `float.MaxValue`, and once every zoom has held still for 3 frames and 0.15 s (`FontOversamplingZoomFreeze`) it restores the game's own value, so Gum rebuilds once at the final size. A zoom-out keeps the larger font until then, and a zoom-in shows stretched text until it settles.

Coordinate values for overlay elements are in back-buffer pixels (design coords × `PixelsPerUnit`). For hit-testing overlay UI from world-space cursor input:

```csharp
float s  = Camera.PixelsPerUnit;
float cx = (worldPos.X - Camera.Left) * s;
float cy = (Camera.Top - worldPos.Y)  * s;
```

## Loading Gum Screens from a .gumx Project File

When a `.gumx` project is loaded (via `EngineInitSettings.GumProjectFile`), you can instantiate a Gum screen defined in the project and add it to the FRB2 screen (e.g., as a background visual):

```csharp
using Gum.Forms;     // GetFrameworkElementByName extension method
using Gum.Managers;  // ObjectFinder
using Gum;           // ToGraphicalUiElement — easy to miss, different namespace from Gum.DataTypes

var gumScreenSave = ObjectFinder.Self.GumProjectSave.Screens
    .Find(s => s.Name == "MainMenuScreen");
Add(gumScreenSave!.ToGraphicalUiElement());
```

- `using Gum;` is required even though `ScreenSave` lives in `Gum.DataTypes` — the extension method is in `Gum`. The `MonoGameGum` forwarder for this call is `[Obsolete]`; it still compiles but warns.
- **This only works for a project Gum itself loaded** (via `GumProjectFile`). Assigning `ObjectFinder.Self.GumProjectSave` from your own `GumProjectSave.Load(...)` leaves the runtime half-configured — `ToGraphicalUiElement()` then builds children and throws `NotImplementedException` deep in `UnitConverter.ConvertToGeneralUnit`, which reads like bad data rather than bad setup.
- **`GumProjectFile` path must NOT include `Content/`** — Gum's `FileManager` is already rooted at the MonoGame `Content/` directory. Use `"GumProject/GumProject.gumx"`, not `"Content/GumProject/GumProject.gumx"`. The double-`Content` causes a runtime load failure.

### If the project was created with gumcli

`gumcli new` scaffolds the project with **all standard Forms controls already included** as component and standard files (Button, TextBox, CheckBox, ListBox, etc.). These are immediately available — no additional setup required.

**Prefer defining Forms control instances in Gum XML files** (screen `.gusx` or component `.gucx`) rather than creating them purely in C# code. XML-defined instances are visible in the Gum editor so designers can adjust layout and visuals without touching code. Only instantiate controls in C# when they are fully dynamic (e.g., a variable-length list driven by runtime data).

### Mode 2 — Dynamic access via Get calls

When the Gum screen XML is loaded with `ToGraphicalUiElement()`, any Forms control instances declared in it are constructed and wired automatically — just hook up events in C#:

```csharp
// using Gum.Forms;            // GetFrameworkElementByName extension method
// using Gum.Forms.Controls;   // Button, Label, etc.
// using Gum;                  // ToGraphicalUiElement

var root = gumScreenSave!.ToGraphicalUiElement();
Add(root);

// Retrieve a named instance and hook up events:
var startButton = root.GetFrameworkElementByName<Button>("StartButton");
startButton.Click += (_, _) => MoveToScreen<GameScreen>();
```

- `GetFrameworkElementByName<T>` is an extension method in `Gum.Forms` — add `using Gum.Forms;`.
- `Button` and other Forms types are in `Gum.Forms.Controls` — do **not** use `MonoGameGum.Forms.Controls`; those wrappers are `[Obsolete(error: true)]`.
- Forms controls (`new Button()`, etc.) created in C# still use built-in default visuals unless the project includes matching component files. Mix freely.

### Mode 3 — Codegen (strongly-typed)

After running `gumcli codegen`, each Gum screen and component gets a generated C# class **with the same name as the Gum XML element** (use the `Gum` suffix on element names — see the `gumcli` skill — to avoid colliding with FRB2 `Screen` subclasses). Instantiate the class directly — no `ToGraphicalUiElement()` or string-based lookup needed:

```csharp
// Gum element "MainMenuScreenGum" → generated class MainMenuScreenGum:
var mainMenu = new MainMenuScreenGum();
Add(mainMenu);

// Properties match the instance names defined in the Gum XML:
mainMenu.StartButton.Click += (_, _) => MoveToScreen<GameScreen>();
mainMenu.QuitButton.Click += (_, _) => Exit();
```

- Generated classes inherit from `Gum.Forms.Controls.FrameworkElement`. The parameterless constructor builds the visual tree from a `[ModuleInitializer]`-registered template — just `new XxxGum()` and `Add(...)`.
- Accessing a property that doesn't exist is a compile error — much safer than string-based `GetFrameworkElementByName`.
- State categories on a component generate `enum` types and nullable property setters that apply the state on assignment (e.g., `card.SuitState = CardGum.Suit.Hearts`).
- After any edit to the Gum XML, re-run `gumcli codegen` before referencing new/renamed instances in C#.

## Showing / Hiding a Control

The API differs by type:

- **`FrameworkElement`** (Label, Button, etc.) — use `IsVisible`:
  ```csharp
  label.IsVisible = false;
  label.IsVisible = true;
  ```
- **Visual types** (`RectangleRuntime`, `TextRuntime`, `SpriteRuntime`) — use `Visible`:
  ```csharp
  rect.Visible = false;
  rect.Visible = true;
  ```

## Gotchas

- **"Keyboard navigation" on Forms controls means Tab/accessibility focus only — not arrow keys.** Game action menus (battle commands, pause menus) require custom logic: maintain a `_selectedIndex` int and drive selection with `WasKeyPressed(Keys.Up/Down/Left/Right)` in `Screen.CustomActivity`. Apply visual highlight by toggling a property on the selected element. Do not try to use `Button.IsFocused` or `OnKeyDown` for this — Forms focus is designed for form tab-order, not game input.
- **Namespace**: `TextRuntime` is in `Gum.GueDeriving` (`MonoGameGum.GueDeriving.TextRuntime` is a deprecated compatibility shim). Forms controls (`Button`, `Label`, etc.) are in `Gum.Forms.Controls`. `Anchor`/`Dock` enums are in `Gum.Wireframe`. `GetFrameworkElementByName` extension is in `Gum.Forms`. Visual types (`TextRuntime`, `RectangleRuntime`, `CircleRuntime`, `ArcRuntime`, `SpriteRuntime`) are all in `Gum.GueDeriving`; the old `ColoredRectangleRuntime`, `ColoredCircleRuntime` and `RoundedRectangleRuntime` are obsolete (use `RectangleRuntime` with `CornerRadius` for rounded corners). Do **not** use `MonoGameGum.Forms.Controls` — all types there are `[Obsolete(error: true)]`.
- **Visibility by type** — `FrameworkElement` uses `.IsVisible`; visual types (`RectangleRuntime`, etc.) use `.Visible`. Do not use `element.Visual.Visible` directly on FrameworkElement.
- **`Label` style knobs (`FontSize`, `Color`, `Alpha`) are on `label.Visual`, not `Label` itself.** Cast to `TextRuntime` for the default visual; use `GetGraphicalUiElementByName("TextInstance")` when the project gives `Label` a custom component (see *Displaying Text* above).
- **`Add()` upscales fonts** when the window is larger than the design canvas (`PixelsPerUnit > 1`). `EngineInitSettings.UseFontOversampling` (off by default, see *Overlay vs Camera UI: Rendering Quality* above) fixes this for `.ttf`-backed fonts; `AddOverlay()` is still the simplest fix for a system font name.
- **Gum coordinates are screen pixels, Y-down** — opposite of the game world (Y-up, centered). Use `Anchor`/`Dock` to avoid hard-coding pixel positions.
- **Projected world coordinates under zoom** — `Camera.WorldToScreen` gives viewport pixels, but Gum applies zoom scaling during render. For projected Gum overlays (selection rectangles, tile highlights), convert viewport-pixel coordinates into Gum canvas units using zoom compensation (`1 / Camera.Zoom`) to avoid double-scaling drift.
- **Initialize order**: Do not create Gum elements before `FlatRedBallService.Initialize`.
- **Containers take clicks, plain visuals don't.** Any Container takes cursor events by default, and every Forms control (`Label` included) is a container, so it does too. `Text`, `Sprite`, `Svg` and shapes don't. Inside a Button component, a child container used only for layout steals hover and click from the Button: give that container `HasEvents = false`, and use `Text`, not `Label`, for captions. Leave the root's `ExposeChildrenEvents` alone, since buttons may have children that should take clicks.
- **`FormsUtilities.Cursor.VisualOver` (the Gum element under the pointer) is not a plain "over UI" check.** A full-screen Gum screen root counts as over everywhere, so `!= null` blocks every board tap; setting `HasEvents = false` on the root did not stop it. Ignore the screen root when gating game input under buttons. (`ICursor.WindowOver` is obsolete.)
- **Gate per-frame writes to `Text`, `SourceFile`, and font properties (`Font`, `FontSize`, `IsItalic`) on an actual change.** These setters have no same-value check: `Text` re-runs localization and BBCode parsing, font properties re-resolve the font, and `SourceFile` re-resolves the texture through the content loader and runs a full `UpdateLayout()` on every assignment. Position, size, and `Visible` setters already skip equal values, and `Color`/`Alpha` are plain field writes, so those are safe to assign every frame.
- **No persistence across screen transitions** — Gum elements are fully cleaned up. Add them fresh in each screen's `CustomInitialize`.
- **World-space Gum has no offset from its entity.** The engine writes `X`/`Y` of the element passed to `entity.Add` every frame, so values you set on it are lost and it always sits at the entity's position. To offset it, add a `ContainerRuntime` to the entity and position your element inside the container. The element is placed by its own origin, which defaults to top-left, so set `XOrigin` and `YOrigin` to `Center` to center it on the entity.
- **World-space Gum rotates with its entity.** The engine also writes the element's `Rotation` every frame (entity `AbsoluteRotation`, same CCW sign as Gum), so a `Rotation` you set on it is lost, and there is no opt-out yet. The element turns about its own origin. To make an offset element swing around the entity like a Sprite, pass a `ContainerRuntime` (default top-left origin, so it sits at the entity position) to `entity.Add` and position your element inside it.
- **World-space Gum draw order.** An entity-attached element sorts at its entity's Z on the entity's layer, so it draws behind layered objects when the entity has no layer, and a screen-space layer has no effect on it.
- **For Gum behavior/API questions, check `Gum/docs/` in the sibling `Gum` repo checkout before grepping Gum source.** `Gum.MonoGame` ships as a compiled NuGet package with no source; the sibling repo (usually cloned alongside `FlatRedBall2` under the same GitHub root) has both `docs/` and source, and the docs usually answer it faster. Fall back to source only when the docs don't cover the specific mechanism.
- **A system font family name (`Font = "Arial"`) is a portability trap** — present on your Windows dev machine, absent on Linux/macOS/mobile, and always absent on the web. A missing font fails silently, falling back to KernSmith's embedded 18px placeholder. Ship a project-relative `.ttf` instead — set `Font` to a path ending in `.ttf` (e.g. `"Fonts/MyFont.ttf"`) and it's read directly, no `RegisterFont` call needed; see `gum-packaging` for bundling it.

- **Radial-gradient circle (soft glow or wash).** On a `CircleRuntime` set `IsFilled = true`, `StrokeWidth = 0` (the default draws a white outline), `UseGradient = true`, `GradientType = GradientType.Radial` (`Gum.Managers`), and `GradientOuterRadius` to the radius. `GradientX1`/`GradientY1` default to the top-left corner, so set both to the radius to center the gradient in a `Width = Height = 2 × radius` circle. The center color is `FillColor`; the rim color is `Color2` (use alpha 0 to fade out).
- **Glow along a line or wall.** A `RectangleRuntime` with `UseGradient = true` and the default `Linear` type fades from `FillColor` at `(GradientX1, GradientY1)` to `Color2` at `(GradientX2, GradientY2)`, in pixels from the shape's top-left with Y down. Build one strip per side of the wall, and fill each outer corner with a depth-sized square whose `GradientType` is `Radial`, centered on the corner point, so nothing overlaps and no seam shows. A `HasDropshadow` rectangle drew no shadow in this setup.
- **Keep gradient shapes from piling up.** Where three or more translucent gradient shapes overlap, the shape renderer's per-layer noise shows as faint streaks, so cover each pixel with one or two. Place world-space pieces inside one `ContainerRuntime` added to an entity; child `X`/`Y` are in Gum units (Y down from the container, so use `-worldY`).
- **`using RenderingLibrary.Graphics;` makes `Layer` ambiguous.** `HorizontalAlignment`/`VerticalAlignment` live there, and so does a `Layer` that collides with `FlatRedBall2.Rendering.Layer`. Alias the one you use, e.g. `using Layer = FlatRedBall2.Rendering.Layer;`.
- **Gum runtime types need `SystemManagers.Default`, which only a real `Game` creates.** `new FlatRedBallService().Start<Screen>()` with no `Game` throws `InvalidOperationException` as soon as a screen constructs a `CircleRuntime` or `TextRuntime`, so a headless boot check works only for screens without Gum visuals.
- **Characters outside the project's `FontRanges` draw blank, with no error.** Gum bakes only the ranges listed in the `.gumx` (ASCII and Latin-1 by default), even when the `.ttf` has the glyphs. Add the code points for CJK or other non-Latin text with `gumcli edit`.
- **Gum checks text against the font on every `Text` or `Font` assignment and logs missing glyphs.** With a subset font, setting `Font` first checks the default "Hello World", and setting `Text` first checks the real text against the default font. Initialize with `Text = ""`, set `Font`, then set the real text.
- **`SvgRuntime` draws `.svg` files (desktop and web) through `Gum.Shapes.MonoGame`.** Its `HeightUnits` defaults to `MaintainFileAspectRatio`, which treats `Height` as a percentage, so set `HeightUnits = Absolute` for a fixed size.
- **A large SVG redrawn every frame can take most of the GPU time, because the cost grows with the pixels it covers.** Draw big, unchanging SVG art (a full-screen background) once into your own `RenderTarget2D`, show that texture, and redraw it when its on-screen size changes. Small SVG sprites don't need this. Gum's `IsRenderTarget` container is no substitute: by default it redraws its children every frame, and with `RenderTargetRefreshMode.Manual` it draws nothing through the `GumBatch` path FRB2 uses.
- **The first draw of each distinct SVG can cause a CPU hitch (15-25 ms measured on desktop)** while Apos.Shapes re-uploads its shape atlas. Drawing every SVG once during loading reduces these hitches but may not remove them all.

For headed screenshot diagnostics (zoom sweeps, overlays, full-frame vs smart-crop capture), use the `render-diagnostics` skill.

## Zoom-Safe Screen-Space Layout Rule

When you place Gum visuals by numeric `X`, `Y`, `Width`, or `Height` values that originate from screen pixels, keep all values in a single coordinate space:

- `Camera.WorldToScreen` returns viewport pixels.
- Gum visual properties are canvas units under camera zoom.

Use one conversion helper and apply it to both position and size:

```csharp
static float ToGumUnits(float screenPixels, float zoom)
  => zoom <= 0.0001f ? screenPixels : screenPixels / zoom;
```

Do not convert position but leave size unconverted (or vice versa). Mixed spaces cause drift and scale mismatch at non-1x zoom.

### Quick Validation Checklist (Any Runtime Gum Layout)

Before shipping code that computes Gum layout at runtime:

1. Verify the same conversion is used for `X`/`Y` and `Width`/`Height`.
2. Verify right-edge anchoring math with at least 2 zoom values (`0.5`, `2.0`).
3. Verify hidden/off-screen panel positions remain fully off-screen at those zoom values.
4. If values come from world projection, verify no double-scaling by comparing overlay alignment at zoom sweep values.

## Pattern: Transient World-Space Text (e.g., Floating Score)

Create a short-lived entity that owns a Gum visual at its world position:

```csharp
class ScoreFloater : Entity
{
    private float _lifetime;
    private TextRuntime _label = new TextRuntime { FontSize = 32 };

    public int Score { set => _label.Text = $"+{value}"; }

    public override void CustomInitialize()
    {
        VelocityY = 80f;
        Add(_label);   // world-space — floats up with the entity
    }

    public override void CustomActivity(FrameTime time)
    {
        _lifetime += time.DeltaSeconds;
        if (_lifetime > 1.2f) Destroy();
    }
}

// Spawn: var floater = Engine.GetFactory<ScoreFloater>().Create();
```

Physics moves the entity; the Gum visual follows automatically.

## Layout Essentials

### Anchor and Dock

`Anchor` and `Dock` (in `Gum.Wireframe`) are the primary layout tools:

```csharp
label.Anchor(Anchor.BottomRight);   // pin to corner; X/Y offset inward from there
panel.Dock(Dock.Fill);              // fill parent entirely
panel.Dock(Dock.SizeToChildren);    // shrink-wrap content (default for Panel)
```

Valid `Anchor` values: `TopLeft`, `Top` (centered horizontally), `TopRight`, `BottomLeft`, `BottomRight`, `Center`.
**`Anchor.TopCenter` does not exist — use `Anchor.Top` for centered-top placement.**

### StackPanel

Stacks children vertically (default) or horizontally with optional spacing:

```csharp
var menu = new StackPanel();
menu.Spacing = 8;
menu.Anchor(Anchor.Center);

menu.AddChild(new Button { Text = "Start" });
menu.AddChild(new Button { Text = "Quit" });
Add(menu);
```

For horizontal: `new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 }`.

## Reference Files

For detailed positioning/size units (XUnits, YUnits, WidthUnits, HeightUnits) and Panel documentation, see:
- `references/layout.md` — Full unit tables and additional layout patterns

Engine contributors: `-p:UseGumSource=true [-p:GumSourceRoot=<Gum checkout>]` builds the engine and samples against Gum source instead of the packages (see `Directory.Build.targets`); a web head needs its `bin/` and `obj/` deleted when switching.
