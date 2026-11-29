# IGB4 — Friction Log

Friction hit while building the IGB4 sample, for review after the game ships. Each item: what
happened, suggested fix, status.

## Open — FRB2

1. **Gum gamepad/keyboard UI defaults are undiscoverable and crash when repeated.** Gum Forms focus
   needs `Engine.Gum.UseGamepadDefaults()` / `UseKeyboardDefaults()`; neither FRB2 code nor skills
   mention them (verified by grep). Calling them per screen start crashed on restart (same gamepad
   registered twice). *Suggest:* FRB2 calls both once at engine startup, opt-out setting.
2. **Two `Vector2` types.** `HexGrid`/`Entity` use `System.Numerics.Vector2`; `using
   Microsoft.Xna.Framework;` (needed for `Color`) brings XNA's, and they don't convert. Skill rule
   added. *Suggest:* fewer XNA types in public signatures, or document the alias pattern in XML docs.
3. **Automation seeding runs too late.** `EnableAutomationMode` after `base.Initialize` runs after the
   first screen's `CustomInitialize` already used a time-seeded RNG. Skill + XML doc fixed.
   *Suggest:* a `seed` on `EngineInitSettings`, or `Initialize<T>` activates automation itself.
4. **Automation `record_next_screenshot` silently drops captures** armed less than ~7 frames apart (2 of 10
   written). *Suggest:* queue armed captures or error when one is replaced.
5. **Automation can't inject tuning.** Had to hand-edit tuning JSON in build output.
   *Suggest:* a `content_override` command or env-var hook.
6. **No per-entity opacity for Gum visuals.** `GraphicalUiElement` has no `Alpha`; multi-element
   visuals needed a container, manual Y-flip, and a per-shape fade helper. *Suggest:* entity-level
   opacity applied at draw time, like `IsVisible`.
7. **sample-project-setup lacks a Common + head + Tests layout for Gum codegen samples.** Pieced
   together from multiplatform-conversion and Solitaire. *Suggest:* a short section in that skill.
8. **Web frame time ~2× budget** (~33 ms draw for ~1,183 Gum draw entries; GPU flush only 0.4 ms).
   Per stage: submit 14.4 ms (render-state check 5.3 ms on every entry, Apos vertex building
   5.8 ms), orderer 9 ms, layout re-run for moving balls 5.5 ms, PreRender walk 2.3 ms, RT bake
   walk 1 ms. ~Half the shape entries are non-drawing Runtime wrappers. Fixes in progress:
   `GumDrawOrder` option (merged, hierarchical saves ~10 ms), drop non-drawing wrappers in Gum
   (in progress). Gum #8588 (grid orderer) cut pair tests 2.3× but not time; left open.

## Open — Gum / gumcli

9. **Text has no letter spacing (tracking).** Filed: vchelaru/Gum#8587 (January 2027).
10. **gumcli `edit` can't set Polygon points or a dashed stroke**; no filled polygon (triangle
    pointer faked with a rotated square). *Suggest:* filled polygons + dashed strokes.
11. **gumcli `new` adds 3 demo screens and a sprite sheet** every project must remove.
    *Suggest:* `--no-demo-screens`.
12. **gumcli `codegen` prints the syntax-version fallback warning hundreds of times.**
    *Suggest:* print once.
13. **Generated classes are `internal`**, so they can't be the type of a public entity property
    (CS0053). *Suggest:* option to generate public classes, or note in the gumcli skill.
14. **Restyling a Forms button means rebuilding it**: a component derived from ButtonStandard can't
    edit the base's state category, so `PillButtonGum` was built from scratch with ButtonBehavior.
    Partial state sets also caused the "pushed turns purple" bug. *Suggest:* a gumcli template for a
    styled Forms control skin with all states pre-filled.

15. **New codegen's `StandardElements.Generated.cs` uses `XmlSerializer`**, which is not
    trim/AOT-safe, while FRB2 declares `IsAotCompatible=true`. Unchecked on AOT targets.
    *Suggest:* JSON source-gen or no serializer in generated code.
