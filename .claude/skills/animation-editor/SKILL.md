---
name: animation-editor
description: "FlatRedBall2 AnimationEditor (Avalonia) — where the source lives, project layout, and the two-panel model. Triggers: AnimationEditor, AnimationEditorAvalonia, .achx editing, wireframe/preview panels, animationeditor label."
---

# AnimationEditor — Location & Layout

The AnimationEditor is the desktop tool that lets users edit `.achx` animation chain files (frames, regions, shapes, onion-skinning, preview playback). It is being rewritten on top of Avalonia and lives **inside this repository** at:

```
tools/AnimationEditorAvalonia/
```

**The product name is always `AnimationEditor`, one word**, in UI strings, docs, comments, and PR text. Never write "Animation Editor".

> The legacy WinForms version (`FlatRedBall.AnimationEditorForms`) lives in the separate `FlatRedBall` (FRB1) repo at `FRBDK/FlatRedBall.AnimationEditorForms/`. Do **not** edit it for FRB2 issues — that codebase is being replaced. Issues filed in `vchelaru/FlatRedBall2` always refer to the Avalonia version.

For writing tests against the editor — headless Avalonia, service wiring, the `[AvaloniaFact]` deadlock pitfall — see the **`animation-editor-testing`** skill. Before changing editor behaviour, dogfood it headlessly through the harness in `tests/AnimationEditor.App.Tests/Dogfood/` (README there); it drives the real window with simulated input and never touches the desktop. Any visual change needs before/after screenshots shown in the chat; the **`animation-editor-screenshots`** skill covers that and doc-page screenshots. For SkiaSharp rendering internals and performance debugging, see **`animation-editor-rendering`**. For Tiled `.tsx` support, see **`animation-editor-tiled`**.

## `.achx` is a general-purpose format — the editor authors, runtimes interpret

`.achx` is **not** an FRB2 file. It is a general-purpose animation/atlas format consumed by several runtimes that each render it their own way: Gum (across its Skia, raylib, and sokol.net backends), MonoGame/FNA, FRB1 (custom-shader rendering), and FRB2 (`SpriteBatch`). The editor authors the *format*; each runtime decides what to do with the data. This frames every feature decision here:

- **A field the editor exposes does not obligate any runtime to apply it.** Store the data in the format; whether a given runtime renders it is that runtime's choice. Do not gate adding a frame field on FRB2 (or any single runtime) implementing it — e.g. per-frame `Events` are stored in the format, and Gum and FRB1 ignore them.
- **The preview is a reference rendering, not a per-runtime contract.** The bottom panel renders with SkiaSharp (`PreviewControl`, `SKCanvas`/`SKColorFilter` in `DrawFrameCore`), so it will diverge from what a MonoGame/FNA/FRB1 runtime produces for the same file. That divergence is inherent to a general-purpose tool and is not a bug — pick a sensible canonical interpretation. "The preview might not match a runtime" is never a reason to withhold an authoring feature.

## Negative R/G/B is allowed — Multiply clamps it, Add uses it as subtract

`Red`/`Green`/`Blue` are plain `int?` (`AnimationChain.Common/AnimationFrameSave.cs`) with no load-time range check; FRB2's `SpriteFrameColor` clamps at draw time the same way the preview does. A `null` channel or `ColorOperation` inherits the most recent earlier frame in the chain that sets it, resolved by `EffectiveFrameColor` in `AnimationChain.Common`, which the editor, the engine, and the `AnimationChain.MonoGame` package all share. The inspector's `PropFrameColorR`/`PropFrameColorG`/`PropFrameColorB` `NumericUpDown`s (`MainWindow.axaml`) allow -255..255; `PropFrameColorA` stays 0..255 since alpha is a separate straight-opacity value, not part of a `ColorOperation`. In `FrameColorFilter.Create` (`AnimationEditor.Views/FrameColorFilter.cs`), **Add**'s Skia color-matrix offset is signed, so a negative value subtracts and clamps at the final pixel for free. **Multiply** packs the channel into a `byte` for `SKColor`, so it explicitly `Math.Clamp`s to 0 first — an unclamped negative `int`→`byte` cast wraps (`-10` becomes `246`) instead of darkening. Keep that clamp if you touch this method.

## Project layout

```
tools/AnimationEditorAvalonia/
├── AnimationEditorAvalonia.slnx
├── docs/
│   ├── DEVELOPMENT.md            ← read first when starting work
│   └── FEATURE_COVERAGE_REPORT.md
├── src/
│   ├── AnimationEditor.App/      ← Avalonia host: MainWindow.axaml(.cs), TabPanes/, Models/, Services/, Settings/, and App-only Controls/ (e.g. FilesPanelControl)
│   ├── AnimationEditor.Views/    ← the SkiaSharp controls, consumed by App
│   │   └── Controls/
│   │       ├── WireframeControl.cs, TextureViewport.cs    ← top panel (texture + frame regions)
│   │       ├── PreviewControl.cs, PngPreviewControl.cs    ← bottom panel (playback) + PNG diff viewer
│   │       └── ZoomControl.axaml(.cs), IZoomTarget.cs     ← reusable zoom widget (see "Two-panel mental model")
│   └── AnimationEditor.Core/     ← UI-independent logic (no SkiaSharp)
│       ├── CommandsAndState/     ← AppState, AppCommands, ApplicationEvents
│       ├── Data/, IO/, Rendering/, ViewModels/
│       └── ProjectManager.cs, SelectedState.cs
└── tests/
    ├── AnimationEditor.App.Tests/    ← headless Avalonia; covers App + Views
    └── AnimationEditor.Core.Tests/   ← pure logic
```

