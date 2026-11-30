# IGB4

## Gum construction benchmark (`diag=gumctor`)

Times how long Gum takes to construct the objects a ball pop creates, so a Gum or codegen change can be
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
