# IGB4 — Friction Log

Friction hit while building the IGB4 sample, for review after the game ships. Each item: what
happened, suggested fix, status.

**Review status:** all items reviewed (2026-11-29). Remaining work lives in the linked issues.

## Open — FRB2

1. **Gum gamepad/keyboard UI defaults are undiscoverable and crash when repeated.** Gum Forms focus
   needs `Engine.Gum.UseGamepadDefaults()` / `UseKeyboardDefaults()`; neither FRB2 code nor skills
   mention them (verified by grep). Calling them per screen start crashed on restart (same gamepad
   registered twice). **Decided:** Gum makes them idempotent (vchelaru/Gum#8597); no skill change.
2. **Two `Vector2` types.** `HexGrid`/`Entity` use `System.Numerics.Vector2`; `using
   Microsoft.Xna.Framework;` (needed for `Color`) brings XNA's, and they don't convert. Skill rule
   added. **Decided:** keep the API and the engine-overview skill rule (alias `Color`). Revisit
   later: fewer XNA types in public signatures (e.g. `System.Drawing.Color`); count them first.
3. **Automation seeding runs too late.** `EnableAutomationMode` after `base.Initialize` runs after the
   first screen's `CustomInitialize` already used a time-seeded RNG. Skill + XML doc fixed.
   **Decided:** `EnableAutomationMode` works in any order relative to `Initialize` (#2218, in progress).
4. **Automation `record_next_screenshot` silently drops captures** armed less than ~7 frames apart (2 of 10
   written). **Decided:** queue captures and tag replies (#2219, in progress).
5. **Automation can't inject tuning.** Had to hand-edit tuning JSON in build output.
   **Decided:** `--frb-content-override path=file` command-line option (#2220, in progress).
6. **No per-entity opacity for Gum visuals.** `GraphicalUiElement` has no `Alpha`; multi-element
   visuals needed a container, manual Y-flip, and a per-shape fade helper. *Suggest:* entity-level
   opacity applied at draw time, like `IsVisible`. **Decided:** leave it. Per-shape alpha overlaps where children stack; a render-target container fixes that but is heavy. Revisit if another game needs it.
7. **sample-project-setup lacks a Common + head + Tests layout for Gum codegen samples.** Pieced
   together from multiplatform-conversion and Solitaire. **Decided:** template option for an optional Tests project, skill points at it (#2222, in progress).
8. **Web frame time ~2× budget** (~33 ms draw for ~1,183 Gum draw entries; GPU flush only 0.4 ms).
   Per stage: submit 14.4 ms (render-state check 5.3 ms on every entry, Apos vertex building
   5.8 ms), orderer 9 ms, layout re-run for moving balls 5.5 ms, PreRender walk 2.3 ms, RT bake
   walk 1 ms. ~Half the shape entries are non-drawing Runtime wrappers. Fixes in progress:
   `GumDrawOrder` option (merged, hierarchical saves ~10 ms), drop non-drawing wrappers in Gum
   (in progress). Gum #8588 (grid orderer) cut pair tests 2.3× but not time; left open.

## Open — Gum / gumcli

9. **Text has no letter spacing (tracking).** Filed: vchelaru/Gum#8587 (January 2027).
10. **gumcli `edit` can't set Polygon points or a dashed stroke**; no filled polygon (triangle
    pointer faked with a rotated square). **Decided:** filled `PolygonRuntime` first (vchelaru/Gum#8598, in progress); gumcli point editing and dashes later.
11. **gumcli `new` adds 3 demo screens and a sprite sheet** every project must remove.
    **Filed:** vchelaru/Gum#8599 (problem only; a Gum agent picks the fix).
12. **gumcli `codegen` prints the syntax-version fallback warning hundreds of times.**
    **Filed:** vchelaru/Gum#8600 (print once; fix the cause, Gum or project side).
13. **Generated classes are `internal`**, so they can't be the type of a public entity property
    (CS0053). **Filed:** vchelaru/Gum#8601 (unclear whether/how codegen supports public; needs Gum docs).
14. **Gum theming/styling wasn't discoverable from FRB2's skills**, so the agent rebuilt a Forms
    button (`PillButtonGum`) instead of styling one, and missed states caused the pushed-turns-purple
    bug. **Fixed:** gumcli skill links Gum's styling and themes docs.

15. **New codegen's `StandardElements.Generated.cs` uses `XmlSerializer`**, which is not
    trim/AOT-safe, while FRB2 declares `IsAotCompatible=true`. Unchecked on AOT targets.
    **Filed:** vchelaru/Gum#8602 (embedded data should match the project's JSON format).
16. **Solitaire still uses obsolete ColoredRectangle/RoundedRectangle** (68 CS0618 left after the
    preview.12 regen). **Decided:** migrate to `Rectangle` with a visual check (#2226, in progress).

20. **Web head must switch the Gum file extension in shared `Game1`** (`OperatingSystem.IsBrowser()`
    → `.gumpkg`). **Decided:** leave it. Auto-picking assumes a `.gumpkg` exists, so it's error prone.
21. **Template vendors its web host instead of referencing `FlatRedBall2.BlazorGL`**, so it carries a
    duplicate copy of the wwwroot-registration target (will drift). The copy is deliberate (users
    edit `frb-host.js`/`Index.razor`) and `FlatRedBall2.BlazorGL` isn't published to NuGet.
    **Decided:** keep the copy, plus a CI test that fails when the two targets differ (#2227, in progress).
22. **`Cursor.PrimaryPressed` is sampled once per frame**; a press+release inside one slow frame is
    lost on web. **Decided:** skip for now.
23. **`gumcli pack -o` throws if the output directory doesn't exist.** **Filed:** vchelaru/Gum#8603.
24. **CI `tests.yml` doesn't run on PRs into feature branches** (e.g. `igb4-sample`); stacked PRs need
    manual dispatch. **Decided:** leave it (stacked PRs are rare; the PR into main runs CI).
25. **Stopping `timeout dotnet run` orphans the dev server**, which then serves a stale manifest.
    **Decided:** `tools/serve-web.ps1` that kills the process tree, referenced by the skills (#2231, in progress).

26. **Automation mode isn't wired in most samples** (only IGB4, ShmupSpace, GlueLoaderScratch);
    PlatformKing, Solitaire, GumFormsPopupTest need it added by hand, Beefball has its own
    screenshot driver. **Decided:** wire it into every sample and both templates, and seed
    Solitaire's deal (#2232, in progress).

27. **No shared automation client script**; each agent writes its own driver to send keys, clicks
    and screenshot requests. **Decided:** no client; piping a `.jsonl` file is the standard way,
    confirmed and fixed in #2235 (in progress).
28. **KNI startup log lines share stdout with automation replies**, so clients must skip non-JSON
    lines. **Covered by #2235.**
29. **Solitaire's one-call `Initialize<GameScreen>` start leaves no slot for `EnableAutomationMode`.**
    **Resolved:** the call works before `Initialize` (#2221).

30. **Automation drops screenshots when commands are piped in a batch**, and the
    `record_next_screenshot` reply arrives one step late, so replies don't line up with commands.
    **Resolved:** captures are queued and replies tagged (#2223).

31. **`gumcli edit` can't edit a standard element's variable references** (e.g. `Styles.X.Red` →
    `FillRed` after a Rectangle migration), and `gumcli resave` rewrites ~20 unrelated files, so the
    Solitaire migration (#2226) hand-edited those strings. Worse, clearing a value that references
    read silently re-evaluated them to Rectangle's default (255), whitening colors with no error
    from `gumcli check`. **Filed:** vchelaru/Gum#8606, #8607, #8608.
32. **Solitaire isn't reproducible under automation**: no `EnableAutomationMode()` call and it deals
    with `new Random()`, so before/after captures needed a temporary patch. **Covered by #2232.**

33. **Template web builds never generate `content-manifest.json`**, so `frb-host.js` content
    prefetch does nothing in games made from the template. **Decided:** copy the manifest step into
    the template and cover it with the drift test (#2236, in progress).

## Open — agent tooling

17. **Worktree guard rejects `cd <worktree> && dotnet …`** as "names git"; agents fall back to
    scratchpad scripts. It's Claude Code's built-in worktree isolation, not a repo hook.
    **Decided:** skip.
18. **`.claude/skill_change_log.jsonl` is gitignored**, so the skill-change-logging rule's entries
    vanish in worktrees. **Decided:** delete the skill and its rule (#2239, in progress).
19. **Bash calls over ~180 s auto-background**, which breaks one-shot `gh pr checks --watch
    --fail-fast`. Claude Code behavior. **Decided:** skip for now.

## Resolved

- **gumcli/runtime version skew** (newer gumcli emitted attributes the runtime lacked) — GumCli
  pinned as a repo-local tool; Gum bumped to 2026.11.28.1-preview.12 (Gum bump PR).
- **Obsolete `MonoGameGum.GueDeriving` warnings from codegen** — regenerated with preview.12 (Gum bump PR).
- **No way to tell touch from mouse per press** — `ICursor.LastInputDevice` (PR #2203).
- **Build-generated wwwroot files not served on web** (`.gumpkg` 404; Solitaire had fixed it
  locally only) — engine target registers them; all sample heads + template use it (web PR).
- **Orphaned dev server serving a stale manifest** — skill landmine line (web PR).
- **`run_tests.py` didn't find sample test projects** — fixed in PR #2202.
