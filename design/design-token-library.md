# Design Token Library for .NET

Nov 29, 2026 · @Victor

## Purpose

Build one .NET library that reads and resolves DTCG design token files, so the AnimationEditor, Gum, FRB2 game runtimes and the FRB editor all agree on what a token file means. A search of NuGet, GitHub and the DTCG tool list (23 tools) found no maintained, spec-compliant C# library; the only full .NET implementation is F# and AGPL-3.0.

The library implements the [DTCG Format Module 2025.10](https://www.w3.org/community/reports/design-tokens/CG-FINAL-format-20251028/). It defines no file format of its own. How a content file references a token (for example `{Boss:Eye.Spread}` in `.achx`) stays each tool's own convention.

## Requirements

Every consumer needs the same read-and-resolve core; tools also need writing and watching.

| Consumer | Needs |
| --- | --- |
| AnimationEditor | Parse, resolve, per-token errors, list tokens for a picker, reload on change |
| Gum tool | Same, plus an embedded editor panel that adds and edits tokens |
| FRB2 game runtime (desktop, mobile, web) | Load from a stream, read values by path every frame, hot reload |
| FRB editor | Parse and resolve |

Functional requirements:

1. **Read from a `Stream` or string**, never only a path, so web builds and `TitleContainer` work.
2. **Easy queries by dot path**, the same path DTCG aliases use: `tokens.GetSingle("Enemy.Speed")`, `TryGetSingle`, and a raw lookup for types not yet resolved. Accessor names follow .NET runtime type names, like `JsonElement` (`GetSingle`, `GetDouble`, `GetInt32`, `GetBoolean`, `GetString`).
3. **Cached handles** for per-frame reads: `var speed = tokens.Single("Enemy.Speed")`, then `speed.Value`. A handle updates in place on reload and raises its own change event.
4. **Resolve aliases** inside a file and across override layers, including chains. Circular and missing targets are errors.
5. **Hot reload with change events**, similar to a feature-flag SDK such as LaunchDarkly: a set-wide `Changed` event listing each changed path with its old and new value, plus per-handle events.
6. **Read and write**, including structural edits (see Writing token files).
7. **Override layers**: an ordered stack of files where later files override earlier ones by path (for example base, then `Hard.tokens.json`). Switching the stack raises change events for exactly what changed.
8. **Game types**: `boolean` and `string` tokens (see DTCG spec coverage).
9. **Thorough tests**, including byte-identical round trips.

Platform requirements:

- Runs on every .NET platform: multi-targets `net8.0` and `netstandard2.0`.
- Native AOT and trimming safe: `Utf8JsonReader`/`JsonDocument`, no reflection serialization, `IsAotCompatible` on `net8.0`.
- No dependencies beyond the .NET base library (plus the System.Text.Json package on `netstandard2.0`).

Non-goals:

- Code generation for CSS or other platforms (Style Dictionary's job).
- Defining how content files reference tokens; each tool keeps its own convention.
- The DTCG Resolver Module format in v1. Override layers use the library's own API until that spec is stable.

## DTCG spec coverage

v1 parses the whole file structure but resolves values only for `number`; other types are kept as raw JSON so nothing is lost. The AnimationEditor's merged parser already covers the structure column.

| Feature | v1 | Notes |
| --- | --- | --- |
| Groups, nesting, `$description` | Yes |  |
| `$type` inherited from the nearest group | Yes | A token with no resolvable type is an error, never guessed |
| `{a.b}` aliases and alias chains | Yes | Circular and missing targets are errors |
| `$ref` JSON Pointer | Yes |  |
| `$extends`, `$root` | Yes |  |
| `$deprecated`, `$extensions` | Read and exposed | Never interpreted |
| `number` | Resolved |  |
| `dimension`, `duration` | Raw JSON | Next types to resolve; units `px`/`rem`, `ms`/`s` |
| `color` | Raw JSON | Needs a color space model |
| Other types (`fontFamily`, `shadow`, composites) | Raw JSON | Only on demand |
| Math expressions (Tokens Studio extension) | No | Not in the spec |

**Game types.** `boolean` and `string` are custom `$type` values with plain JSON values (`"$value": true`, `"$value": "Shubby"`). They match the names [Terrazzo](https://terrazzo.app/docs/reference/tokens/) ships and the open DTCG proposal [#234](https://github.com/design-tokens/community-group/issues/234). Strictly they break §8 ("every design token MUST use one of these types"). `$extensions` was rejected for this because the spec limits it to optional metadata.

**Lenient by default.** `boolean`, `string` and any other tool's unknown types are read, kept and written back unchanged. A `Strict` option rejects anything outside the spec.

**Errors never throw during a reload.** Creating a handle for a path that doesn't exist throws, so typos fail at startup. If a reload breaks a token (bad JSON, deleted token, circular alias), handles keep their last good value and an `Errors` event and list report what's wrong.

## Design

One core package holds the reader, writer, resolver, override layers, handles and file watcher. Only pieces with heavy dependencies get their own packages later: an Avalonia editor panel and a C# source generator that emits typed properties (`GameTokens.Enemy.Speed`) wrapping handles.

Core types:

| Type | Role |
| --- | --- |
| `TokenDocument` | One parsed file: groups, tokens, raw JSON text kept for in-place edits. Load from `Stream` or string; `Save` writes it back. |
| `TokenSet` | An ordered stack of documents (override layers) with resolved values, queries, handles, change events and errors. |
| `TokenHandle<T>` | A cached reference to one path: `Value`, `Changed` event, last good value kept on error. |
| `TokenError` | Path, kind (missing, circular alias, type mismatch, malformed JSON...) and message. |
| `TokenFileWatcher` | Optional; flags changed files for a `TokenSet`. Marked `[UnsupportedOSPlatform("browser")]`. |

API sketch:

```csharp
var tokens = new TokenSet();
tokens.AddLayer(TokenDocument.Load(baseStream));      // base values
tokens.AddLayer(TokenDocument.Load(hardStream));      // overrides

float speed = tokens.GetSingle("Enemy.Speed");        // one-off read
var spread = tokens.Single("Shubby.Eye.SpreadRight"); // handle; throws if the path doesn't exist
spread.Changed += (old, now) => RebuildStar();

tokens.Changed += e => Log(e.Changes);               // every changed path, old and new value
tokens.Errors   // current problems; never thrown during a reload

// Hot reload, desktop: a watcher flags files; the game applies them once a frame on its own thread.
using var watcher = new TokenFileWatcher(tokens, "Content/Tuning");
tokens.ApplyPendingChanges();   // in the update loop; a flag check when nothing changed

// Web or custom channel: reload directly, events fire on the caller's thread.
tokens.Reload(layerIndex: 0, newStream);
```

**Threading.** The watcher only flags files. `ApplyPendingChanges()` re-reads flagged files, re-resolves, compares old and new values, swaps them in, and raises events for exactly the paths that changed, all on the caller's thread. A file change that alters no resolved value raises nothing.

## Writing token files

The writer supports full structural edits, and every edit changes only the text it affects. Token files are often shared with other tools and people, so the library never re-serializes a whole file.

- **Untouched round trip is byte-identical.** Load then save with no edits returns the exact bytes, including indentation, key order, number formatting and line endings.
- **Value edits** replace only the value's text at its position: `doc.SetValue("Enemy.Speed", 140)`, and the same for `$description`.
- **Structural edits**: add, rename, move and delete tokens and groups. New entries copy the indentation and line endings of their neighbours. Renaming or moving a token rewrites every alias that points at it, in the same file and in other loaded layers.
- **Unknown content is preserved**: `$extensions`, unknown `$type` values and unknown members survive any edit.
- **Edits are atomic per call**: an edit that would leave invalid JSON or a dangling alias is refused with an error, and the document is unchanged.

Build order: value edits first (what the AnimationEditor and hot-reload tooling need), structural edits with the editor panel.

## Migration

The FlatRedBall2 AnimationEditor is the first consumer, and it switches over in the same change that creates the library, so two parsers never exist side by side.

- **Moves to the library:** DTCG parsing, `$type` inheritance, alias and `$ref`/`$extends` resolution, and token errors, from `AnimationEditor.Core/Tokens/DesignTokenFile.cs` and the resolver in the same folder.
- **Stays in the AnimationEditor:** `.achx` token references (`{Boss:Shubby.Eye.SpreadRight}`), file aliases, finding token files, re-baking, locks and paste mapping. These are the editor's convention for content files, not part of DTCG.
- Gum and FRB2 runtimes adopt the library after that, using the same API.

## Testing and prior art

The test suite pins behavior that other tools and people depend on, so it carries the most weight in review.

- **Round trips:** a corpus of real-world token files (varied indentation, CRLF and LF, key orders, number formats, `$extensions`) must load and save byte-identical with no edits.
- **Edits:** each value and structural edit changes only the expected text; a before and after pair per case.
- **Resolution:** aliases, chains, `$ref`, `$extends`, `$type` inheritance, layer overrides and every error kind.
- **Change events:** reloads and layer switches raise exactly the changed paths with correct old and new values, and nothing for unchanged values.
- **Platforms:** tests run on `net8.0` and a `netstandard2.0` host, plus a Native AOT publish smoke test.

Prior art:

- [Terrazzo](https://github.com/terrazzoapp/terrazzo) (JavaScript, MIT, about 500 stars, actively maintained): its parser and resolver are the best reference for spec behavior, and its `boolean` and `string` types are the ones adopted here.
- No maintained C# DTCG library exists. The only full .NET implementation, FnTools.DesignTokens, is F# and AGPL-3.0, so it can't be used or copied.

## Open questions

- [ ] Library name. Style like ShadowDusk and KernSmith; nothing suggesting AI or crypto, no easily misspelled words.
- [ ] Which types resolve after `number`, `boolean` and `string`: likely `dimension`, `duration` and `color`, on demand.
- [ ] When to adopt the DTCG Resolver Module format for override layers, once that spec is stable.
- [ ] Whether a DTCG conformance test set exists to run against (unverified).
