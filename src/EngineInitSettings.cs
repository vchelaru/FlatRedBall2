using System;
using System.Collections.Generic;

namespace FlatRedBall2;

/// <summary>
/// Controls how startup validation reacts when configured Gum font files are missing.
/// </summary>
public enum MissingGumFontFileBehavior
{
    /// <summary>Write a warning and continue startup.</summary>
    Warn,
    /// <summary>Throw and fail startup when any configured file is missing.</summary>
    Throw
}

/// <summary>
/// The order Gum visuals are drawn in within one batch of Gum draws. See <see cref="EngineInitSettings.GumDrawOrder"/>.
/// </summary>
public enum GumDrawOrder
{
    /// <summary>
    /// Reorders draws so same-kind draws (same texture, or all shapes) sit together, without changing
    /// how any two overlapping visuals stack.
    /// </summary>
    GroupedByBatch,
    /// <summary>Draws each visual's tree depth-first, in the order it was added.</summary>
    Hierarchical
}

/// <summary>
/// Startup configuration passed to <see cref="FlatRedBallService.Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>.
/// All properties are read once at initialization time — changes after that call have no effect.
/// </summary>
public class EngineInitSettings
{
    /// <summary>
    /// Path to a Gum project file (.gumx) to load at startup.
    /// When set, Gum initializes in project mode and loads UI definitions from the file.
    /// When null, Gum initializes in code-only mode using default V3 visuals.
    /// </summary>
    public string? GumProjectFile { get; init; }

    /// <summary>
    /// Path to a Glue project file (.gluj) to load at startup, exposed afterwards as
    /// <see cref="FlatRedBallService.GlueProject"/>.
    /// </summary>
    /// <remarks>
    /// The project's own Gum project is loaded with it, so a Glue project's UI needs no separate
    /// <see cref="GumProjectFile"/> — Gum will not work with a project it did not load itself, and
    /// the path is not known until the <c>.gluj</c> has been read. An explicitly set
    /// <see cref="GumProjectFile"/> wins, for a game mixing hand-written UI with a Glue project.
    /// </remarks>
    public string? GlueProjectFile { get; init; }

    /// <summary>
    /// Optional Gum font files to validate at startup (for example entries used by
    /// Text <c>CustomFontFile</c>). Relative paths are interpreted relative to the
    /// directory containing <see cref="GumProjectFile"/>.
    /// </summary>
    public IReadOnlyList<string> GumFontFilesToValidate { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Controls whether missing entries in <see cref="GumFontFilesToValidate"/> throw
    /// during startup or only produce a warning.
    /// </summary>
    public MissingGumFontFileBehavior MissingGumFontFileBehavior { get; init; } = MissingGumFontFileBehavior.Warn;

    /// <summary>
    /// Whether Gum text automatically rebuilds its font at a higher raster size under
    /// <c>Camera.Zoom</c>, for crisper text instead of a stretched/blurry bitmap. Off by default,
    /// matching Gum's own <c>TextRuntime.UseFontOversampling</c> default — pixel-art games want
    /// blocky/nearest-neighbor text, and it's a project-wide call the game should make, not the
    /// engine. Turning it on also means any <c>Font</c>/<c>FontFamily</c> left at Gum's system-font
    /// default ("Arial") now needs KernSmith to resolve that family at runtime, which fails on
    /// BlazorGL/WASM where there is no OS font store — set an explicit bundled font before opting in
    /// on a web target.
    /// </summary>
    public bool UseFontOversampling { get; init; } = false;

    /// <summary>
    /// Whether Gum draws in premultiplied alpha, matching the engine's own sprites. On by default: Gum
    /// premultiplies the textures and font atlases it loads and blends with <c>BlendState.AlphaBlend</c>,
    /// so transparent edges never show dark fringes under Linear filtering. Set false to keep Gum's
    /// straight-alpha pipeline. Applied during <see cref="FlatRedBallService.Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>;
    /// it cannot be changed afterwards, because textures and fonts already loaded are not converted.
    /// </summary>
    public bool UsePremultipliedGumAlpha { get; init; } = true;

    /// <summary>
    /// How Gum orders its draws. <see cref="GumDrawOrder.GroupedByBatch"/> (the default) cuts GPU
    /// flushes when text, sprites and shapes alternate, but compares the bounds of nearby visuals
    /// every frame, which costs milliseconds on the web when hundreds of Gum visuals are drawn.
    /// <see cref="GumDrawOrder.Hierarchical"/> skips that check; prefer it when the frame's draw-call
    /// count barely changes between the two.
    /// </summary>
    public GumDrawOrder GumDrawOrder { get; init; } = GumDrawOrder.GroupedByBatch;

    /// <summary>
    /// A stable name for this game's saved data, required to use <see cref="FlatRedBallService.Storage"/>:
    /// it names the save folder on desktop and the key namespace in browser storage on web. Leaving it unset makes the
    /// first storage call throw <see cref="InvalidOperationException"/>, on every platform. Letters,
    /// digits, space, '-', '_', '.'; at most 64 characters. Renaming it later orphans existing saves.
    /// </summary>
    /// <remarks>
    /// Initialize replaces <see cref="FlatRedBallService.Storage"/>'s backend, so set a custom
    /// <see cref="IO.GameStorage.Backend"/> after Initialize, not before.
    /// </remarks>
    public string? StorageName { get; init; }

    /// <summary>
    /// Desktop only: the exact folder to keep saves in, instead of the default per-user location
    /// (<c>FileStorageBackend.DefaultRoot</c>). <see cref="StorageName"/> is still required
    /// and is not appended. Ignored on web.
    /// </summary>
    public string? StorageRootDirectory { get; init; }

    /// <summary>
    /// Records a load-time breakdown during boot and prints it once the start-up screen has
    /// finished loading — see <see cref="FlatRedBallService.StartupTiming"/>. Off by default.
    /// <para>
    /// Enabling has to happen here rather than on the profiler itself: the phases worth measuring
    /// run inside <see cref="FlatRedBallService.Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>,
    /// so switching it on afterwards would miss all of them.
    /// </para>
    /// </summary>
    public bool ProfileStartup { get; init; } = false;
}
