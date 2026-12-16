---
name: multiplatform-conversion
description: "Adding a MonoGame web (WebGL2 / WebAssembly / browser) head to a FlatRedBall2 desktop project. Use when the user mentions web deployment, browser/WASM/itch.io targets, or asks to add web support to an existing game, or hits a browser-only failure (JSImport, user activation, AOT publish). Assumes you already have a working desktop sample — see sample-project-setup for the desktop bootstrap."
---

# Multi-Platform (Desktop + Web)

> References: `templates/frb2-multiplatform/` (minimal; proves the wiring, not the content story) and `samples/Solitaire/` (Gum package, raw content copied to the web head). Read Solitaire first when porting any non-trivial game.

## One engine, one Common

Both heads run on MonoGame and reference the same engine (`src/FlatRedBall2.csproj` / NuGet `FlatRedBall2.MonoGame`). There is no backend switch: Game1 and all game code are shared verbatim, and branch at runtime on `OperatingSystem.IsBrowser()` only where a browser genuinely differs.

## Project layout

Projects, mirroring `templates/frb2-multiplatform/`:

```
GameName/
  GameName.Common/            net10.0   game code + Content/, one csproj, default globbing
  GameName.Desktop/           net10.0   Program.cs, MonoGame.Framework.DesktopGL
  GameName.Web/               net10.0   browser-wasm head, MonoGame WebGL2
  GameName.slnx
```

The `Game` subclass (Game1) lives in `Common` so both heads instantiate the same type. Heads own only their entry points and platform-specific csproj wiring.

## Asset placement

Assets belong in `Common/Content/` by default. Only move to platform-specific folders if they won't work elsewhere (e.g., platform-specific UI sizes). Most art, audio, and data stay in `Common/` so both heads draw from a single source.

## Common

One `GameName.Common.csproj`: `net10.0`, default compile items, `MonoGame.Framework.DesktopGL` with `PrivateAssets="All"` (compile-only; each head picks its own MonoGame platform package), and a `ProjectReference` (or `FlatRedBall2.MonoGame` package) to the engine. Both heads reference it. See `samples/Solitaire/Solitaire.Common/`.

Desktop head: `MonoGame.Framework.DesktopGL`. Web head: `MonoGame.Framework.Native` plus `MonoGame.Runtime.Browser.WebGL2` (below).

**Landmine: list every `ProjectReference` target as its own `<Project Path>` in the `.slnx`.** Visual Studio's IDE-hosted NuGet restore only walks `ProjectReference`s among projects that are themselves listed as solution members — a project that exists on disk and is correctly referenced but missing from the `.slnx` builds fine via `dotnet build`/CLI `msbuild` (both walk the full reference closure regardless of solution membership) but fails with NU1105 ("not part of the current solution") the moment someone opens the `.slnx` in Visual Studio. So list the engine projects (`FlatRedBall2`, `AnimationChain.Common`, and `FlatRedBall2.Web` for a web head) alongside the game's own. `tests/FlatRedBall2.Tests/Packaging/SolutionMembershipTests.cs` checks this for every `.slnx` in this repo; there's no equivalent check for a downstream game project, so verify it by hand when scaffolding one.

No `Version` attribute — the repo uses NuGet Central Package Management, so versions are pinned once in `Directory.Packages.props` (`$(MonoGameVersion)`), not per `PackageReference`.

`Apos.Shapes` needs no content-pipeline wiring at all — its shader is embedded in the assembly.

## GraphicsProfile

Apos.Shapes ships SM 4.0+ shaders, so Game1 must set `GraphicsProfile.HiDef`. The `Reach` default crashes at runtime with "Shader model 4.0 is not supported."

## Canvas sizing

The page's CSS sizes the canvas; MonoGame's web host does the rest. It sets the back buffer to the canvas's CSS size times `devicePixelRatio`, raises `ClientSizeChanged`, and reports mouse and touch positions in back-buffer pixels, so `Cursor.ScreenPosition` and Gum coordinates are device pixels. On the browser host the engine follows every canvas resize, whatever `DisplaySettings.AllowUserResizing` says.

- **Fill the browser (recommended):** `#monogame-host { position: fixed; inset: 0; }` and `#canvas { width: 100%; height: 100%; }`, as in `samples/Solitaire/Solitaire.Web/wwwroot/index.html`. With `DisplaySettings.AspectPolicy = AspectPolicy.Locked` (the default) the engine pillarboxes or letterboxes the design ratio inside the canvas.
- **Fixed-size embed:** give `#monogame-host` explicit pixel dimensions instead, and center it with body CSS. `PreferredWindowWidth/Height` are ignored in the browser.

