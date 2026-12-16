# MonoGame WebGL2 vs KNI BlazorGL: raw framework performance on web

Two web heads run the same game code (`Shared/BenchGame.cs`, linked into both), with no FlatRedBall2
engine and no content pipeline: textures and the font are built in code. The scenario is picked from
the URL, e.g. `?scenario=sameTexture&count=10000`.

- **CPU ms** is the average time from `Update` start to `Draw` end (Stopwatch), over 300 frames after a
  60-frame warmup, or 10 s if that comes first. The two halves of each run agree within 17%, most within 5% (see `results.jsonl`).
- **FPS** comes from the rAF-driven tick interval, with Chrome's frame cap lifted, so it is not clamped to 60.
- Lower ms is better. "KNI / MG" above 1 means MonoGame is faster.

## Results (Debug)

| Scenario | Count | MonoGame FPS | MonoGame ms | KNI FPS | KNI ms | KNI / MG |
|---|---:|---:|---:|---:|---:|---:|
| 1. Same texture, one batch | 2,000 | 827 | 0.95 | 589 | 1.35 | 1.42 |
| | 10,000 | 266 | 3.45 | 192 | 4.77 | 1.38 |
| | 30,000 | 99 | 9.74 | 73 | 13.16 | 1.35 |
| 2. 16 textures alternating (1 draw call per sprite) | 2,000 | 57 | 17.24 | 33 | 29.68 | 1.72 |
| | 10,000 | 11.2 | 88.77 | 6.6 | 151.50 | 1.71 |
| 3. Atlas, BackToFront, rotation/scale/tint | 2,000 | 393 | 2.27 | 337 | 2.61 | 1.15 |
| | 10,000 | 93 | 10.44 | 86 | 11.29 | 1.08 |
| | 30,000 | 26 | 37.44 | 26 | 38.59 | 1.03 |
| 4. SpriteFont, 19-char strings | 200 | 299 | 3.04 | 372 | 2.28 | 0.75 |
| | 1,000 | 83 | 11.73 | 103 | 9.31 | 0.79 |
| 5. Four render targets + composite (5 switches) | 2,000 | 604 | 1.40 | 423 | 2.05 | 1.46 |
| | 10,000 | 235 | 3.93 | 172 | 5.39 | 1.37 |
| 6. Startup: page load to first frame drawn | 4 runs | 1,039 ms median | | 1,075 ms median | | 1.03 |

A Release publish of both heads works and gives the same numbers within a few percent
(`results-release.jsonl`). Without AOT, both run on the same .NET WASM interpreter in either configuration.

## Environment

- Windows 11, NVIDIA GeForce RTX 5060 Laptop GPU, WebGL renderer `ANGLE (NVIDIA ... Direct3D11 vs_5_0 ps_5_0, D3D11)`.
- HeadlessChrome 159, `--use-angle=d3d11 --disable-gpu-vsync --disable-frame-rate-limit`, 1280x720 window, back buffer 1264x625 in both.
- .NET SDK 10.0.404, browser-wasm runtime 10.0.15. Debug `dotnet publish`, served by `tools/serve-static.ps1`.
- MonoGame 3.8.7-preview.1 (`MonoGame.Framework.Native`, `MonoGame.Runtime.Browser.WebGL2`), project from the `mgweb` template.
- KNI 4.3.9001 (`nkast.Kni.Platform.Blazor.GL`), nkast.Wasm shims 10.0.3, Blazor WebAssembly 10.0.11.
- Both: `IsFixedTimeStep = false`, `SynchronizeWithVerticalRetrace = false`, one `Game.Tick` per requestAnimationFrame.

## What stands out

- When the cost is GL calls, MonoGame is 1.35 to 1.7 times faster. Its GL goes straight from Emscripten-compiled native code to WebGL, while KNI makes a JS interop call per GL call. The gap is widest at one draw call per sprite (scenario 2).
- When the cost is managed CPU work (BackToFront sorting in scenario 3), the two are within 3 to 15%.
- KNI is about 25% faster at `DrawString`. That is the managed SpriteFont code in each framework, not the web platform.
- On an empty frame KNI ticks faster (about 1,300 vs 800 FPS), so MonoGame has slightly more fixed overhead per frame. That only shows when there is almost no work.
- Startup to first frame is about the same, around 1 s from a local server.

## Caveats

- MonoGame web is a preview, and these are raw-framework numbers. FRB2's Apos.Shapes, Gum and KernSmith all run on KNI today, and none of them is measured here.
- The Debug numbers come from a Debug publish served statically, because MonoGame's `dotnet run` host (WasmAppHost) ignores `--urls` and picks a random port. KNI under its dev server gave the same number (1.254 vs 1.251 ms, scenario 1 at 2,000).
- One machine and one browser. Each row is a single run, with the halves as the repeatability check.
- `performance.now()` is coarsened to 0.1 ms on a page without cross-origin isolation. That is fine for averages but makes the p95 values coarse.

## Gum / Apos.Shapes / KernSmith on MonoGame web

All of them run on MonoGame 3.8.7-preview.1's WebGL2 platform with no workaround. The spike is
`diagnostics/MonoGameWebGumApos`, a code-only head from the same `mgweb` template, run in headless Chrome on ANGLE d3d11.

| Library | Package | Verdict |
|---|---|---|
| Apos.Shapes | `Apos.Shapes` 0.11.1 | Works. Filled circle, rounded rectangle with border, and line draw correctly. Its shaders come precompiled (ShadowDusk) inside the assembly, and MonoGame's web GL path loads them. |
| Gum (code-only, Forms) | `Gum.MonoGame` 2026.12.14.2-preview.4 | Works. Labels render with Gum's default font, and a real mouse click (CDP input events) fires `Button.Click` and updates the label. |
| Gum shapes | `Gum.Shapes.MonoGame` 2026.12.14.2-preview.4 | Works. A filled `CircleRuntime` and a rounded `RectangleRuntime` render through `UseShapes()`. |
| KernSmith | `KernSmith.MonoGameGum` 2026.12.14.2-preview.4 + `KernSmith.Rasterizers.StbTrueType` 0.31.0 | Works. Liberation Sans `.ttf` at 14, 28 and 96 px renders crisp and kerned. With `TextRuntime.UseFontOversampling`, 16 px text under Gum camera zoom 3 is rebuilt sharp, and turning it off shows the same text blurry. Wired the way `FlatRedBallService` does on browser hosts (StbTrueType backend, class constructor warmed). |

- Restore pulls one `MonoGame.Framework` (the Native one). The Gum packages declare no MonoGame dependency, and Apos.Shapes' `MonoGame.Extended` 5.3.1 dependency builds against it as well.
- MonoGame web copies every static web asset under `wwwroot/Content` into the Emscripten file system before `Main`, so KernSmith reads the `.ttf` with plain file IO. The spike links the font from the Solitaire sample.
- Not covered: loading a `.gumx` project, and Gum/Apos performance compared with KNI.

```
cd diagnostics/MonoGameWebGumApos; dotnet publish -c Debug
node run-spike.mjs <screenshot-dir>   # serves, loads, clicks the button twice, then Z (zoom view) and O (oversampling off), saving a PNG at each step
```

## Run it

```
cd diagnostics/WebFrameworkBenchmark/WebFrameworkBenchmark.MonoGame; dotnet publish -c Debug   # needs the wasm-tools workload
cd ../WebFrameworkBenchmark.Kni; dotnet publish -c Debug
cd ..; pwsh -NoProfile -Command "& ./run-benchmark.ps1"   # about 8 minutes, appends to results.jsonl
```
