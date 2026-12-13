# IGB4

## Gum construction benchmark (`diag=gumctor`)

Times how long Gum takes to construct the objects a ball pop created when balls were Gum components
(they are atlas sprites now, see `IGB4.Common/Visuals/BallAtlas.cs`), so a Gum or codegen change can be
measured against a baseline. Code: `IGB4.Common/Diagnostics/GumConstructionBenchmark.cs`.

A fixed 10-ball pop builds 80 `BallGum` (per popped ball, one for the `PopEffect` stand-in and seven for
its `PopParticle`s) plus one `ScorePopupGum`. The benchmark reports the first (cold) construction of
each type, warm per-object times for each type, and the whole pop event, then stops. Objects are
constructed only, never added to managers.

Desktop (writes `gum-construction.json` next to the exe and prints it, then exits):

```
dotnet run -c Release --project samples/IGB4/IGB4.Desktop -- --diag=gumctor
```

Web, on a Release publish (prints one `[igb4-gumctor] {json}` console line):

```
dotnet publish samples/IGB4/IGB4.BlazorGL/IGB4.BlazorGL.csproj -c Release -o <out>
pwsh tools/measure-web.ps1 -StaticDir <out>/wwwroot -Query '?diag=gumctor' -StopPattern '\[igb4-gumctor\]' -RunSeconds 90 -OutFile <out>/gumctor.txt
```

Web on the Debug dev server: build `IGB4.BlazorGL`, then pass
`-Project samples/IGB4/IGB4.BlazorGL/IGB4.BlazorGL.csproj` to `measure-web.ps1` instead of `-StaticDir`.

Compare `popEventMs.median` and the per-type medians. Cold numbers vary a lot between runs; treat them
as indicative only.

## Pop frame timing (`diag=popframe`)

Measures real frames while the game plays itself. Code: `IGB4.Common/Diagnostics/PopFrameProbe.cs`.
The shooter fires as fast as the cooldown allows at seeded random angles, and a lost game restarts the
screen. Each frame's CPU time (Update start to Draw end) goes into one of three buckets: the frame a
matching shot lands (`landingMs`), the worst frame in the 0.6 s after it, while the popped balls burst
(`windowMaxMs`), and frames with no pop nearby (`idleMs`). After 20 pops it prints one
`[igb4-popframe] {json}` line. `firstLandingMs` and `firstWindowMaxMs` include one-time costs of the first score popup.

```
dotnet run -c Release --project samples/IGB4/IGB4.Desktop -- --diag=popframe
pwsh tools/measure-web.ps1 -StaticDir <out>/wwwroot -Query '?diag=popframe' -StopPattern '\[igb4-popframe\]' -RunSeconds 150 -TimeoutSeconds 200
```

## Frame cost over a game (`diag=framestats`)

Shows whether frames get more expensive as a game goes on. Code: `IGB4.Common/Diagnostics/FrameStatsProbe.cs`.
The shooter aims at a ball of its loaded color when one is in straight reach (random otherwise), and a
lost game restarts the screen. Every 300 frames it prints one `[igb4-framestats] {json}` line: frame,
update and draw ms, draw calls, sprites, textures and batch breaks (each as median, p95, max), allocated KB
per frame, GC counts, back-buffer size, and the screen's object counts (grid balls, entities, pops,
particles, score popups, Gum visuals under the overlay root). The aim search runs on firing frames, so it
shows in `updateMs` p95. Pass `-WindowSize` to compare canvas sizes.

```
pwsh tools/measure-web.ps1 -StaticDir <out>/wwwroot -Query '?diag=framestats' -WindowSize '450,800' -RunSeconds 150 -TimeoutSeconds 170 -OutFile <out>/framestats.txt
```

## Phone-shaped window (`--window WxH`)

Desktop only: opens the window at that size, e.g. `--window 450x800`, for screenshots of the layout on a phone-shaped canvas. Works with automation mode (`--frb-auto --frb-auto-hide`).