> Controls that physically live in `AnimationEditor.Views` still use the namespace `AnimationEditor.App.Controls` (folder ≠ namespace) — locate them by type name, not by namespace path.

## Build

```
dotnet build tools/AnimationEditorAvalonia/AnimationEditorAvalonia.slnx
```

Test commands and headless-test discipline live in the `animation-editor-testing` skill.

## Logs

The editor has one log, `AppLog` (`AnimationEditor.Core/Logging`): daily `log-yyyy-MM-dd.txt` files kept 14 days or 100 MB, in `%APPDATA%\AnimationEditor\logs` for Debug builds (Release resolves through `LogFileLocation`), opened by Help > View Log. Debug builds always record file open/save, commands, selection and banners (`AppLog.Event`). Task diagnostics are an `AppLog.Task` category declared in `LogCategories`, off until named in `AE_LOG_CATEGORIES` (`SelectionPerf,Wheel`, or `*`); an ad-hoc log file or `Debug.WriteLine` fails `LogWriterGuardTests` or `DocumentWriteGuardTests`.

## Two-panel mental model

This is the `.achx` tab. `.png` and `.seqj` tabs show their own panes (see "Tab panes and hotkey scopes").

- **Wireframe (top)** — the texture editor. User loads a sprite sheet, draws/edits frame regions on it. State: pan, zoom, selected frame, snap-to-grid.
- **Preview (bottom)** — the animation player. Plays the selected `AnimationChain` at runtime speed; supports onion skin and origin guides. State: pan, zoom, playback timer, speed multiplier.

All three zoom surfaces — wireframe toolbar, preview toolbar, and the PNG diff bar — mount the same reusable **`ZoomControl`** (`AnimationEditor.Views/Controls/`), the `[−][editable %][+]` widget. Wire it in code with `zoomControl.Attach(target)`, where `target` is an **`IZoomTarget`** (exposes live `Zoom`, `SetZoomPercent`, `ZoomChanged`, `WheelZoomPresets`); `Attach` installs the wheel presets, follows `ZoomChanged` to display the live percent, and routes edits/steps back into the target. The suppression flag that breaks the echo loop lives inside `ZoomControl` — callers don't manage it.

**Landmine — the zoom hosts share no base class.** `IZoomTarget` exists only because `TextureViewport` (wireframe + PNG viewer) and `PreviewControl` are unrelated types. To share any *other* viewport behavior across both, extend `IZoomTarget` (or add a sibling interface); there is no common base to hang it on.

**Scan for an existing control before adding one to a second surface; extract on the second copy.** `ZoomControl` exists because the widget was first duplicated as raw XAML plus per-host event wiring across three toolbars. When a control *and its wiring* would be copied a second time, factor it into a reusable `UserControl` — duplicated markup and its feedback-loop plumbing drift apart otherwise. (Testing an extracted `UserControl` has a namescope gotcha — see `animation-editor-testing`.)