**Landmine: never write `canvas.width`/`canvas.height` from page JS.** MonoGame's host owns the back-buffer size and resets it to CSS size times `devicePixelRatio`; a page script that pins it fights the host.

## Content on web

MonoGame's web host copies the head's `wwwroot/Content` static web assets into the browser's in-memory file system before `Main` runs, so `File.OpenRead`, `TitleContainer.OpenStream` and the engine's loaders all work unchanged. A file that is not a static web asset of the head is simply missing.

That file system is not persistent: anything written with `File` is gone on reload. Save data and user settings go through `Engine.Storage` (localStorage on web), same code on both platforms. See the `persistence` skill.

## Content pipeline — single source of truth in Common

Keep `Content/` in `Common`. Both heads consume it without duplication.

**Desktop**: link Common's raw runtime-loaded assets (TMX, JSON, animation PNGs — anything not built to XNB) into the Desktop output's `Content/` folder:

```xml
<Content Include="..\GameName.Common\Content\Tiled\**"
         Link="Content\Tiled\%(RecursiveDir)%(Filename)%(Extension)"
         CopyToOutputDirectory="PreserveNewest" />
```

Only a head that builds XNBs needs a `.mgcb`; see `content-and-assets`. On the web head, MGCB (`MonoGame.Content.Builder.Task`) copies its own output into `wwwroot/Content` and registers it.

**Web** is the trap. `<Content Link="wwwroot\…">` copies to `bin/.../wwwroot/` but the file is **not** registered as a static web asset, so it is missing at runtime. Files must land in the project's **physical** `wwwroot/Content/` directory. Use a `<Copy>` target; `CopyCommonRawAssetsToWwwroot` in `samples/Solitaire/Solitaire.Web/Solitaire.Web.csproj` is the working version.

**Landmine: a file a target writes into `wwwroot` is not served on a fresh build.** The SDK globs `wwwroot/**` before any target runs, so the copy is missing until the next build. Set `<FrbWwwrootContentTargets>CopyCommonRawAssetsToWwwroot</FrbWwwrootContentTargets>` (semicolon-list every target that writes into `wwwroot/Content`, such as a `gumcli pack`), and `FrbRegisterGeneratedWwwrootContent` in `src/FlatRedBall2.Web/build/FlatRedBall2.Web.targets` runs them, then registers what they wrote.

Gitignore the destination tree from a `.gitignore` outside `wwwroot` (`*.Web/wwwroot/Content/`). **Landmine:** a `.gitignore` inside `wwwroot/Content` is published and listed in MonoGame's content manifest; the gh-pages deploy drops it, and the page aborts startup on the 404. `tools/check-web-manifest.mjs` catches this.

## Web head — minimum setup