16. **Solitaire still uses obsolete ColoredRectangle/RoundedRectangle** (68 CS0618 left after the
    preview.12 regen). Needs a content migration to `Rectangle` plus a visual check (in TODOS).

20. **Web head must switch the Gum file extension in shared `Game1`** (`OperatingSystem.IsBrowser()`
    → `.gumpkg`). *Suggest:* an `EngineInitSettings` option that picks the bundle on browser.
21. **Template vendors its web host instead of referencing `FlatRedBall2.BlazorGL`**, so it carries a
    duplicate copy of the wwwroot-registration target (will drift). *Suggest:* template references
    the package and gets the targets automatically.
22. **`Cursor.PrimaryPressed` is sampled once per frame**; a press+release inside one slow frame is
    lost on web. *Suggest:* latch DOM press edges between frames in the Blazor input path.
23. **`gumcli pack -o` throws if the output directory doesn't exist.** *Suggest:* create it.
24. **CI `tests.yml` doesn't run on PRs into feature branches** (e.g. `igb4-sample`); stacked PRs need
    manual dispatch. *Suggest:* `pull_request` on all branches.
25. **Stopping `timeout dotnet run` orphans the dev server**, which then serves a stale manifest.
    Skill landmine added. *Suggest:* a `tools/serve-web.ps1` that kills the process tree.

26. **Automation mode isn't wired in most samples** (only IGB4, ShmupSpace, GlueLoaderScratch);
    PlatformKing, Solitaire, GumFormsPopupTest need it added by hand, Beefball has its own
    screenshot driver. *Suggest:* the sample template/`sample-project-setup` wires
    `EnableAutomationMode()` by default (it's compiled out of Release).

27. **No shared automation client script**; each agent writes its own driver to send keys, clicks
    and screenshot requests. *Suggest:* commit a small runner under `scripts/` and point the
    automation-mode skill at it.
28. **KNI startup log lines share stdout with automation replies**, so clients must skip non-JSON
    lines. *Suggest:* route them to stderr, or note it in the automation-mode skill.
29. **Solitaire's one-call `Initialize<GameScreen>` start leaves no slot for `EnableAutomationMode`.**
    *Suggest:* `--frb-auto` activates automation inside `Initialize` itself (also fixes #3).

30. **Automation drops screenshots when commands are piped in a batch**, and the
    `record_next_screenshot` reply arrives one step late, so replies don't line up with commands.
    *Suggest:* replies tagged with the command they answer; note one-command-at-a-time in the skill.

## Open — agent tooling

17. **Worktree guard rejects `cd <worktree> && dotnet …`** as "names git"; agents fall back to
    scratchpad scripts. Pattern looks too broad.
18. **`.claude/skill_change_log.jsonl` is gitignored**, so the skill-change-logging rule's entries
    vanish in worktrees. Un-ignore it or drop the rule.
19. **Bash calls over ~180 s auto-background**, which breaks one-shot `gh pr checks --watch
    --fail-fast`. Handoff briefs should say so.

## Resolved

- **gumcli/runtime version skew** (newer gumcli emitted attributes the runtime lacked) — GumCli
  pinned as a repo-local tool; Gum bumped to 2026.11.28.1-preview.12 (Gum bump PR).
- **Obsolete `MonoGameGum.GueDeriving` warnings from codegen** — regenerated with preview.12 (Gum bump PR).
- **No way to tell touch from mouse per press** — `ICursor.LastInputDevice` (PR #2203).
- **Build-generated wwwroot files not served on web** (`.gumpkg` 404; Solitaire had fixed it
  locally only) — engine target registers them; all sample heads + template use it (web PR).
- **Orphaned dev server serving a stale manifest** — skill landmine line (web PR).
- **`run_tests.py` didn't find sample test projects** — fixed in PR #2202.