**Number fields never pad trailing zeros.** Every `FlankerNumericField`/`NumericUpDown` `FormatString` uses optional decimals (`0.###`, not `0.000` or `0.0#`), so 0.1 shows as `0.1`; `NumberFieldFormatTests` enforces this for `MainWindow`. Every Inspector field group is a sub-heading (the section heading when it holds one group), its keyframe row if any, then one `WrapPanel` of short-label `NumericUpDown` cells (a single value takes a 78-wide label column), named `Prop{Owner}{Group}{Axis}` with no axis for a single value (`PropRectSizeX`, `PropCircleRadius`); new fields must match, and `InspectorFieldLayoutScenarioTests` sweeps them. Stepped scalars (length, speed, grid size, a block's start and length) use `FlankerNumericField`; the sequence Inspector's track section uses the `.achx` Inspector's section header style, and `SequenceInspectorParityScenarioTests` compares the two live.

**Numeric fields show no up/down chevron spinner anywhere** (the `NumericUpDown` default in `ThemeStyles.axaml`; arrow keys and the wheel still step). Never set `ShowButtonSpinner` per control: opt in with `Classes="spinner"` and add the name to `NumericSpinnerRuleScenarioTests`, which fails on any other field showing one. The `[-][+]` flanker buttons (zoom, Speed, Grid, Length, Start, Cycles) are a separate widget and stay.

## Pop-ups are INFO or PROBLEM, nothing else

Call `MainWindow.ShowInfo(message)` for a confirmation or FYI that needs nothing from the user (top-right toast, about 6 s), and `ShowProblem(message, retry?)` when work is not saved or an action the user asked for failed or was refused (top-centre banner, about 8 s, dismissable, optional Retry; `sticky: true` keeps it until dismissed, used for the newer-format `.seqj` notice); `NotificationEntryPointGuardTests` fails on any other entry point. The status bar message (`ShowStatusMessage`) is a separate ambient label, so a failure never goes there.

## Frame lengths are in the file's own unit, never assumed seconds

`AnimationFrameSave.FrameLength` is in the file's `TimeMeasurementUnit` (Undefined counts as seconds). Anything that creates, shows, converts, plays or glides a length goes through `FrameLengthUnit` (`AnimationEditor.Core/Utilities`, from `FrameLengthUnit.Of(list)`), and a sequence takes each source's unit from `ISequenceChainLookup.UnitOf`. `FrameLengthUnitGuardTests` fails on a file that touches `FrameLength` unreviewed, a hard-coded seconds literal, or a hard-coded unit constant; add new readers to its list only after routing them through the unit.

## Cross-platform path operations — use `FilePath`, not `System.IO.Path`

**Never use `System.IO.Path.GetFileName`, `Path.GetDirectoryName`, or `Path.Combine` on paths stored in `ProjectManager.FileName` or any user-supplied path.** These methods are OS-native: on Linux they only recognise `/` as a separator, so a Windows-authored `C:\foo\bar.achx` path would be returned whole by `Path.GetFileName`.

`FilePath` (`AnimationEditor.Core.Paths.FilePath`) normalises both `\` and `/` regardless of host OS. Use its properties instead:

| Need | Use |
|---|---|
| Filename only (no directory) | `new FilePath(path).NoPath` |
| Directory of a file | `new FilePath(path).GetDirectoryContainingThis()` |
| Extension (lower-case, no dot) | `new FilePath(path).Extension` |
| Equality / comparison | `new FilePath(a) == new FilePath(b)` |

Tests that exercise path logic **must** use Windows-style backslash literals (e.g. `@"C:\projects\MyAnim.achx"`) to prove the cross-platform handling works — not `Path.Combine`, which would only exercise the current OS's separator.

## One animation tree per tab

**Landmine — the ANIMATIONS `TreeView` is built per tab (`MainWindow.TabTree`, kept on `TabEntry.CachedTreeState`), only the active tab's is visible.** `MainWindow.AnimTree` is the visible one. The trees come from the `AnimTreeViewTemplate` resource, so none is in the window's name scope and `FindControl<TreeView>("AnimTree")` returns null: use `window.AnimTree`. A `TreeView` or roots reference held across a tab switch or close points at a hidden or discarded tree. `RebuildTreeView` shows a tab's kept tree only while `TreeBuilder.RootsMatchModel` says it still matches the document, and rebuilds it otherwise.

## Tree reorder: chains, frames, and shapes within their type

Drag-and-drop tree reorder covers chains, frames, and shapes (pure resolvers `ChainDropResolver` / `FrameDropResolver` / `ShapeDropResolver`, wired in `MainWindow`). **Shapes only reorder among shapes of their own type in the same frame (#1285):** `.achx` and `.achj` save shapes grouped by type (rects, polygons, circles), so a cross-type order is lost on save and reload. `ShapesSave.Move`/`SetOrder` enforce the grouping; dropping on another type shows the `ShapeReorderNotice` problem banner. The drop commits through `AppCommands.MoveShapeToIndex`.

## Tree row double-click

On a shape row, double-clicking the name text renames; double-clicking anywhere else on the row (icon, blank space) centers the preview via `PreviewCenterTarget` (sampled offset; polygon = center of its points). The name TextBlock is stretched across the row, so the zone is decided by pointer position against its `DesiredSize` (`IsOverLabelText`), not by event source. Frame rows have no rename, so the whole row centers; chain rows rename on the label and fit the wireframe elsewhere.

## Grid mode: double-click resizes; click/drag only repositions

Grid-mode click-to-place and handle-drag preserve the frame's existing size — only
double-click resizes it to the full grid cell (`GridPlacementCalculator.SnapToCell`,
called only from `WireframeControl.SnapSelectedFrameToGridCell`). This is deliberate:
a fresh PNG drop creates one frame sized to the whole sheet, and double-click-to-carve-
a-cell is how that gets sized down without dragging edge handles by hand. Don't collapse
the two gestures onto one shared size-preserving helper again — see
`GridPlacementCalculator`'s doc comment for why that was tried and reverted.

## Flipping a frame animates the preview, never the data

`FlipCommand` changes the flags and offset at once, then raises `IApplicationEvents.FramesFlipped` with each frame's before and after `FlipPose`. `PreviewControl` plays `FlipTransition` (`AnimationEditor.Core/Rendering/`) from the old pose: a straight blend of the two flip matrices, which squashes the sprite flat on its mirror axis halfway through, plus a slide of the offset. Only the frame on screen animates, export always draws the final pose, and tests step it with `AdvanceFlipAnimation` instead of waiting on the timer.

## Sequence Loop is on by default; Loop off stops and holds the final pose

`SequenceSave.Loop` defaults to true like a chain's, and a `.seqj` with no `loop` key reads as true (an explicit `"loop": false` stays false; the writer always writes the key). A sequence with Loop off stops at its end and holds its final pose: `SequenceScene.At` samples any time at or past the length at the last instant before the end (`SequenceTimeline.PoseTime`), so tracks whose chains already finished stay hidden (sprites are still hidden outside their chains before the end) and the rest keep their last frame. Each selected sequence follows its own flag. Play at the end restarts from 0, like a non-looping chain in the `.achx` preview.

## A continuous track keeps its phase across the loop wrap

`SequenceTrackSave.Continuous` (`"continuous": true`, omitted when false) is for a block whose length is not a whole number of cycles: with Loop on, the wrap would snap it back to 0. A continuous track does not restart when the chain playing at the wrap is the same chain (source and name) as its first block, which must start at 0; it carries its playback phase into the next pass. A different chain or a hidden track at the wrap restarts normally, and an unflagged track is unchanged. Tracks drift against each other across passes, on purpose. The rule is `SequenceTimeline.ActiveAtPass`/`CarryOver` (AnimationChain.Common, UI-free), fed by `SequenceClock.Pass`, the count of wraps since the playhead last started at 0 (a seek, stop or restart makes it 0 again). `SequenceTime.Pass` carries it into `SequenceScene.At`, and `MainWindow.ShowPlayhead` passes `SequencePlayback.PassOf`. A continuous reference track carries too (`SequenceTimeline.ReferenceCarryOver`/`ReferenceTimeAtPass`): its target clock is `pass * parentLength + time` when the clip starts at 0, the target loops and the clip lasts to the parent end; the target's own wraps then count as its passes, so its continuous tracks carry. Otherwise a played sequence runs at pass 0 and `check` warns `continuous-ignored`. The engine has no runtime sequence player, so a game's player must honour the flag itself. The Inspector's Continuous checkbox is `SequenceDocument.SetTracksContinuous` (one undo entry, tri-state for several tracks); the timeline scrub is always pass 0.

## Keyframe curves: Transform and Color play what the file stores

**Reverse and PingPong never reach the evaluator.** `PlaybackController` and `ChainClock` map their time onto the forward timeline with `PlaybackTimeline` (AnimationChain.Common), and `FrameElapsed` is forward time into the frame. Sampling, the keyframe lanes, the playhead and `SeekToFrame` all work in forward time, so none of them needs a direction.

The preview and the GIF/WebP export sample a chain through `KeyframeSampler` (`AnimationEditor.Core/Keyframes/`), which wraps the shared `KeyframeEvaluator`; there is no per-session Interpolate toggle. The inspector's diamond and eight-icon picker are `KeyframeControl` (`AnimationEditor.Views/Controls/`), mapped to stored (type, easing) names by `KeyframeCurvePicker`. A stored curve outside the eight reads as "nothing selected" and is never rewritten except by an explicit pick. A frame with its keyframe off ignores its own values, so edits to those fields go only to frames that are keyframes, and the read-only fields show `KeyframeInspectorState.DisplayOffset`/`DisplayScale`/`DisplayColor`. Every keyframe group gets its own timeline lane: `TimelineLanePlanner` builds one row per `KeyframeGroup` (or per `ShapeKeyframeGroup` the selected shape has), so a new group needs only its enum value and `KeyframeLaneBuilder` support. Every thumbnail draws a frame through `ThumbnailService.RenderFrameThumbnail` with its sampled `FrameScale` (`KeyframeSampler.FrameStartScales` for per-frame cells): the scaled footprint is fitted into the box, like offset, so a uniform scale looks unchanged and a squash comes out wider. The onion skin draws the previous frame sampled at its start (`PreviewControl.OnionSample`), never its stored offset, scale or color. In the preview, the sprite outline, every sprite hit test (grab, hover, sequence track click) and the scroll extent use the scaled footprint through `PreviewControl.ComputeSpriteRect` (sequence: `SpriteBox.Of`); shapes never scale. The scroll extent places each frame at its start sample (`KeyframeSampler.FrameStartSamples`), not its stored offset.

Shapes use the same machinery per shape (`ShapeKeyframeGroup.Offset`/`Size`, `KeyframeInspectorState.ForShapes`, `AppCommands.SetShapeKeyframe`/`SetShapeKeyframeCurve`, one `KeyframeControl` per group in each shape panel). A shape's keyframe state is relative to its name: the first frame holding the name is always a keyframe, so the diamond is disabled there. Offset and size edits go only to shapes whose group is a keyframe (`MainWindow.ShapeKeyframes`); a skipped shape's fields show the computed value and must never be written back as its own. Polygon points are a third group (`ShapeKeyframeGroup.Points`, polygons only; `PointsInterpolation`/`PointsEasing`/`SkipPointsKeyframe`): point i glides to point i, a differing count snaps, and with the keyframe off the vertex rows show `DisplayShapePoints` read-only and the preview refuses vertex gestures (`PreviewControl.IsPolygonVertexLocked`). A selected polygon's timeline shows Offset + Points lanes (no Size). The preview samples shapes through `KeyframeSampler.SampleShape`/`SampleShapePoints`, but dragging or resizing a shape in the preview still edits its stored values, not the glided ones.

With several animations selected, the `.achx` ANIMATION panel is bulk like the sequence Inspector (`AnimationBulkState`, built on the shared `MixedState.Common`): Name is disabled with "(multiple — same file)", flags show mixed, one click applies to all in one undo entry, and per-row lock toggles stay singular.

## Tab panes and hotkey scopes

Each `TabKind` (`.achx`, `.png`, `.seqj`) has one `ITabPane` in `AnimationEditor.App/TabPanes/`. `MainWindow` routes tab lifecycle through `PaneFor`; a new kind is an `ITabPane` implementation plus a case in `PaneFor`. Hotkeys (`HotkeyDefinition.Scope`) and main-menu items carry a `HotkeyScope`: `Achx` (the default), `Document`, or `App`. A pane lists the scopes it takes in `Accepts`, and refused scopes do nothing (menu items are disabled). So a new hotkey or menu item works only in `.achx` tabs unless it is set to `Document` or `App`; for menu items that means adding it to `DocumentScopedMenuItems` or `AppScopedMenuItems` in `MainWindow.axaml.cs`.

## Windows file associations

`WindowsFileAssociations.FileTypes` (App/Services) lists each ProgId with its extensions (`.achx`/`.achj`, `.seqj`); a new file type is one entry there, and the Velopack install/update/uninstall hooks plus `install-uninstall-achx.ps1` (Sandbox) cover it.

## Sequence tabs reload live through their own watcher

`SequenceTabPane` owns a second `HotReloadWatcher` (not the achx tab's one on `IAppCommands`) that runs only while a `.seqj` tab is in front, watching the file (`SequenceDocument.ReloadFromDisk`, which clears the shared undo stack like `ReloadAchxFromDisk`), every source via `UpdateSourceList` (`ReloadChangedSources`) and the sources' textures (`ThumbnailService.InvalidatePath`). The document's saves must go through `SequenceDocument.SaveRunner` (the watcher's `RunOwnSave`) or its own writes reload it, and a view that caches what it drew from a source must key on `SequenceDocument.SourcesVersion`, as `SequenceLibraryControl.Show` does, since the source list alone does not change when a source's chains do. A hidden tab has no watcher, so `LoadAsync` catches up on switch-back with `SequenceDocument.ReloadIfChangedOnDisk` (a content hash of the file as last read or saved, so own saves and identical rewrites are no change), and File > Reload from Disk (`ITabPane.ReloadFromDisk`, a Document-scoped item) calls `ReloadFromDisk` directly. Only Reload from Disk drops edits the file lacks: after a failed save the watcher and switch-back keep them, and saving is refused while the file differs (`SequenceDocument.KeepUnsavedEdits`). A file whose folder is created, deleted or replaced later is followed too (`HotReloadWatcher.FollowChangedFolders`).

## A failed `.seqj` save raises the problem banner and blocks a silent close

`SequenceDocument.SaveToDisk` raises `SaveFailed` (and sets `SaveError`, so `HasUnsavedEdits`) on a write failure or the `StaleOnDiskReason` pause; the pane turns it into the achx's "Auto save failed — ..." problem banner. While `HasUnsavedEdits`, closing the tab (`PrepareCloseAsync`), Detach to New Window and closing the window (`MainWindow.OnWindowClosing`, which cancels and asks) show the achx's Save / Don't Save / Cancel prompt; Save retries and a second failure keeps everything open. A file-backed `.achx`/`.achj`/`.tsx` tab prompts the same way (`AskSaveBeforeClosingAsync`, `AchxTabPane.HasFailedSave`: the live `SaveState` for the active tab, `TabEntry.SaveFailed` captured on leaving for the others; a reload or later good save clears it), and window close asks once per failed tab and once per Untitled `.achx` tab with content, in tab-strip order through the same `PrepareCloseAsync` as a tab close (a `.seqj` has no Untitled form; Detach is a no-op on an Untitled tab). Tests that end on a failed save or an Untitled tab with content must close with `MainWindow.CloseWithoutPrompt` (the harness does). Other sequence-tab parity: `.seqj` drops on the window open through `AchxDropProcessor` (the library's own drop handler marks the event handled first, so a `.seqj` dropped there is still refused as a source), opens are recorded in Open Recent (`OpenNonDocumentTabAsync`, not tab restore), the sequence preview takes the Settings canvas background and guide colours like the achx preview, its guides live per document in memory (`SequenceTabPane._guides`) with a Guides toggle, and two sequences sharing a name (exactly; names differing by case are distinct, as for `.achx` chains) in a file are numbered in memory at load with a banner (`DuplicateNamesNotice`; the file is untouched until the next edit saves).

**Save As and relinking.** Sources are stored relative to the `.seqj`, so `SequenceDocument.SaveAs` rewrites them with `SequenceSourcePaths.Rebase` (refusing a target on another drive, never writing the old file), and each undo snapshot remembers the folder it was taken in and is rebased on restore, so history survives a Save As into another folder. `ReplaceSource` swaps a library source in place and updates every reference in one undo entry (refusing a file that already is a source, not merging); `RelinkChains` re-points chain references at another chain of their source and backs the Inspector's Chain dropdown.

## Sequence tab view and playback parity with `.achx`

The `.achx` player has no keyboard stepping, so the sequence tab's own keys are `playhead-step-back/forward` (Left/Right), `playhead-start/end` (Home/End), active only while the timeline has focus (`SequenceTabPane.PlayheadKeysApply`); a step goes to the next or previous time in `PlayheadSteps.Boundaries` (every visible track's chain edges and frame boundaries, per cycle for looping chains, and the same of each clip and the sequence it plays) and, like a scrub, keeps a playing sequence playing. `SequenceSpeedInput` is the achx `SpeedInput` twin (`SequencePlayback.Speed`, session-wide, applied to every selected clock after the stall cap). Ctrl+Plus/Minus (`FocusedPanelZoom`) and the View items zoom the focused sequence preview or timeline; Preview Zoom In/Out are Document-scoped and follow the active tab's preview, and the sequence-only Timeline Zoom/Fit items are enabled by `SequenceOnlyMenuItems`. The `.achx` preview has no zoom-to-fit, so only the timeline has Fit (`FitToSequence`). The preview remembers per file zoom and pan (`AppSettingsModel.SequencePreviewViews`, `SequencePreviewViewMemory`), Shapes, Origin and Bounding Box as one setting each shared with the `.achx` preview (`ShowShapes`, `ShowOrigin`, `ShowBoundingBox`; the two toolbars' toggles follow each other), and the preview height and library width (`SequencePreviewPaneHeight`, `SequenceLibraryWidth`, written on close like `PreviewPaneHeight`). Tests drive time with `MainWindow.SetSequencePlaybackClock` and `TickSequencePlayback`, never sleeps.

## Sequence frame events fire in every cycle

An event fires when playback enters its frame, in every cycle of a chain reference's block (`EventMarkers.Occurrences`, which the timeline's event row and hover card read), so a block repeated 3 times shows 3 markers, merged into a count badge when closer than `MarkerPixels`. A chain with Loop off has one cycle and its hold fires nothing. Never from the part a following chain cuts off or from a hidden track, and a ping-pong's turnaround and loop point raise nothing (`PlaybackTimeline.EntersNewFrame`). The same text is in the `SequenceTimeline` XML docs, the format spec for other players.

## Sequence thumbnails: one scene, one renderer

A `.seqj` row in the Open Project Folder tree (`ProjectTreeThumbnailService`, disk cache keyed by the `.seqj`, its sources and their PNGs via `SequenceThumbnailCacheKey`, which also covers the sources of referenced sequences) and each sequence list row (`SequenceListThumbnailService`, in-memory) show the first sequence's composite at the first visible instant (`SequenceThumbnailScene`, Core), drawn by `SequenceThumbnailRenderer` (a single sprite fits exactly like an `.achx` row's first frame; a reference clip's filmstrip cells go through its `Render` too); the row keeps the sequence icon only until the picture arrives, and a saved source, texture change or tab edit re-renders the rows.

## Sequence tracks have no Z: lane order is draw order

`SequenceTrackSave` has no depth field. The top lane is in front and the bottom lane is at the back, like a layers panel: the first track of the list covers the rest, so `SequenceScene.At` returns sprites in reverse list order (back to front). A new track is inserted at index 0, so it lands in front: every creation path does this (`AddTrack`, `PlaceChain` with no track, the dashed new-track row, a chip add, `TimelineNewTrackMove`, a chains paste that makes a missing track by name), and the dashed row sits right under the ruler, above lane 0 (`TimelineViewport.NewTrackLane`, -1). Inserting shifts every existing track index, so a path that creates a track must select by the new index, never by count minus one. `PasteTracks` and `DuplicateTracks` put the copies directly in front of (one lane above) the topmost selected track, in their copied order, and a track paste with nothing selected goes on top; a chains paste anchored on a selected track still makes overflow lanes at the end to keep their lane distances. Reordering lanes (`SequenceDocument.MoveTrack`) only reorders the list. Old `.seqj` files still hold a `"z"` per track: the reader drops it (it is listed in `ReadTrack`'s known keys so it is not kept as an unknown property) and the next save writes none. Do not add a depth value back.

## A sequence track can play another sequence (reference track)

`SequenceTrackSave.References` (`references: [{sequence, start, length}, ...]`, no chains; reading a track with both refuses the file, though an empty `chains` is fine; a legacy `reference` object reads as one clip and saves as `references`) plays other sequences of the same file as clips, ordered by start with the next clip cutting the previous one like chain blocks; rules live in `SequenceReferences` and `SequenceTimeline` (`ReferenceTime`, `ActiveClipAt`, `ReferenceCarryOver`; AnimationChain.Common). Document edits take the clip's list index (`AddReferenceClip`, `SetReferenceStart(..., clip)`). The timeline draws one `TimelineReference` per clip; only the first lists inherited rows, and the Inspector shows the track's earliest clip. Dropping a list row on a reference lane's clip band appends a clip at the pointer (`SequenceDropClipTrack`); any other row adds a new track as before. A reference clip counts toward its holder's length like a chain (`SequenceTimeline.Length` takes the file's sequences and recurses with a cycle guard; a broken reference adds nothing), and a target with Loop off holds its final pose until the clip ends. Inlined names are prefixed `Track/` (`Earth/Body`). A cycle edited in on disk still loads: every reference whose target plays its holder back is broken (`SequenceReferences.Plays`/`CycleThrough`), plays nothing and draws like a missing one (`TimelineReference.IsBroken`). Editor edits that could close a new one are refused (`SequenceDocument.CanReference`, `ReferenceCandidates`), and `Edit` silently drops one that adds a cyclic reference as a last resort. Renaming a sequence rewrites references to it; deleting leaves them dangling (shown missing, plays nothing).

On the timeline a reference is not a block in `TimelineLayout.Blocks`: `TimelineReferences` lays out the clip, and expanding a lane (view state, `SequenceTimelineControl.References.cs`) only grows that lane to list the inherited tracks as read-only dashed bars, so lane index still equals track index. Dropping a list row on the timeline adds a reference at the playhead, at the gap between lanes nearest the pointer (`TimelineDropPlan.ForSequence`, drawn as the track reorder's insertion line) or in front on the new-track row; the list's selection now waits for the pointer release for every row (`SequenceListDragController`), so a drag never switches the timeline away from the drop target. `SequenceScene.At` needs the file's sequences (the `file` argument) to resolve references; the thumbnails pass them too (`SequenceThumbnailScene`), so a reference track draws like any other. A reference track's menu and Inspector button both raise `GoToSequenceRequested`, which `SequenceTabPane.GoToSequence` turns into a list selection inside a user action (a Back entry); a missing target disables both, with `TimelineMenuLayout.GoToSequenceDisabledReason` as the tooltip. Double-click on the row already toggles expand. A collapsed clip draws a composite filmstrip (`ReferenceFilmstrip` cells and `ScenePose` keys in Core; `FilmstripRenderer.References.cs` cuts each distinct pose once into the shared `FilmstripAtlas`, a few per paint, and repaints for the rest).

## Sequence tracks have no offset and no flip: sprites sit at their frames' offsets and flips

A track has a Name and a Visible flag, nothing else; sprites sit at the animation frames' own offsets and flips (`SequenceSprite.Sample` is the sampled frame offset, and the frame's own flip flags draw the sprite). Old `.seqj` files still hold `"x"`/`"y"` and `"flipHorizontal"` per track: the reader drops them unread, even when wrong-typed, and the clipboard reader ignores them too, so the next save writes none. The Inspector track panel shows Name and Visible only. Do not add a track offset or flip back.

## The sequence preview selects tracks: click a sprite

A click on a sprite in the composited preview selects its track (`PreviewControl.TrackClick.cs`: the topmost sprite of the primary sequence by `TrackHitTest.TopmostAt`, hidden tracks not hit-testable, other sequences' sprites ignored; the host selects it through `TrackClicked`). Nothing drags and no key nudges: the cursor stays the normal arrow over a sprite.

## Sequence timeline snapping is one mechanism

Resizing a chain's right edge, moving a chain (its start and its end both snap) and dropping a library chip all go through `TimelineSnap` (`AnimationChain.Common`, pure) with targets from `TimelineSnapTargets` (Core). The snap distance is in pixels, and targets closer than twice that are thinned by `SnapKind` priority, so extend that enum and `Thin` rather than adding a second magnet or grid. The targets are taken when the drag starts, so a moved chain never snaps to its own edges or to a neighbour end it is cutting. Alt bypasses; the ruler scrub is deliberately not snapped.

Dragging a chain (or selection) onto the new-track row shares the chip drop's highlight and ghost through `TimelineDropPlan.ForMove`, but creates nothing until release: the release runs `TimelineNewTrackMove.Apply` (one new track per source track, named after its first chain) inside the move gesture, so Escape and the single undo entry need no special case.

## Sequence timeline selection and clipboard

Selection is `TimelineSelection` (chains or track headers, never both; view state, no undo entry); the rubber band is `TimelineMarquee`/`TimelineMarqueeSelector`, and dragging several chains is planned by `TimelineMultiMove`, all in `AnimationEditor.Core/Sequences`. Copy, Cut, Paste, Duplicate and Delete go through the sequence tab pane (`MainWindow.SequenceTabPane.cs`: `CopySelection`, `CutSelection`, `PasteSelection`, `DuplicateSelection`, `DeleteSelection`), which act on the sequence list or the timeline, whichever the user **last touched** (`SequenceEditRule`, Core: tracked on focus and pointer press, so a click on Play, the preview or an Inspector checkbox moves the focus but not the owner; none until one is touched, and a rename or menu hands the focus back to its pane). The same owner serves Delete, F2 (inline rename of one sequence or one track), Alt+Up/Down (`SequenceReorder.StepSlot`/`TrackReorder.StepSlot` into `MoveSequences`/`MoveTrack`), Ctrl+A, Escape and the Edit menu; a command with nothing to act on says why in a problem banner and Copy/Cut then empty the clipboard. Never read the live focus to pick a pane. Enter on the list moves the focus to the timeline (the analog of Enter opening an ANIMATIONS row). Context menus are laid out by `SequenceListMenuLayout` and `TimelineMenuLayout` in the order, wording and icons of the ANIMATIONS tree's menu (Add group first, bare "Duplicate", "Delete Sequence"; Rename… and Rename Track… open the inline box, never a prompt); the Shortcuts panel lists only the hotkeys whose scope the active tab accepts. The clipboard is JSON with three `kind`s: `frb2-animation-editor-sequence` (`SequenceClipboard`, list) and `-chains` / `-tracks` (`TimelineClipboard`, timeline). Copy follows the owning pane, but **Paste follows the clipboard** (`PasteRoute.For`, Core): sequences go to the list, chains or tracks to the selected sequence's timeline (which then takes the focus), whichever pane owns the hotkeys. A paste that cannot apply (empty clipboard, ordinary text, no sequence in the file) shows a "Nothing to paste" problem banner; a damaged copy shows the problem banner. Never make a paste return silently. Every sequence undo/History label is built by `SequenceLabel` (Core): a Title Case verb, then one quoted name (`Delete Track 'Body'`) or a count of Title Case nouns (`Delete 3 Tracks`), like the `.achx` labels; `SequenceUndoLabelConventionTests` fails on a label that is not.

With several tracks or chains selected, `SequenceInspectorControl` edits them all like the `.achx` frame Inspector (blank fields with "(mixed)" from `SequenceBulkState`, `+ 4` shifts each, Name disabled), through the plural `SequenceDocument.SetTracks*`/`SetChains*` methods, which apply the whole set in one snapshot; loop the single-item edits and each item becomes its own undo entry. A block's or clip's Length is optional, as a blank `.achx` color channel is: committing a blank field, or Delete in an already blank (mixed) one, unsets it (`FlankerNumericField.IsClearable`/`Cleared`, `ClearChainsLength`, `ClearReferenceLength`).

**Landmine: per-row eye/lock toggles act on their own row only, even inside a multi-selection** (you multi-select to edit, but hide one track at a time, like the `.achx` per-row lock); the track eye and the header menu's "Hide Track" stay singular. Bulk visibility is the Inspector's Visible checkbox (`SetTracksVisible`).

**Chains paste depends on the selection (`SequenceDocument.PasteChains`).** With nothing selected, each chain returns to the track of the same name, and a missing track is created. With a chain or track header selected, the first copied track lands on that track and the other copied tracks keep their lane distance from it.
## Several sequences selected in the list play together in the preview

The sequence list is multi-select like the `.achx` tree: `SequenceDocument.Selection` (`SequenceSelection`, by name, in selection order, view state only) holds them, and `SequenceDocument.SelectedSequence` stays the primary (first selected, until deselected), which the timeline, Inspector and Loop toggle act on alone. Rename is available only with a single selection: the row menu's Rename and the Inspector name box are disabled, and the inline box does not open, while several are selected (`SequenceListMenuLayout.CanRename`). Row menu labels count the selection like the undo labels (`SequenceListMenuLayout.Header`). Delete, duplicate, copy, cut and paste act on the whole selection (`SequenceDocument.SelectedIndices`), each as one undo entry whose undo restores positions and selection: a delete selects the survivor taking the first deleted one's place, duplicate and paste insert a block after the last selected and select the new set (first one primary), and several copied sequences travel as a version 2 `SequenceClipboard` envelope with a `sequences` array. Each selected sequence runs on its own clock and loop flag (`SequencePlayback`; no shared length, scrub moves the primary only), and `SequenceScene.At(document, IEnumerable<SequenceTime>)` composites them: sequences back to front in selection order (first selected at the back), then in reverse track order inside each (the top lane in front). Multi-selection is not remembered across restarts (as in `.achx`); `SequenceSelectionMemory` keeps only the primary.

Dragging a list row reorders the file's sequences: `SequenceListDragController` (App/Controls) is a pointer-capture drag like the timeline's track reorder, not OS `DragDrop`, so the Dogfood harness can drive it. It moves the whole selection as one block through `SequenceReorder` (Core, pure) and `SequenceDocument.MoveSequences` (one undo entry, selection kept by name), and records no Back entry. The library's source groups reorder the same way: `LibraryGroupDragController` (sibling, one group, reuses `SequenceReorder`) drags a group by its header and `SequenceDocument.MoveSources` rewrites `Sources` only; a press on a header collapses on release, so a drag never toggles it, and `CollapsedSourceSet` is keyed by source path so the state follows the move. Each row ends in the `.achx` rows' grey summary (`SequenceListSummary`, "2 tracks · 0.60s"), the row and track-header menus carry the tree's Move To Top/Up/Down/To Bottom (`ReorderMove`, left out when impossible, as the tree does; a track header only with one track selected, Up meaning toward the front lane) and both list menus end in `SequenceDocument.SortSequences`.

The library adds without dragging too: a chip double-click or Enter (chips are focusable) puts its chain on a new top (front) track at the playhead, and its menu's "Add to Selected Track" needs the selection to name exactly one track (`ChipAddPlan`, Core; both end in `PlaceChain`, so the undo label is the drop's), while the "+ Add Source…" button (header, or the empty state) goes through `IFileDialogService.PickOpenFilesAsync` into `AddSources`.

## Sequence rename boxes are plain text boxes for undo, and survive a live reload

While an `InlineRenameBox` (sequence row or track header) has focus and the user has typed in it (`HasTypedText`), the window-level Undo/Redo hotkeys skip (`IsInlineRenameBoxFocused`), so Ctrl+Z/Y/Shift+Z act on the typed text and never the document (an untouched box, like the one Add Sequence opens, has nothing to undo, so Ctrl+Z still takes the add back); the Edit menu's Undo still commits the rename first. The ANIMATIONS tree's rename box is a different control and still commits first. A live reload (`ReloadShownFromDisk`) reopens an open rename on the same sequence or track by name with the typed text (`TakePendingRename`/`ResumePendingRename`), and closes it when that name is gone.

## Text boxes refuse the editor's own copy JSON

Copy puts editor JSON on the system clipboard, so a Ctrl+V or context-menu Paste in a name box would insert it. Every `TextBox` refuses it by default (`EditorTextPaste`, `AnimationEditor.Views/Controls`, a class handler installed by a module initializer; it reads the clipboard and re-issues the paste only for ordinary text), using `EditorClipboard.IsEditorEnvelope` (Core), which shares `PasteRoute` and `ClipboardPayload` detection. A box that must take any text (search, event data) opts in with `EditorTextPaste.SetAllowEditorJson`; `NameBoxPasteScenarioTests` sweeps every box and lists the opt-outs.

## Back/forward navigation (mouse buttons 4/5, Alt+Left/Right or Cmd+[ / Cmd+] on Mac, View menu)

`NavigationHistory` (Core) holds two stacks of `NavigationLocation` (tab path plus its selection); the current place is never stored, `MainWindow.CaptureNavigationLocation` reads it fresh. The history is global: `NavigationTracker` (Core) wraps every user action in `BeginUserAction()`, and when the outermost one ends with a changed location it pushes the place it started from, filtered by `NavigationCoalescing` (frame moves within one chain collapse unless the user paused `QuietWindow`; tab, chain, sequence or track changes always record). User actions are every pointer press/release and non-chord key press (window-level Tunnel handlers, open until the dispatcher is idle) plus `ActivateTabAsync`, `LoadAnimationFileAsync`, `CloseTabAsync` and `OpenAndSelectChainAsync`. Anything outside an action records nothing; Back/Forward and undo/redo (`MainWindow.Undo`/`Redo`) wrap in `Suppress()`, which also cancels an open action. Route new undo/redo call sites through those wrappers, and never push from selection handlers. A new selection kind needs a field on `NavigationLocation` plus capture, restore and `IsStillPresent` handling in `MainWindow.Navigation.cs`. The macOS system menu bar is a live mirror of the in-window `MainMenu` (`NativeMenuBuilder`, from `MainWindow.CreateNativeMenu()`): headers, nesting, enabled and checked state and gestures (Ctrl becomes Cmd) all come from the in-window items, so add a menu item only in `MainWindow.axaml`. `NativeMenuParityScenarioTests` fails when the two differ. A hotkey whose Mac gesture differs from its first (Redo: Ctrl+Y, Cmd+Shift+Z on Mac) sets `HotkeyDefinition.MacPreferredGesture`; menus and the shortcuts panel pick it through `DisplayTextFor(isMacOS)`. Save As is the `save-as` hotkey (Ctrl/Cmd+Shift+S); `save` forbids Shift so the two do not collide.

**Mac landmines.** AppKit gives a menu's key equivalent to the menu before the focused control, so a native item's gesture must never be a key a text box needs: Back/Forward are Cmd+[ / Cmd+] on Mac because Option+Left/Right is word navigation, and the Edit > Copy/Cut/Paste items act on a focused `TextBox` before the selected chain or sequence. Avalonia's native menu exporter also crashes the process if a shown `NativeMenuItem.Menu` is swapped or removed, so `NativeMenuBuilder` replaces a whole native item when its in-window item gains or loses children (File > Open Recent), never edits it.

## Anything visible or felt matches its closest equivalent; cursors are the sharp edge

Any new or changed visible or interactive thing (a control, border, icon, spacing, drag feedback, cursor) is compared with the closest existing equivalent in the editor first; when none settles the choice, ask Victor instead of picking a new convention. For cursors specifically: use `StandardCursorType` values (Win32 `IDC_*` while a drag holds the capture), never a custom bitmap, because Avalonia has no closed "grabbing" hand. `DragCursors` holds two mappings for each `TimelineCursor` (`StockCursorId` on Windows, `ForHover` elsewhere); change both. The ANIMATIONS tree reorder uses OS drag-and-drop, so its cursor is the OS's; the pointer-capture reorders (`TimelineCursor.Reorder`) show the plain arrow.