Reference: `samples/Solitaire/Solitaire.Web` (the template's `MyGame.Web` vendors the same host files). Each `.Web` head owns only:

- **`.csproj`** — SDK = `Microsoft.NET.Sdk.WebAssembly`, `RuntimeIdentifier` `browser-wasm`, `WasmBuildNative` and `AllowUnsafeBlocks` true, `MonoGame.Framework.Native` + `MonoGame.Runtime.Browser.WebGL2`, a `ProjectReference` to Common and to `src/FlatRedBall2.Web/FlatRedBall2.Web.csproj`, and an explicit `<Import>` of `FlatRedBall2.Web.targets` (see the landmine below). Building it needs the `wasm-tools` workload (`dotnet workload install wasm-tools`).
- **`Program.cs`** — two lines in an `async Task Main`, on a class marked `[SupportedOSPlatform("browser")]`:
  ```csharp
  var game = BrowserHost.CreateGame(() => new MyNamespace.Game1());
  await BrowserGame.RunAsync(game);
  ```
  `BrowserHost.CreateGame` (FlatRedBall2.Web) installs localStorage, fullscreen, page-visibility and the `?diag=perf` probe before constructing the game. `BrowserGame` is compiled into the head by the MonoGame package, which is why the head calls it.
- **`wwwroot/index.html`** — `<main id="monogame-host"><canvas id="canvas"></canvas></main>`, the canvas CSS above, then:
  ```html
  <script src="_content/FlatRedBall2.Web/boot-screen.js"></script>
  <script type="module">
      import { start } from "./_content/FlatRedBall2.Web/frb-web.js";
      start();
  </script>
  ```
  `frb-web.js` wraps MonoGame's `monogame-web-host.js` `start()`: it stops arrows, space and the wheel from scrolling the page (itch.io iframes), suppresses the canvas context menu, defines `frbDiagPlatform`/`frbDiagPublish` for `?diag=perf` (see the `performance` skill), and logs host errors as `[frb-error]`. Extra options pass through to MonoGame's `start()`.
- **Optional loading screen** — `boot-screen.js` shows the logo, an animated bar and the `_framework/` download size, hides on the first frame, and shows a message plus a Reload button if boot fails. Omit the script tag to skip it.
- **Gum project ships as a `.gumpkg` on web, always.** Loose Gum files cost one HTTP request each at startup. Bundle them with the `gum-packaging` skill; `samples/Solitaire/Solitaire.GumPackage.targets` is the working setup.

**Landmine:** `build/*.targets` auto-import only happens for NuGet `PackageReference` consumers — a `ProjectReference` to `FlatRedBall2.Web` does **not** import them. Repo samples carry an explicit `<Import Project="...\FlatRedBall2.Web\build\FlatRedBall2.Web.targets" />`; without it the generated-content re-glob is skipped and the trimmer strips `MonoGame.Extended`'s TMX parser constructors (`TiledMapXml cannot be serialized because it does not have a parameterless constructor`). NuGet consumers need nothing.

## Running and serving

**MonoGame's `dotnet run` web host picks a random port**, so scripts and bookmarks can't rely on it. Publish and serve the publish `wwwroot` instead:

```
dotnet publish GameName.Web -c Debug
pwsh tools/serve-web.ps1 -StaticDir GameName.Web/bin/Debug/net10.0/publish/wwwroot -RunSeconds 600
```

`serve-web.ps1` serves on `http://127.0.0.1:5199/`, refuses a port in use, and kills its own server on timeout or Ctrl+C. For headless screenshots and scripted input, `node tools/run-mgweb.mjs <publish wwwroot> <screenshot dir>` (options in the file's header).

- **Delete the publish directory before publishing or measuring payload size.** A publish into an existing folder leaves the previous build's content-hashed files behind; the loader ignores them, but they inflate any size total and a stale `wwwroot` can mask edits.
- **`index.html` and plain `wwwroot/*.js` files (including `_content/FlatRedBall2.Web/*.js`) are not content-hashed.** A cached copy pairs an old script with new code. Hard-reload before trusting a JS error that contradicts the source.

## WASM runtime landmines

These compile clean, pass every desktop and xunit run, and fail only in the browser.

- **`System.Text.Json` reflection serialization is off on WebAssembly**, in Debug and Release alike, and throws `JsonSerializerIsReflectionDisabled`. Serialize through a source-generated `JsonSerializerContext` (`[JsonSerializable(typeof(T))]`), the same way the engine's own `*JsonContext` classes do.
- **The browser runtime is single-threaded.** Never block on a JS-backed task (`.GetAwaiter().GetResult()`, `.Wait()`) from game code: the JS side can't run while the managed wait holds the thread. Call JS through synchronous `[JSImport]` bindings instead.
- **`dotnet publish` has no `blazor.boot.json` on .NET 10.** The boot resource list is inlined into `_framework/dotnet.js`, so a missing boot JSON says nothing about whether AOT ran.

### `[JSImport]` interop

Web heads in this repo already set `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`, which `[JSImport]` needs (SYSLIB1074).

- **Default to a module bridge:** a thin ES module in `wwwroot` loaded once with `JSHost.ImportAsync`, then `[JSImport("getItem", ModuleName)]`. The generator checks signatures only, never paths.
- **`JSHost.ImportAsync` resolves relative to `_framework/`**, not the `wwwroot` root. Use `"../localStorage.js"`; `"./localStorage.js"` fails at runtime with `Failed to fetch dynamically imported module: .../_framework/localStorage.js`.
- **Module-less names start from an empty object, not `window`.** Only a literal `globalThis.` prefix re-roots onto the real global, so `[JSImport("globalThis.localStorage.setItem")]` works and `[JSImport("localStorage.setItem")]` throws. A bare name like `[JSImport("myFn")]` throws `must be a Function but was undefined` even when the console shows `typeof myFn === 'function'`; trust the console, the error is the resolver. The function is bound to its parent object (`localStorage` above). Use this form only when you want no shim file.
- **The argument order is `[JSImport(functionName, moduleName)]`.** Swapped, it throws `ES6 module ... was not imported yet`.
- **`[JSImport]` can call functions but not read properties.** `localStorage.length` is a property, so `LocalStorageApi` (`src/FlatRedBall2.Web`) reads it with `JSHost.GlobalThis.GetPropertyAsJSObject("localStorage")`.
- **Never dispose a `JSObject` you didn't create for this call.** Every reference to one JS object is the same proxy, so disposing a property you fetched (`using var target = evt.GetPropertyAsJSObject("target")`) also disposes any cached proxy for that object, which then throws `ObjectDisposed ... JSObject` on every use. Dispose only per-call objects (an event); a cached proxy re-fetches when `IsDisposed`.
- **Strings cross cheaply; byte arrays don't.** A `Task<byte[]>` return fails with SYSLIB1072. Pass bytes as base64 and decode with `Convert.FromBase64String`.

## Browser input and user activation

- **Audio, fullscreen, file pickers, and permission prompts need a real user gesture.** Autoplay at startup is blocked, and a click your own JS dispatches is untrusted, so it does not count. Start audio or open a picker from a genuine `pointerdown`/`keydown`/`touchend`, and have a "click to start" affordance if music plays on screen entry.
- **Input the game reads during a frame is not a DOM user activation.** The game polls input in `Update`, after the DOM event has returned, so a Gum button that opens a file picker can run its handler and still be refused, often silently. If that happens, wire the action to a DOM event listener in JS. Chrome keeps a tap's activation live for a short window, which usually covers fullscreen requested on the next frame. Headless Chrome and the Claude browser pane refuse fullscreen even from a direct DOM listener, so test it on a real browser.
- **The browser keeps some shortcuts.** `frb-web.js` only suppresses arrows, space, wheel scrolling and the context menu. Ctrl+S, F5, and similar keys reach the game but also trigger the browser action unless the head calls `preventDefault` on that `keydown`. Ctrl+W, Ctrl+T, and Ctrl+N are reserved by the browser and never reach the page, so don't bind game actions to them.
- **"The click didn't register" is usually a stalled frame, not lost input.** The first frames after a screen transition can stall for hundreds of milliseconds with nothing drawn. Attribute it before touching input code: a capture-phase JS `pointerdown` timestamp plus a managed `Console.WriteLine` (which shows up in the browser console) tells you whether the press reached the game in the same frame.
- **Frame timings are not comparable across browsers.** Firefox's clock is coarser and its WebAssembly is often slower on the same frames. See the `performance` skill for measurement discipline.
- **For auto-pause use `Screen.CustomFocusLost`** (see `screens`), not `Game.IsActive`: it covers the tab hidden and phone locked cases through `visibilitychange`.

## Publishing: AOT vs the interpreter

Without AOT, a published head runs .NET IL through an interpreter in WebAssembly (often called "JIT"). AOT compiles to native WebAssembly: much faster per frame, but a far larger download and a multi-minute publish. Neither is a default to copy blindly: AOT suits a build shipped to players with CPU-heavy frames, and the interpreter suits day-to-day iteration. Nothing in this repo publishes AOT. **Samples are deliberately never AOT'd:** the interpreter exposes performance problems AOT would hide, and AOT lengthens builds and enlarges the download. Don't propose AOT as a sample perf fix, or list the interpreter as a cause of slowness. Comparing frame timings between the two belongs in the `performance` skill.

```xml
<PropertyGroup>
  <RunAOTCompilation>true</RunAOTCompilation>
  <!-- Must stay false: stripping IL removes code the interpreter still needs for
       engine reflection paths (screen creation via Activator.CreateInstance, Gum runtime
       registration), which reportedly fails as a per-frame NullReferenceException flood. -->
  <WasmStripILAfterAOT>false</WasmStripILAfterAOT>
</PropertyGroup>
```

**AOT runs at `dotnet publish -c Release` only.** Pass `-p:RunAOTCompilation=false` on the publish command to skip AOT without editing the csproj.

## Verification

1. `dotnet build GameName.Desktop/` clean.
2. `dotnet build GameName.Web/` clean.
3. `dotnet run --project GameName.Desktop/` plays the original game unchanged.
4. Publish and serve as above; the canvas fills the viewport, and resizing the window keeps rendering and input correct.

## Known limitations

- **No gamepad polling guarantee on web.** Browser gamepad APIs require a connected-device gesture before reporting state.
