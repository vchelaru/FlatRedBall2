using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FlatRedBall2.Audio;
using FlatRedBall2.Diagnostics;
using FlatRedBall2.UI;
using FlatRedBall2.Input;
using FlatRedBall2.Rendering;
using FlatRedBall2.Rendering.Batches;
using FlatRedBall2.Utilities;
using Gum.Forms;
using Gum.GueDeriving;
using Gum.Wireframe;
using KernSmith;
using KernSmith.Gum;
using KernSmith.Rasterizers.StbTrueType;
using Gum;
using Gum.Renderables;
using Microsoft.Xna.Framework.Content;

namespace FlatRedBall2;

/// <summary>
/// The engine root. Owns the <see cref="CurrentScreen"/>, the per-engine subsystems
/// (<see cref="Input"/>, <see cref="Audio"/>, <see cref="Content"/>, <see cref="Time"/>,
/// <see cref="Random"/>, <see cref="RenderDiagnostics"/>), and the integration with the
/// MonoGame <see cref="Microsoft.Xna.Framework.Game"/> loop.
/// <para>
/// Most games access the engine through <see cref="Default"/>, the single static instance,
/// and call <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>, <see cref="Update"/>, and <see cref="Draw"/> from the
/// matching <c>Game</c> hooks.
/// </para>
/// </summary>
public partial class FlatRedBallService
{
    /// <summary>The shared engine instance used by every screen, entity, and factory.</summary>
    public static FlatRedBallService Default { get; } = new FlatRedBallService();

    // In-progress profile being filled during the current frame. Mutated in place by Screen.Update
    // and the engine's Update/Draw methods. NOT user-visible — reads during the frame would mix
    // current-frame phase values against previous-frame totals. Committed to _lastFrame at the
    // end of Draw, when the frame's measurements are all populated.
    internal FrameProfile _frameProfile;
    private FrameProfile _lastFrame;

    /// <summary>
    /// Snapshot of the most recently completed frame's timing breakdown. Coherent by design —
    /// every field comes from the same frame, captured at end-of-Draw. Read at any point in the
    /// next frame (e.g. in <see cref="Screen.CustomActivity"/>) for HUD / profiling output.
    /// See <see cref="FrameProfile"/> for what each field measures.
    /// </summary>
    public FrameProfile LastFrame => _lastFrame;

    private Game? _game;
    private GraphicsDeviceManager? _graphicsManager;
    private SpriteBatch? _spriteBatch;
    private Texture2D? _whitePixel;
    private Action? _pendingScreenChange;
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
    private Type? _lastScreenType;
    private Action<Screen>? _lastScreenConfigure;
    private readonly List<GraphicalUiElement> _gumUpdateList = new();
    private readonly GameSynchronizationContext _syncContext = new();
    private readonly GumService _gum = new GumService();
    // Feeds Gum's browser mouse button listener to the engine cursor, so clicks shorter than a
    // frame reach it on web. Kept to unsubscribe at Shutdown: BrowserInputEvents.Default is static.
    private Action<global::Gum.Input.BrowserMouseButtonChange>? _browserButtonHandler;
    // Overlay is full-window screen-space UI that must NOT inherit any specific camera's Zoom.
    // We use a dedicated pixel-space camera (Zoom=1, OrthoSize=back-buffer pixels) so
    // PixelsPerUnit==1 — the Gum batch's scale matrix becomes identity, and OverlayRoot's
    // pixel-sized canvas renders 1:1.
    private readonly Camera _overlayCamera = new Camera();

    /// <summary>
    /// Constructs an engine instance and auto-detects <see cref="SourceContentRoots"/>. Most
    /// games use <see cref="Default"/> rather than constructing their own — multi-instance
    /// engines are only useful for advanced testing scenarios.
    /// </summary>
    public FlatRedBallService()
    {
        Audio.Time = Time;
        Content.LiveRenderables = () => CurrentScreen.RenderList;
        SourceContentRoots = new List<string>(DetectSourceContentRoots(AppContext.BaseDirectory));
        OutputContentRoot = IO.TitleLocation.Default;
        _focus.Lost += RaiseFocusLost;
        _focus.Gained += RaiseFocusGained;
    }

    /// <summary>
    /// Absolute paths to the project's source content folders, used by
    /// <see cref="Screen.WatchContentDirectory(string, Action{string}, string?)"/> to locate the
    /// files the user actually edits (vs the copies MSBuild dropped into the build output).
    /// <para>
    /// Auto-detected at construction by walking up from <see cref="AppContext.BaseDirectory"/>:
    /// if a solution file (<c>.sln</c>/<c>.slnx</c>) is found, every referenced project that has
    /// a <c>Content/</c> subdirectory is added to this list (so multi-project samples like
    /// <c>Common</c>+<c>Desktop</c> just work). Otherwise we fall back to the first <c>.csproj</c>
    /// directory found going up. In a shipping build neither is found and the list is empty —
    /// <c>WatchContent</c>* overloads silently no-op.
    /// </para>
    /// <para>
    /// The list is mutable: clear and add to override auto-detection (e.g. unusual project
    /// layouts, content outside any <c>Content/</c> folder).
    /// </para>
    /// </summary>
    public IList<string> SourceContentRoots { get; }

    /// <summary>
    /// Absolute path to the build-output folder where copied content lives at runtime. Defaults
    /// to where MonoGame's <c>TitleContainer</c> reads from: <see cref="AppContext.BaseDirectory"/>,
    /// except inside a macOS <c>.app</c> with a <c>Contents/Resources</c> folder, where it is that
    /// folder. Override only if your build pipeline writes content somewhere else.
    /// </summary>
    public string OutputContentRoot { get; set; }

    /// <summary>
    /// Walks up from <paramref name="startDirectory"/> looking for a solution file
    /// (<c>.sln</c>/<c>.slnx</c>) within ~10 levels. If found, returns every referenced
    /// project directory that has a <c>Content/</c> subdirectory. If no solution is found,
    /// falls back to the first <c>.csproj</c> directory found going up (single element).
    /// Returns an empty sequence if neither is found. Public for testing.
    /// </summary>
    public static IReadOnlyList<string> DetectSourceContentRoots(string startDirectory)
    {
        // Walk up looking for a solution file first — multi-project samples usually have
        // their content in a sibling project (e.g. Common) rather than the head project (Desktop).
        var dir = new DirectoryInfo(startDirectory);
        for (int i = 0; i < 10 && dir != null; i++)
        {
            var slnFiles = SafeGetFiles(dir, "*.sln").Concat(SafeGetFiles(dir, "*.slnx")).ToArray();
            if (slnFiles.Length > 0)
            {
                var roots = ParseSolutionForContentRoots(slnFiles[0].FullName);
                if (roots.Count > 0) return roots;
                // Solution found but no project under it has a Content/ folder — fall through
                // to the .csproj fallback so we still return *something* useful.
                break;
            }
            dir = dir.Parent;
        }

        // Fallback: nearest .csproj going up. Matches the historical single-root behavior.
        dir = new DirectoryInfo(startDirectory);
        for (int i = 0; i < 10 && dir != null; i++)
        {
            if (SafeGetFiles(dir, "*.csproj").Length > 0)
                return new[] { dir.FullName };
            dir = dir.Parent;
        }
        return Array.Empty<string>();
    }

    // A directory we cannot enumerate is simply not a match — keep walking up rather than taking
    // the game down. macOS App Translocation runs a quarantined .app from a read-only nullfs mount
    // at /var/folders/.../AppTranslocation/<uuid>/d, and enumerating that mount point throws
    // IOException "Result too large" (ERANGE, errno 34), so every FlatRedBall2 game double-clicked
    // straight out of a download aborted in this static constructor. A shipping build has no
    // source roots to find anyway; the documented result there is an empty list.
    private static FileInfo[] SafeGetFiles(DirectoryInfo dir, string searchPattern)
    {
        try
        {
            return dir.GetFiles(searchPattern);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<FileInfo>();
        }
    }

    // Parse a .sln (text) or .slnx (XML) for project relative paths, return absolute project
    // directories that contain a Content/ subdirectory. Capped at 50 projects to keep monorepo
    // scans fast — projects without Content/ are filtered before counting.
    private static IReadOnlyList<string> ParseSolutionForContentRoots(string solutionPath)
    {
        const int MaxProjectsScanned = 50;
        var solutionDir = Path.GetDirectoryName(solutionPath)!;
        var ext = Path.GetExtension(solutionPath).ToLowerInvariant();
        IEnumerable<string> relativePaths;

        if (ext == ".slnx")
        {
            try
            {
                var doc = System.Xml.Linq.XDocument.Load(solutionPath);
                relativePaths = doc.Descendants("Project")
                    .Select(p => (string?)p.Attribute("Path"))
                    .Where(p => !string.IsNullOrEmpty(p))!;
            }
            catch
            {
                relativePaths = Array.Empty<string>();
            }
        }
        else
        {
            // .sln format: Project("{type-guid}") = "Name", "Relative\Path.csproj", "{guid}"
            var text = File.ReadAllText(solutionPath);
            var matches = System.Text.RegularExpressions.Regex.Matches(
                text, @"^Project\([^)]*\)\s*=\s*""[^""]*""\s*,\s*""([^""]+\.csproj)""",
                System.Text.RegularExpressions.RegexOptions.Multiline);
            relativePaths = matches.Cast<System.Text.RegularExpressions.Match>()
                .Select(m => m.Groups[1].Value);
        }

        var roots = new List<string>();
        int scanned = 0;
        foreach (var rel in relativePaths)
        {
            if (scanned++ >= MaxProjectsScanned) break;
            var projAbs = Path.GetFullPath(Path.Combine(solutionDir, rel.Replace('\\', Path.DirectorySeparatorChar)));
            var projDir = Path.GetDirectoryName(projAbs);
            if (projDir != null && Directory.Exists(Path.Combine(projDir, "Content")) && !roots.Contains(projDir))
                roots.Add(projDir);
        }
        return roots;
    }

    /// <summary>
    /// The MonoGame <see cref="Microsoft.Xna.Framework.Game"/> instance passed to <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>.
    /// Use this to call <see cref="Microsoft.Xna.Framework.Game.Exit"/> or access window/graphics properties.
    /// Throws if accessed before <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/> is called.
    /// </summary>
    public Game Game => _game ?? throw new InvalidOperationException(
        "FlatRedBallService has not been initialized. Call Initialize() first.");

    /// <summary>
    /// The Glue project named by <see cref="EngineInitSettings.GlueProjectFile"/>, or null when none
    /// was given. Its content source is already wired to this engine's loader.
    /// </summary>
    /// <remarks>
    /// Loading happens during <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/> because the project's Gum project has to be
    /// known before Gum initializes. Holding the result here spares the caller a second load:
    /// <code>
    /// service.Initialize(game, new EngineInitSettings { GlueProjectFile = "MyGame.gluj" });
    /// service.Start&lt;GlueScreen&gt;(screen =&gt;
    /// {
    ///     screen.Save = service.GlueProject!.StartUpScreen;
    ///     screen.Project = service.GlueProject;
    /// });
    /// </code>
    /// </remarks>
    public Glue.GlueProject? GlueProject { get; set; }

    /// <summary>
    /// The C# classes bound to Glue entities by name. Every Glue project this engine loads creates its
    /// entities from this registry, so register before or after <c>Initialize</c> and the
    /// registrations also apply after a reload.
    /// </summary>
    /// <remarks>
    /// <code>
    /// FlatRedBallService.Default.GlueEntities.Register&lt;Player&gt;(@"Entities\Player");
    /// FlatRedBallService.Default.Initialize(this, "Content/FrbEditor/MyGame.gluj");
    /// </code>
    /// </remarks>
    public Glue.GlueEntityRegistry GlueEntities { get; } = new();

    /// <summary>
    /// The path <see cref="EngineInitSettings.GlueProjectFile"/> named, or null when none was given.
    /// Relative to <see cref="OutputContentRoot"/>, which is where the build drops the project.
    /// </summary>
    public string? GlueProjectFile { get; private set; }

    /// <summary>
    /// Whether a <see cref="Glue.GlueScreen"/> watches the Glue project's source tree and restarts
    /// itself when Glue writes to it. On by default; hot-reload is already a no-op when no
    /// <see cref="SourceContentRoots"/> entry contains the watched path, which is the normal case in
    /// a shipping build. Set before starting the first screen to opt out.
    /// </summary>
    public bool IsGlueHotReloadEnabled { get; set; } = true;

    /// <summary>
    /// Re-reads <see cref="GlueProjectFile"/> from the build output, replacing <see cref="GlueProject"/>.
    /// </summary>
    /// <remarks>
    /// The screens and entities built from the old project are untouched — they hold the previous
    /// <c>ScreenSave</c>s. Restart the screen against the new project to see the change; that is
    /// what <see cref="Glue.GlueScreen"/>'s hot-reload watcher does.
    /// </remarks>
    /// <returns><c>false</c> when no Glue project was configured.</returns>
    public bool ReloadGlueProject()
    {
        if (GlueProjectFile is not string file) return false;
        LoadGlueProject(file);
        return true;
    }

    /// <summary>
    /// Reads the Glue project so its Gum project is known before Gum initializes. A project that
    /// fails to load leaves <see cref="GlueProject"/> holding the diagnostics that say why.
    /// </summary>
    internal void LoadGlueProject(string glueProjectFile)
    {
        GlueProjectFile = glueProjectFile;

        // Everything a Glue project references lives beside its .gluj - the editor keeps the project
        // and its content in one self-contained folder - so this is simply that file's directory.
        //
        // Stays relative rather than rooted at OutputContentRoot: GlueContentSource resolves through
        // TitleContainer, which rejects a rooted path.
        string projectDirectory = Path.GetDirectoryName(glueProjectFile) ?? string.Empty;

        // The device is what lets referenced .tmx files load at all — without it the content source
        // skips every tile map and says so only in a diagnostic nobody reads. Null before Initialize
        // has a game, which is the headless case the source already handles.
        GlueProject = Glue.GlueProject.Load(
            glueProjectFile,
            new Glue.GlueContentSource(Content, projectDirectory, _game?.GraphicsDevice, OutputContentRoot),
            OutputRootedLoadOptions(),
            GlueEntities);
    }

    /// <summary>
    /// <see cref="Glue.GlueLoadResult.GumProjectFile"/> rebased onto <paramref name="project"/>'s
    /// content root and re-expressed relative to <paramref name="contentRootDirectory"/>, or null
    /// when it names none.
    /// </summary>
    /// <remarks>
    /// <c>GumProjectFile</c> is authored the same as every other <c>ReferencedFileSave.Name</c> —
    /// relative to the <c>.gluj</c>'s own folder — so it first needs the same rebasing
    /// <see cref="Glue.GlueContentSource"/> already does for every other reference, giving a path
    /// relative to the executable folder (what <c>TitleContainer</c> resolves against).
    /// <para>
    /// Gum resolves the project path it's handed differently: against <c>Game.Content.RootDirectory</c>
    /// (<paramref name="contentRootDirectory"/>, normally <c>"Content"</c>), the same as any
    /// <c>ContentManager.Load</c> call, and it adds that prefix itself. So the executable-relative path
    /// has that same prefix stripped back off before being handed over — leaving it in would have Gum
    /// double it and look one <c>Content/</c> folder too deep. A Glue project that does not live under
    /// the game's <c>Content</c> folder at all falls outside what Gum's single content root can resolve
    /// — this returns the executable-relative path unchanged in that case, best-effort.
    /// </para>
    /// </remarks>
    internal static string? ResolveGlueGumProjectFile(Glue.GlueProject? project, string contentRootDirectory)
    {
        if (project?.Result.GumProjectFile is not string relative)
            return null;

        string? glueProjectDirectory = project.Content?.ContentRoot;
        if (string.IsNullOrEmpty(glueProjectDirectory))
            return relative;

        string combined = Path.Combine(glueProjectDirectory, relative).Replace('\\', '/');

        string prefix = contentRootDirectory.Replace('\\', '/').Trim('/');
        if (prefix.Length == 0)
            return combined;

        string prefixWithSlash = prefix + "/";
        return combined.StartsWith(prefixWithSlash, StringComparison.OrdinalIgnoreCase)
            ? combined.Substring(prefixWithSlash.Length)
            : combined;
    }

    /// <summary>
    /// Selects the KernSmith rasterizer backend for in-memory font generation. Browser-wasm needs
    /// <see cref="RasterizerBackend.StbTrueType"/> passed explicitly — it is the only pure-managed
    /// backend, since <c>KernSmithFontCreator</c>'s default (FreeType) is native code that cannot
    /// run in a browser. Extracted as a pure function so the selection logic is testable without a
    /// real <c>GraphicsDevice</c> or browser environment.
    /// </summary>
    /// <summary>
    /// Whether Gum should bleed neighbor color into transparent texels as it loads textures. That only
    /// prevents dark fringes under Linear filtering; under Point it changes nothing and costs a full
    /// GetData/SetData per texture (about 3 s for Solitaire's sprite sheet in the browser's interpreter).
    /// Mirrors Gum's own rule that the project filter string <c>"Linear"</c> means linear filtering.
    /// </summary>
    internal static bool ShouldBleedTransparentTextureEdges(string? projectTextureFilter) =>
        string.Equals(projectTextureFilter, "Linear", StringComparison.OrdinalIgnoreCase);

    internal static RasterizerBackend? ResolveFontRasterizerBackend(bool isBrowser) =>
        isBrowser ? RasterizerBackend.StbTrueType : null;

    /// <summary>
    /// True when the engine runs inside a browser: no real filesystem, and the page's canvas owns the
    /// back-buffer size. Every platform decision keys off this, never off which graphics backend the
    /// engine was compiled against. Settable so tests can exercise the browser branch.
    /// </summary>
    internal bool IsBrowserHost { get; set; } = OperatingSystem.IsBrowser();

    /// <summary>
    /// Gum can hand the content hook paths with one or more leading separators (<c>"/Content/..."</c>,
    /// <c>"//Content/..."</c>); <c>TitleContainer.OpenStream</c> rejects those as rooted.
    /// </summary>
    internal static string ToTitleContainerPath(string path) => path.TrimStart('/', '\\');

    /// <summary>
    /// How Gum reads files on this host, or null to keep Gum's own routing. A browser has no
    /// filesystem, so reads go through TitleContainer (HTTP on BlazorGL). Desktop reads absolute
    /// paths from disk, which TitleContainer rejects; it gets an explicit reader because a
    /// <c>.gumpkg</c> bundle sends every file it doesn't contain to the previously installed hook
    /// and throws when there is none. Android and iOS already route to TitleContainer in Gum.
    /// </summary>
    internal static Func<string, System.IO.Stream>? GumFileReader(bool isBrowserHost)
    {
        if (isBrowserHost)
            return path => Microsoft.Xna.Framework.TitleContainer.OpenStream(ToTitleContainerPath(path));
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
            return null;
        return System.IO.File.OpenRead;
    }

    /// <summary>
    /// Reads <see cref="EngineInitSettings.UseFontOversampling"/>, defaulting to <c>false</c> when no
    /// settings were given. Extracted as a pure function so the opt-in default is testable without a
    /// real <c>GraphicsDevice</c>.
    /// </summary>
    internal static bool ResolveUseFontOversampling(EngineInitSettings? settings) =>
        settings?.UseFontOversampling ?? false;

    /// <summary>
    /// Reads the <c>.gluj</c> and its element files from <see cref="OutputContentRoot"/> rather than
    /// the process working directory, which is the project folder under <c>dotnet run</c> and the
    /// output folder under a debugger — so the plain-relative read would find a different (stale)
    /// project depending on how the game was launched.
    /// </summary>
    private Glue.GlueLoadOptions OutputRootedLoadOptions()
    {
        var options = new Glue.GlueLoadOptions();
        var resolve = options.ResolveFilePath;
        string Rebase(string path) => Path.IsPathRooted(path) ? path : Path.Combine(OutputContentRoot, path);

        options.ResolveFilePath = requested =>
        {
            var rebased = Rebase(requested);
            var resolved = resolve(rebased);
            if (resolved is null) return null;
            // Hand the caller's own string back when the file was found exactly as asked for. The
            // loader treats "resolved != requested" as a case mismatch worth warning about, and the
            // rebase alone must not trip that.
            return string.Equals(resolved, rebased, StringComparison.Ordinal) ? requested : resolved;
        };
        options.ReadAllText = path => File.ReadAllText(Rebase(path));
        return options;
    }

    /// <summary>
    /// Boots a whole Glue project: loads <paramref name="glueProjectFile"/>, applies the display
    /// settings it declares, and starts its start-up screen. Call this inside <c>Game.Initialize</c>,
    /// after <c>base.Initialize()</c>.
    /// </summary>
    /// <remarks>
    /// The project names its own start-up screen, its own Gum project and its own resolution, so
    /// there is nothing else for the caller to supply — and nothing to pass back in.
    /// <para>
    /// The path must be <b>relative</b>: it resolves through <c>TitleContainer</c>, which throws on a
    /// rooted path, so an absolute one loads the project and then fails every asset it references.
    /// </para>
    /// <para>
    /// Use <see cref="Initialize{TScreen}"/> instead to load a Glue project but boot a screen of
    /// your own, or to pass a <c>configure</c> callback.
    /// </para>
    /// </remarks>
    /// <param name="game">The MonoGame <c>Game</c> hosting the engine.</param>
    /// <param name="glueProjectFile">Relative path to the <c>.gluj</c> Glue project file.</param>
    public void Initialize(Game game, string glueProjectFile) =>
        Initialize<Glue.GlueScreen>(
            game, new EngineInitSettings { GlueProjectFile = glueProjectFile });

    /// <summary>
    /// Initializes the engine, sizes the window for <typeparamref name="TScreen"/>, and starts it —
    /// the whole boot. Call this inside <c>Game.Initialize</c>, after <c>base.Initialize()</c>.
    /// </summary>
    /// <remarks>
    /// A Glue project named by <paramref name="settings"/> is loaded before the screen starts, so
    /// <paramref name="configure"/> can read <see cref="GlueProject"/>.
    /// <para>
    /// Does not modify <c>Game.IsMouseVisible</c>. Set <c>IsMouseVisible = true</c> in the
    /// <c>Game1</c> constructor before calling this if the game uses mouse or cursor input —
    /// MonoGame defaults the property to <c>false</c>.
    /// </para>
    /// </remarks>
    /// <typeparam name="TScreen">The screen to start; also determines the window settings applied.</typeparam>
    /// <param name="game">The MonoGame <c>Game</c> hosting the engine.</param>
    /// <param name="settings">Optional engine settings; <c>null</c> uses the defaults.</param>
    /// <param name="configure">Optional callback run on the screen instance before its <c>CustomInitialize</c>.</param>
    public void Initialize<TScreen>(
        Game game, EngineInitSettings? settings = null, Action<TScreen>? configure = null)
        where TScreen : Screen, new()
    {
        Initialize(game, settings);

        // A Glue project declares the resolution, so it has to be read before the window is sized —
        // which is why sizing follows the load rather than preceding it. Nothing else applies this;
        // a game that loaded a project by hand had to call it itself.
        GlueProject?.ApplyDisplaySettings(DisplaySettings);

        // Sizing the window is Start's job — ActivateScreen applies the starting screen's window
        // settings, and does it from the real screen instance rather than a throwaway one. The
        // window is not visible until the run loop begins, after Game.Initialize, so applying it
        // there costs nothing on screen.
        Start(WithLoadedProject(configure));
    }

    /// <summary>
    /// Gives a <see cref="Glue.GlueScreen"/> the project and screen data it is about to build from,
    /// before <paramref name="configure"/> gets its say.
    /// </summary>
    /// <remarks>
    /// The engine loaded the project and knows which screen the project starts on, so requiring the
    /// caller to hand both back was pure ceremony — and a hazard, since a hot reload replaces the
    /// caller's callback and would drop wiring that lived only there. Assigned only when unset, so
    /// a <paramref name="configure"/> that boots a different Glue screen still wins.
    /// </remarks>
    private Action<TScreen>? WithLoadedProject<TScreen>(Action<TScreen>? configure)
        where TScreen : Screen, new()
    {
        if (GlueProject is null)
            return configure;

        return screen =>
        {
            if (screen is Glue.GlueScreen glueScreen)
            {
                glueScreen.Project ??= GlueProject;
                glueScreen.Save ??= GlueProject.StartUpScreen;
            }

            configure?.Invoke(screen);
        };
    }

    /// <summary>
    /// Initializes the engine without starting a screen. Prefer <see cref="Initialize{TScreen}"/>,
    /// which also sizes the window and starts the first screen; this overload is for a caller that
    /// decides its start screen after initialization.
    /// </summary>
    /// <remarks>
    /// Does not modify <c>Game.IsMouseVisible</c>. Set <c>IsMouseVisible = true</c> in the
    /// <c>Game1</c> constructor before calling this if the game uses mouse or cursor input —
    /// MonoGame defaults the property to <c>false</c>.
    /// </remarks>
    /// <param name="game">The MonoGame <c>Game</c> hosting the engine.</param>
    /// <param name="settings">Optional engine settings; <c>null</c> uses the defaults.</param>
    public void Initialize(Game game, EngineInitSettings? settings = null)
    {
        // Before the first BeginPhase below: settings is the only place profiling can be turned on
        // early enough to see the phases this method opens.
        if (settings?.ProfileStartup == true)
            StartupTiming.IsEnabled = true;

        ConfigureStorage(settings);

        StartupTiming.BeginPhase("Engine.Initialize");
        StartupTiming.BeginPhase("Graphics and content setup");

        _game = game;
        _graphicsManager = game.Services.GetService(typeof(IGraphicsDeviceManager)) as GraphicsDeviceManager;
        _spriteBatch = new SpriteBatch(game.GraphicsDevice);
        _whitePixel = new Texture2D(game.GraphicsDevice, 1, 1);
        _whitePixel.SetData(new[] { Color.White });
        SynchronizationContext.SetSynchronizationContext(_syncContext);
        Content.Initialize(new UnloadableContentManager(game.Services, game.Content.RootDirectory), game.GraphicsDevice);
        StartupTiming.BeginPhase("Shape batch init");
        ShapesBatch.Instance.Initialize(game.GraphicsDevice);
        StartupTiming.EndPhase();
        // The browser can't warp the mouse (it needs pointer lock), so relative mode stays off there.
        if (!OperatingSystem.IsBrowser())
            Input.InternalCursor.Window = new Input.GameCursorWindow(game);

        var bounds = game.Window.ClientBounds;
        ApplyCameraSettings(Camera, bounds.Width, bounds.Height);
        // Screen.Cameras is typed IList<Camera> for game-code mutation; this cast is safe because the
        // backing instance is Collection<Camera>, which implements both IList<T> and IReadOnlyList<T>.
        // If Screen.Cameras' backing type ever changes, this cast must be revisited.
        Input.SetCameras((IReadOnlyList<Rendering.Camera>)CurrentScreen.Cameras);

        game.Window.ClientSizeChanged += HandleClientSizeChanged;
        game.Activated += HandleGameActivated;
        game.Deactivated += HandleGameDeactivated;

        StartupTiming.EndPhase();

        // Installed before Gum loads so a .gumpkg bundle, which takes over this hook and hands it
        // its misses, can still read loose files. Compose with any pre-existing host hook so we
        // don't clobber a game that has set up its own asset bundling.
        if (ToolsUtilities.FileManager.CustomGetStreamFromFile == null)
        {
            ToolsUtilities.FileManager.CustomGetStreamFromFile = GumFileReader(IsBrowserHost);
        }

        // A Glue project names its own Gum project, but only after it has been read — and Gum will
        // not work with a project it did not load itself (assigning ObjectFinder.GumProjectSave
        // leaves the runtime half-configured and throws deep inside UnitConverter). So the Glue
        // project is read here, before Gum initializes, purely to learn that path.
        if (settings?.GlueProjectFile is string glueProjectFile)
        {
            StartupTiming.BeginPhase("Glue project load");
            LoadGlueProject(glueProjectFile);
            StartupTiming.EndPhase();
        }

        // KernSmith generates BitmapFonts in memory for any (family, size, style)
        // combination — TextRuntime / DrawString resolve fonts without requiring
        // pre-baked .fnt files in Content/FontCache/. Slots into Gum's font lookup
        // cascade as IInMemoryFontCreator.
        //
        // Must run BEFORE _gum.Initialize below: TextRuntime's constructor eagerly resolves
        // Font/FontSize, so any TextRuntime Gum constructs while loading the project needs
        // InMemoryFontCreator already registered, or it falls through to the on-disk FontCache
        // lookup and fails (issue #1000 follow-up).
        // Before the font creator is registered and before Gum loads anything: Gum only premultiplies
        // textures and font atlases created after this is set.
        global::RenderingLibrary.Graphics.Renderer.UsePremultipliedAlpha = settings?.UsePremultipliedGumAlpha ?? true;

        StartupTiming.BeginPhase("Font rasterizer setup");
        var fontRasterizerBackend = ResolveFontRasterizerBackend(IsBrowserHost);
        if (fontRasterizerBackend == RasterizerBackend.StbTrueType)
        {
            // StbTrueType's reflection-based backend auto-discovery is trimmed away under
            // wasm/AOT publish, so it must be warmed up explicitly before first use, or font
            // generation fails silently with "backend is not registered" (see Gum's
            // gum-kernsmith-integrations skill, "Rasterizer backend gotcha (wasm/AOT)").
            RuntimeHelpers.RunClassConstructor(typeof(StbTrueTypeRasterizer).TypeHandle);
        }
        CustomSetPropertyOnRenderable.InMemoryFontCreator =
            new KernSmithFontCreator(game.GraphicsDevice, fontRasterizerBackend);
        // Rebuilds each visible TextRuntime's font at its zoomed size instead of stretching the
        // baked bitmap, fixing blur under Camera.Zoom and window resize (issue #1000). Opt-in via
        // EngineInitSettings.UseFontOversampling (default false, matching Gum's own default) rather
        // than unconditional: it's a project-wide call the game should make (pixel-art games want
        // blocky text), and turning it on for a Font left at Gum's "Arial" default requires KernSmith
        // to resolve a system font, which fails on BlazorGL/WASM.
        TextRuntime.UseFontOversampling = ResolveUseFontOversampling(settings);
        StartupTiming.EndPhase();

        if ((settings?.GumProjectFile ?? ResolveGlueGumProjectFile(GlueProject, game.Content.RootDirectory))
            is string gumProjectFile)
        {
            // Covers Gum's runtime-type registration as well as the file read: the generated
            // RegisterRuntimeType module initializers fire while the project loads, so there is no
            // engine-side seam between the two.
            StartupTiming.BeginPhase("Gum project load");
            _gum.Initialize(game, gumProjectFile);
#pragma warning disable CS0618 // Gum marks this as obsolete, but it's just because it's still experimental. It's okay.
            _gum.LoadAnimations();
#pragma warning restore CS0618 // Type or member is obsolete
            // After the project is loaded (its filter is known) and before any screen texture loads.
            // A game that switches to Linear filtering in code can set this back to true before Start.
            // Gum ignores it while UsePremultipliedAlpha is on; it only matters for the straight-alpha opt-out.
            global::RenderingLibrary.Graphics.Renderer.BleedTransparentTextureEdgesOnLoad =
                ShouldBleedTransparentTextureEdges(global::Gum.Managers.ObjectFinder.Self.GumProjectSave?.TextureFilter);
            StartupTiming.EndPhase();
        }
        else
        {
            StartupTiming.BeginPhase("Gum default visuals init");
            _gum.Initialize(game, DefaultVisualsVersion.V3);
            StartupTiming.EndPhase();
        }

        // Web only: KNI's polled mouse keeps just the latest state, so a press and release between
        // two frames would never reach the cursor. Gum already listens for the browser's events.
        var cursor = Input.InternalCursor;
        _browserButtonHandler = change => cursor.RecordBrowserButtonChange(
            change.Buttons, change.IsDown, change.X, change.Y, change.PointerType);
        global::Gum.Input.BrowserInputEvents.Default.MouseButtonChanged += _browserButtonHandler;

        if (settings is not null)
            ValidateConfiguredGumFontFiles(settings);

        StartupTiming.BeginPhase("Gum render batch init");
        GumRenderBatch.Instance.Initialize(settings?.GumDrawOrder ?? GumDrawOrder.GroupedByBatch);
        GumRenderBatch.ScreenSpaceInstance.Initialize(settings?.GumDrawOrder ?? GumDrawOrder.GroupedByBatch);
        // Guarded because ShapeRenderer is a Gum-side singleton that throws on a second Initialize,
        // and GumService.Uninitialize does not reset it — so without this, no engine can ever be
        // initialized after another has shut down. Correct while one graphics device serves the
        // process, which is every game and every test that reuses its Game. Two live devices would
        // leave this bound to the first; the fix for that belongs in Gum's UninitializePlatform,
        // which already resets its sibling renderers.
        if (!ShapeRenderer.Self.IsInitialized)
            ShapeRenderer.Self.Initialize(game.GraphicsDevice, game.Content);
        StartupTiming.EndPhase();

        // Route Gum Forms popups (ComboBox dropdowns, MenuItem submenus) opened by a control on a
        // camera to that camera's per-camera PopupRoot/ModalRoot, so they draw in that camera's pass
        // at its zoom/viewport; controls under non-camera roots fall back to Gum's global pair. The
        // lambda reads CurrentScreen / _gum.PopupRoot at invocation time (when a popup opens).
        //
        // Deliberate, documented exception to CLAUDE.md's "No static state" rule: Gum's static
        // ShowPopupListBox consults this static delegate with no way to pass a Camera/Screen, so
        // there is no instance-scoped seam. Kept narrow — it only reads the current screen's cameras
        // and the engine's global popup roots.
        GraphicalUiElement.ResolvePopupRoots = openingControl =>
            ResolvePopupRootsFor(
                openingControl,
                (IReadOnlyList<Rendering.Camera>)CurrentScreen.Cameras,
                _gum.PopupRoot,
                _gum.ModalRoot);

        StartupTiming.EndPhase();

        System.Diagnostics.Debug.WriteLine("FlatRedBall2 initialized.");
    }

    /// <summary>
    /// Resolves which popup/modal root pair a Forms popup opened by <paramref name="openingControl"/>
    /// should use: the pair of the camera whose <see cref="Rendering.Camera.UiRoot"/>/<see cref="Rendering.Camera.PopupRoot"/>/<see cref="Rendering.Camera.ModalRoot"/>
    /// is the control's topmost ancestor, else the (<paramref name="globalPopup"/>, <paramref name="globalModal"/>)
    /// fallback when the control lives under a non-camera root (screen overlay, entity visuals). Wired into
    /// <see cref="GraphicalUiElement.ResolvePopupRoots"/> at <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/> so Gum routes ComboBox/
    /// MenuItem popups to the opening camera's per-camera roots — drawn in that camera's pass at its zoom.
    /// </summary>
    internal static (InteractiveGue popup, InteractiveGue modal) ResolvePopupRootsFor(
        GraphicalUiElement openingControl,
        IReadOnlyList<Rendering.Camera> cameras,
        InteractiveGue globalPopup,
        InteractiveGue globalModal)
    {
        var top = openingControl;
        while (top.EffectiveParentGue != null)
            top = top.EffectiveParentGue;

        for (int i = 0; i < cameras.Count; i++)
        {
            var camera = cameras[i];
            if (ReferenceEquals(top, camera.UiRoot) ||
                ReferenceEquals(top, camera.PopupRoot) ||
                ReferenceEquals(top, camera.ModalRoot))
            {
                return (camera.PopupRoot, camera.ModalRoot);
            }
        }
        return (globalPopup, globalModal);
    }

    internal static IReadOnlyList<string> ResolveGumFontValidationPaths(EngineInitSettings settings)
    {
        if (settings.GumFontFilesToValidate.Count == 0)
            return Array.Empty<string>();

        var gumProjectDirectory = GetGumProjectDirectory(settings.GumProjectFile);
        var resolved = new List<string>(settings.GumFontFilesToValidate.Count);

        foreach (var configuredPath in settings.GumFontFilesToValidate)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
                continue;

            var path = NormalizePathSeparators(configuredPath);
            if (!IsAbsoluteContentPath(path) && !string.IsNullOrWhiteSpace(gumProjectDirectory))
                path = CombineForwardSlashPaths(gumProjectDirectory!, path);

            resolved.Add(path);
        }

        return resolved;
    }

    internal static void ValidateConfiguredGumFontFiles(
        EngineInitSettings settings,
        Func<string, bool>? fileExists = null,
        Action<string>? warn = null)
    {
        var resolvedPaths = ResolveGumFontValidationPaths(settings);
        if (resolvedPaths.Count == 0)
            return;

        fileExists ??= ContentFileExists;
        warn ??= static message => System.Diagnostics.Debug.WriteLine(message);

        var missingPaths = resolvedPaths.Where(path => !fileExists(path)).ToArray();
        if (missingPaths.Length == 0)
            return;

        var message = $"Configured Gum font file(s) were not found: {string.Join(", ", missingPaths)}.";
        if (settings.MissingGumFontFileBehavior == MissingGumFontFileBehavior.Throw)
            throw new InvalidOperationException(message);

        warn(message);
    }

    private static string CombineForwardSlashPaths(string left, string right)
    {
        if (string.IsNullOrEmpty(left))
            return NormalizePathSeparators(right);

        var normalizedLeft = NormalizePathSeparators(left).TrimEnd('/');
        var normalizedRight = NormalizePathSeparators(right).TrimStart('/');
        return $"{normalizedLeft}/{normalizedRight}";
    }

    private static bool ContentFileExists(string relativePath)
    {
        var path = relativePath.TrimStart('/', '\\');
        try
        {
            using var _ = Microsoft.Xna.Framework.TitleContainer.OpenStream(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string? GetGumProjectDirectory(string? gumProjectFile)
    {
        if (string.IsNullOrWhiteSpace(gumProjectFile))
            return null;

        var normalized = NormalizePathSeparators(gumProjectFile).Trim();
        var slashIndex = normalized.LastIndexOf('/');
        if (slashIndex < 0)
            return null;

        return normalized.Substring(0, slashIndex);
    }

    private static string NormalizePathSeparators(string path)
        => path.Replace('\\', '/');

    internal static bool IsAbsoluteContentPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var normalized = NormalizePathSeparators(path.Trim());
        if (Path.IsPathRooted(normalized))
            return true;

        // Path.IsPathRooted("C:/...") is false on Unix, but these are still explicit absolute
        // Windows paths that should not be rewritten as Gum-project-relative content.
        return normalized.Length >= 3
            && char.IsLetter(normalized[0])
            && normalized[1] == ':'
            && normalized[2] == '/';
    }

    // Screen management
    /// <summary>
    /// The screen currently being updated and drawn. Replaced by <see cref="Start{T}"/> /
    /// <c>RequestScreenChange</c> at the next frame boundary — never mid-frame.
    /// </summary>
    public Screen CurrentScreen { get; private set; } = new Screen();

    /// <summary>
    /// Starts <typeparamref name="T"/> as the first screen. A game boots through
    /// <see cref="Initialize{TScreen}"/> instead, which does this and the engine initialization
    /// together; this overload is for a caller with no <c>Game</c> — a headless test — or one that
    /// boots into something other than the screen it prepared the window for.
    /// </summary>
    /// <remarks>Mid-game transitions go through <c>Screen.MoveToScreen&lt;T&gt;</c>, not this.</remarks>
    /// <param name="configure">
    /// Optional callback invoked on the new screen instance before <see cref="Screen.CustomInitialize"/> runs.
    /// Use this to set public properties that <c>CustomInitialize</c> depends on.
    /// <para>
    /// <b>Avoid closing over mutable locals here.</b> The engine retains this callback to replay it
    /// on <see cref="Screen.RestartScreen()"/>; mutating a captured local after this call changes what
    /// restart sees. Pass values directly rather than via captured locals.
    /// </para>
    /// </param>
    public void Start<T>(Action<T>? configure = null) where T : Screen, new()
    {
        var screen = new T();
        _lastScreenType = typeof(T);
        _lastScreenConfigure = configure == null ? null : s => configure((T)s);
        _lastScreenConfigure?.Invoke(screen);
        ActivateScreen(screen, applyWindowSettings: true);
    }

    internal void RequestScreenChange<T>(Action<T>? configure = null) where T : Screen, new()
    {
        _pendingScreenChange = () =>
        {
            TeardownCurrentScreen();

            var screen = new T();
            _lastScreenType = typeof(T);
            _lastScreenConfigure = configure == null ? null : s => configure((T)s);
            _lastScreenConfigure?.Invoke(screen);
            ActivateScreen(screen, applyWindowSettings: false);
        };
    }

    internal void RequestScreenRestart(Action<Screen>? newConfigure, RestartMode mode)
    {
        _pendingScreenChange = () =>
        {
            HotReloadState? state = null;
            if (mode == RestartMode.HotReload)
            {
                state = new HotReloadState();
                CurrentScreen.SaveHotReloadState(state);
            }

            TeardownCurrentScreen();

            // If a new configure was supplied, it REPLACES the retained one — both for this
            // restart and for any future restart that doesn't supply its own. There is one
            // configure slot on the engine; whoever set it last wins.
            if (newConfigure != null)
                _lastScreenConfigure = newConfigure;

            var screen = (Screen)Activator.CreateInstance(_lastScreenType!)!;
            _lastScreenConfigure?.Invoke(screen);
            ActivateScreen(screen, applyWindowSettings: false);

            if (state != null)
                screen.RestoreHotReloadState(state);
        };
    }

    private void TeardownCurrentScreen()
    {
        CurrentScreen.DisposeContentDirectoryWatchers();
        CurrentScreen.CustomDestroy();
        CurrentScreen.InvokeDestroyed();
        CurrentScreen._tweens.Clear();
        CurrentScreen.ContentLoader.UnloadAll();

        // Cancel all async work that was started on the old screen.
        // ClearTasks cancels pending delay/predicate tasks (triggering TaskCanceledException
        // in any awaiting code); Clear discards stale continuations from the sync context queue.
        CurrentScreen._cts.Cancel();
        Time.ClearTasks();
        _syncContext.Clear();
    }

    private void ActivateScreen(Screen screen, bool applyWindowSettings)
    {
        StartupTiming.BeginPhase("Screen load");

        // A button/key held across this transition belongs to whichever screen was active when
        // it was pressed — its eventual release must not be misread as input for the new screen.
        Input.SuppressHeldReleases();

        foreach (var factory in _factories.Values)
            factory.DestroyAll();
        _factories.Clear();

        // A Glue project plays the factories' role for the entities it loads, so it is released in
        // the same step. The outgoing screen's project is included because a screen can hold one
        // that was never assigned to GlueProject (e.g. replaced by a reload).
        var outgoingProject = (CurrentScreen as Glue.GlueScreen)?.Project;
        GlueProject?.ReleaseInstances();
        if (!ReferenceEquals(outgoingProject, GlueProject))
            outgoingProject?.ReleaseInstances();

        // Clear any Gum elements left over from the previous screen.
        // This covers controls added via AddToRoot() as well as screen-specific GumRenderables,
        // which are abandoned with the old Screen object.
        _gum.Root.Children.Clear();
        // PopupRoot/ModalRoot (ComboBox dropdowns, MenuItem submenus, ListBox popups) are global
        // Gum Forms roots, not owned by any Screen — clear them too so a popup left open when the
        // screen changed doesn't bleed into the new screen. Null before FormsUtilities.Initialize
        // has run (see the _game != null wiring below).
        _gum.PopupRoot?.Children.Clear();
        _gum.ModalRoot?.Children.Clear();

        // Unify this screen's OverlayRoot with Gum's own Root so element.AddToRoot() and
        // screen.AddOverlay() target the same container — and AddToRoot content actually draws (the
        // OverlayRoot is registered as a drawn overlay blob after CustomInitialize below). Per-screen:
        // each screen's OverlayRoot becomes the Root for its lifetime, reassigned on every transition
        // (safe per Gum's reassignable Root, vchelaru/Gum#3584). The Clear above ran against the
        // outgoing screen's root; from here on Root is the incoming screen's.
        _gum.Root = (InteractiveGue)screen.OverlayRoot;

        // Apply the screen's preferred display settings. Camera properties always apply;
        // window properties (size, resizing) only apply on Start to avoid mid-game window pops.
        var pref = screen.PreferredDisplaySettings;
        if (pref != null)
            ApplyCameraSettingsFrom(pref);

        if (applyWindowSettings)
            ApplyWindowSettings(pref ?? DisplaySettings);

        screen.Engine = this;
        if (_game != null)
        {
            // Each screen gets its own ContentLoader so UnloadAll() only disposes that screen's
            // assets without touching engine-level content (e.g., the Apos.Shapes shader effect).
            screen.ContentLoader.Initialize(new UnloadableContentManager(_game.Services, _game.Content.RootDirectory), _game.GraphicsDevice);

            var bounds = _game.Window.ClientBounds;
            for (int i = 0; i < screen.Cameras.Count; i++)
                ApplyCameraSettings(screen.Cameras[i], bounds.Width, bounds.Height);
        }
        // See cast note in Initialize: Screen.Cameras' backing Collection<Camera> implements IReadOnlyList<T>.
        Input.SetCameras((IReadOnlyList<Rendering.Camera>)screen.Cameras);
        Time.ResetScreen();

        // Attach SystemManagers to the screen's Gum roots BEFORE CustomInitialize runs, so controls
        // parented there see EffectiveManagers != null at parent-time — Gum's FrameworkElement.Loaded
        // only fires when the parent chain already has managers when the control is added
        // (HandleParentChanged); attaching afterward would miss it. Gated on Default (rather than
        // _game) because the attach is meaningful exactly when managers exist: Default is set by
        // _gum.Initialize before any screen activates. This also keeps the ordering unit-testable
        // without a GraphicsDevice (a test can stand in a bare SystemManagers.Default).
        if (RenderingLibrary.SystemManagers.Default != null)
            screen.AttachManagers(RenderingLibrary.SystemManagers.Default);

        CurrentScreen = screen;
        screen.CustomInitialize();
        screen.InvokeInitialized();

        if (_game != null)
        {
            // Register the unified OverlayRoot (== _gum.Root) as one drawn overlay blob so everything
            // added via AddOverlay OR element.AddToRoot() renders (AddToRoot content previously
            // received input but never drew). Registered first so it draws under the popups below.
            screen.AddOverlayRoot(screen.OverlayRoot);

            // Register each camera's per-camera popup/modal roots so popups routed to them (via
            // GraphicalUiElement.ResolvePopupRoots) draw in that camera's pass, on top of the HUD
            // CustomInitialize just added.
            for (int i = 0; i < screen.Cameras.Count; i++)
                screen.RegisterCameraPopupRoots(screen.Cameras[i]);

            // Global PopupRoot/ModalRoot cover controls under non-camera roots (overlay / entity
            // visuals), which fall back to Gum's global pair. Wired in last so they draw on top of
            // any overlay visuals CustomInitialize just added — draw order follows GumRenderables
            // insertion order (see Screen.DrawOverlay). ModalRoot after PopupRoot so a modal blocks
            // (draws over) an open popup, matching Gum's own "modal is always topmost" intent.
            screen.AddOverlayRoot(_gum.PopupRoot!);
            screen.AddOverlayRoot(_gum.ModalRoot!);
        }

        // Snap every CameraControllingEntity to its target now that CustomInitialize has
        // wired up Targets. Without this, frame 1's lazy-spawn tick runs against the camera's
        // default (0, 0) — Screen.Update calls lazy-spawn before any entity CustomActivity,
        // and CameraControllingEntity's first-frame Immediate snap lives in CustomActivity.
        // Hard-coupled to the type rather than via a virtual hook because this is the only
        // entity that needs a post-init lifecycle moment; rule of 3, generalize when a second
        // case appears.
        foreach (var entity in screen.Entities)
        {
            if (entity is Entities.CameraControllingEntity cam && cam.Targets.Count > 0)
                cam.ForceToTarget();
        }

        StartupTiming.EndPhase();
        EmitStartupReportIfFirstScreen();
    }

    // The report answers "where did startup go", so it is emitted once — a mid-game screen change
    // runs through ActivateScreen too and must not print another.
    private void EmitStartupReportIfFirstScreen()
    {
        if (_hasEmittedStartupReport || !StartupTiming.HasRecordedPhases)
            return;

        _hasEmittedStartupReport = true;
        StartupReportWriter(StartupTiming.GenerateReport());
    }

    private void ApplyCameraSettingsFrom(DisplaySettings source)
    {
        DisplaySettings.ResizeMode = source.ResizeMode;
        DisplaySettings.AspectPolicy = source.AspectPolicy;
        DisplaySettings.FixedAspectRatio = source.FixedAspectRatio;
        DisplaySettings.DominantAxis = source.DominantAxis;
        DisplaySettings.ResolutionWidth = source.ResolutionWidth;
        DisplaySettings.ResolutionHeight = source.ResolutionHeight;
        DisplaySettings.LetterboxColor = source.LetterboxColor;
        DisplaySettings.WindowMode = source.WindowMode;
        DisplaySettings.TextureFilterMode = source.TextureFilterMode;
    }

    /// <summary>
    /// Applies window settings immediately at runtime. Safe to call at any time — not just at startup.
    /// <para>
    /// To toggle fullscreen: pass <see cref="DisplaySettings"/> with <see cref="DisplaySettings.WindowMode"/>
    /// set to <see cref="Rendering.WindowMode.FullscreenBorderless"/> or <see cref="Rendering.WindowMode.Windowed"/>.
    /// </para>
    /// <para>
    /// To apply windowed-only changes (size, resizing) without touching fullscreen state, pass
    /// <see cref="Rendering.WindowMode.Windowed"/> with the desired <see cref="DisplaySettings.PreferredWindowWidth"/>
    /// and <see cref="DisplaySettings.PreferredWindowHeight"/>.
    /// </para>
    /// </summary>
    public void ApplyWindowSettings(DisplaySettings source)
    {
        if (IsBrowserHost)
        {
            // The canvas DOM owns the back-buffer size; touching PreferredBackBufferWidth/Height
            // would fight the canvas. OS window position is meaningless.
            // We still propagate AllowUserResizing in case the host honors it.
            if (_game != null)
                _game.Window.AllowUserResizing = source.AllowUserResizing;
            ApplyBrowserFullscreen(source.WindowMode);
            DisplaySettings.WindowMode = source.WindowMode;
            return;
        }

        if (_graphicsManager == null) return;

        if (source.WindowMode == Rendering.WindowMode.FullscreenBorderless)
        {
            _graphicsManager.HardwareModeSwitch = false;
            var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            _graphicsManager.PreferredBackBufferWidth  = mode.Width;
            _graphicsManager.PreferredBackBufferHeight = mode.Height;
            _graphicsManager.IsFullScreen = true;
            _graphicsManager.ApplyChanges();
        }
        else
        {
            _graphicsManager.IsFullScreen = false;

            if (source.PreferredWindowWidth.HasValue)
            {
                _graphicsManager.PreferredBackBufferWidth  = source.PreferredWindowWidth.Value;
                _graphicsManager.PreferredBackBufferHeight = source.PreferredWindowHeight!.Value;
            }
            else
            {
                // No explicit size requested — restore to the design resolution so the window
                // doesn't remain at the native fullscreen back-buffer size (which would overflow
                // onto other monitors or appear borderless at full screen size).
                _graphicsManager.PreferredBackBufferWidth  = DisplaySettings.ResolutionWidth;
                _graphicsManager.PreferredBackBufferHeight = DisplaySettings.ResolutionHeight;
            }

            _graphicsManager.ApplyChanges();

            if (_game != null)
            {
                _game.Window.AllowUserResizing = source.AllowUserResizing;
            }
        }

        DisplaySettings.WindowMode = source.WindowMode;
    }

    private void ApplyBrowserFullscreen(Rendering.WindowMode mode)
    {
        var api = BrowserFullscreen;
        if (api == null || !api.IsEnabled) return;
        bool wantFullscreen = mode == Rendering.WindowMode.FullscreenBorderless;
        if (wantFullscreen && !api.IsActive) api.Request();
        else if (!wantFullscreen && api.IsActive) api.Exit();
    }

    // The player can leave browser fullscreen on their own (Esc, system back gesture), so the
    // browser is the source of truth for WindowMode on the web.
    private void SyncBrowserWindowMode()
    {
        var api = BrowserFullscreen;
        if (!IsBrowserHost || api == null || !api.IsEnabled) return;
        if (DisplaySettings.WindowMode == Rendering.WindowMode.FullscreenBorderless && !api.IsActive)
            DisplaySettings.WindowMode = Rendering.WindowMode.Windowed;
        else if (DisplaySettings.WindowMode == Rendering.WindowMode.Windowed && api.IsActive)
            DisplaySettings.WindowMode = Rendering.WindowMode.FullscreenBorderless;
    }

    // Polled every frame rather than on resize events: KNI's own window-resize handler rewrites
    // canvas.width to window.innerWidth (CSS pixels), and devicePixelRatio changes (browser zoom,
    // moving between monitors) raise no resize event at all. Both are corrected here next frame.
    private void SyncBrowserCanvas()
    {
        var api = BrowserCanvas;
        if (!IsBrowserHost || api == null) return;
        int cssWidth = api.CssWidth;
        int cssHeight = api.CssHeight;
        // A hidden or not-yet-laid-out canvas reports 0; keep the last good size.
        if (cssWidth <= 0 || cssHeight <= 0) return;

        double ratio = api.DevicePixelRatio > 0 ? api.DevicePixelRatio : 1;
        int width = System.Math.Max(1, (int)System.Math.Round(cssWidth * ratio, MidpointRounding.AwayFromZero));
        int height = System.Math.Max(1, (int)System.Math.Round(cssHeight * ratio, MidpointRounding.AwayFromZero));
        if (api.BufferWidth != width || api.BufferHeight != height)
            api.SetBufferSize(width, height);

        var scale = new System.Numerics.Vector2(width / (float)cssWidth, height / (float)cssHeight);
        Input.InternalCursor.PointerScale = scale;
        // Gum Forms reads the pointer itself, also in CSS pixels. Automation swaps in its own
        // cursor, which already works in buffer pixels, so only Gum's hardware cursor is scaled.
        if (global::Gum.Forms.FormsUtilities.Cursor is global::Gum.Input.Cursor gumCursor)
            gumCursor.TransformMatrix = Matrix.CreateScale(scale.X, scale.Y, 1f);

        if (_graphicsManager == null) return;
        var pp = _graphicsManager.GraphicsDevice.PresentationParameters;
        if (pp.BackBufferWidth == width && pp.BackBufferHeight == height) return;
        _graphicsManager.PreferredBackBufferWidth = width;
        _graphicsManager.PreferredBackBufferHeight = height;
        _graphicsManager.ApplyChanges();
        for (int i = 0; i < CurrentScreen.Cameras.Count; i++)
            UpdateCameraViewportAndExtents(CurrentScreen.Cameras[i], width, height);
    }

    // Factory registry — populated automatically when a Factory<T> is constructed
    private readonly Dictionary<Type, IFactory> _factories = new();

    /// <summary>Registers a factory so entities can retrieve it via <see cref="GetFactory{T}"/>.</summary>
    /// <remarks>Called automatically by <see cref="Factory{T}"/>; you should not need to call this directly.</remarks>
    public void RegisterFactory<T>(Factory<T> factory) where T : Entity, new()
        => _factories[typeof(T)] = factory;

    /// <summary>Returns the factory registered for <typeparamref name="T"/>.</summary>
    /// <exception cref="InvalidOperationException">Thrown when no factory for <typeparamref name="T"/> has been created yet.</exception>
    public Factory<T> GetFactory<T>() where T : Entity, new()
    {
        if (_factories.TryGetValue(typeof(T), out var factory))
            return (Factory<T>)factory;
        throw new InvalidOperationException(
            $"No factory registered for {typeof(T).Name}. Create a Factory<{typeof(T).Name}> in CustomInitialize before calling GetFactory.");
    }

    internal IEnumerable<IFactory> EnumerateFactories() => _factories.Values;

    internal void SortPartitionedFactories()
    {
        foreach (var factory in _factories.Values)
            factory.SortForPartition();
    }

    /// <summary>
    /// The engine's default display configuration. Applied to every screen that does not declare
    /// its own <see cref="Screen.PreferredDisplaySettings"/>.
    /// Set camera properties here once at startup; they carry through every screen transition.
    /// Window properties (<see cref="DisplaySettings.PreferredWindowWidth"/> etc.) on this instance
    /// are applied by <see cref="Start{T}"/> when no per-screen override exists.
    /// </summary>
    public DisplaySettings DisplaySettings { get; } = new DisplaySettings();

    /// <summary>
    /// Configures the <see cref="GraphicsDeviceManager"/> with the starting screen's preferred window
    /// settings <em>before</em> <c>base.Initialize()</c> is called, so the window appears at the
    /// correct size (or in fullscreen) without any visible flicker on startup.
    /// Handles both <see cref="Rendering.WindowMode.Windowed"/> and
    /// <see cref="Rendering.WindowMode.FullscreenBorderless"/>.
    /// Call this from <c>Game1</c>'s constructor, passing the same screen type you will pass to
    /// <see cref="Start{T}"/>.
    /// <para>
    /// On browser hosts (KNI BlazorGL) this is a no-op — the canvas DOM (sized by your
    /// <c>index.html</c>/<c>Index.razor</c>) drives the back-buffer size automatically. Same Game1
    /// code works on both backends.
    /// </para>
    /// </summary>
    /// <example>
    /// <code>
    /// public Game1()
    /// {
    ///     _graphics = new GraphicsDeviceManager(this);
    ///     FlatRedBallService.Default.PrepareWindow&lt;MyStartScreen&gt;(_graphics);
    /// }
    /// </code>
    /// </example>
    [Obsolete("Starting a screen sizes the window for it, so this is no longer needed. Delete the " +
              "call and pass the screen type to Initialize instead; calling both is harmless, " +
              "because the starting screen's settings are applied last either way.")]
    public void PrepareWindow<T>(GraphicsDeviceManager graphics) where T : Screen, new() =>
        ApplyWindowSettings<T>(graphics);

    private void ApplyWindowSettings<T>(GraphicsDeviceManager graphics) where T : Screen, new()
    {
        // Browser host: the canvas DOM owns the back-buffer size. Setting
        // PreferredBackBufferWidth/Height here clamps the buffer before the canvas can drive it,
        // producing the cursor-coordinate offset bug that motivated the externally-managed escape
        // hatch. Skip entirely in the browser; the canvas is sized by index.html / Index.razor.
        if (IsBrowserHost) return;

        var settings = new T().PreferredDisplaySettings ?? DisplaySettings;
        if (settings.WindowMode == Rendering.WindowMode.FullscreenBorderless)
        {
            graphics.HardwareModeSwitch = false;
            var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            graphics.PreferredBackBufferWidth  = mode.Width;
            graphics.PreferredBackBufferHeight = mode.Height;
            graphics.IsFullScreen = true;
        }
        else if (settings.PreferredWindowWidth.HasValue)
        {
            graphics.PreferredBackBufferWidth  = settings.PreferredWindowWidth.Value;
            graphics.PreferredBackBufferHeight = settings.PreferredWindowHeight!.Value;
        }
    }

    private void ApplyCameraSettings(Camera camera, int windowWidth, int windowHeight)
    {
        // Reset runtime zoom to 1 at screen activation BEFORE UpdateCameraViewportAndExtents
        // sizes UiRoot, so UiRoot reflects the new screen's orthogonal extents at Zoom=1
        // rather than carrying a stale Zoom value from the previous screen. Screens that
        // want a non-default starting zoom assign Camera.Zoom in CustomInitialize.
        camera.Zoom = 1f;
        UpdateCameraViewportAndExtents(camera, windowWidth, windowHeight);
    }

    private void HandleClientSizeChanged(object? sender, EventArgs e)
    {
        var bounds = _game!.Window.ClientBounds;
        for (int i = 0; i < CurrentScreen.Cameras.Count; i++)
            ApplyClientSizeChange(bounds.Width, bounds.Height, _game!.Window.AllowUserResizing, CurrentScreen.Cameras[i]);
    }

    /// <summary>
    /// Test seam for the client-size-changed handler. Recomputes the camera viewport and orthogonal
    /// extents from the new surface dimensions, unless <paramref name="allowUserResizing"/> is false —
    /// in which case the surface dimensions are owned by the host and the event is ignored. Use case:
    /// fixed-size canvas on KNI BlazorGL, where browser-window resizes echo through ClientSizeChanged
    /// with the browser's dimensions even though the canvas DOM stays at its CSS-pinned size.
    /// </summary>
    internal void ApplyClientSizeChange(int width, int height, bool allowUserResizing, Camera camera)
    {
        if (width <= 0 || height <= 0)
            return;

        // Fixed-size surface (host-managed): ignore resize echoes.
        if (!allowUserResizing)
            return;

        UpdateCameraViewportAndExtents(camera, width, height);
    }

    /// <summary>
    /// Resolves the camera's viewport rectangle (letterbox/pillarbox under <see cref="AspectPolicy.Locked"/>,
    /// full window under <see cref="AspectPolicy.Free"/>) and the orthogonal world extents from the
    /// current <see cref="DisplaySettings"/>. Does not touch <see cref="Camera.Zoom"/> — runtime zoom is
    /// preserved across resizes.
    /// </summary>
    private void UpdateCameraViewportAndExtents(Camera camera, int windowWidth, int windowHeight)
    {
        var ds = DisplaySettings;
        var hostRect = ds.ComputeDestinationViewport(windowWidth, windowHeight);

        // Sub-viewport (split-screen / picture-in-picture): apply normalized rect, derive orthoW
        // from the resulting pixel aspect with orthoH pinned to the design height. Single-camera
        // games with NormalizedViewport at its default (full host rect) fall through to the
        // existing ResizeMode/DominantAxis logic below so their behavior is unchanged.
        if (camera.NormalizedViewport != Rendering.NormalizedRectangle.FullViewport)
        {
            camera.ApplyToHostRect(hostRect, ds.ResolutionHeight);
            return;
        }

        camera.SetViewport(hostRect);

        int orthoW, orthoH;

        if (ds.ResizeMode == Rendering.ResizeMode.IncreaseVisibleArea)
        {
            // Pixels-per-world-unit fixed by Zoom: orthogonal extents track the viewport pixel size,
            // so a larger window reveals more world. Aspect is enforced by the viewport itself under
            // Locked, or by the window itself under Free.
            orthoW = hostRect.Width;
            orthoH = hostRect.Height;
        }
        else // StretchVisibleArea
        {
            // The dominant axis is pinned to its design Resolution* value; the non-dominant axis
            // is derived from the viewport's aspect so the world is rendered without distortion.
            // Under Locked, the viewport's aspect equals the effective ratio (resolution-derived or
            // explicit FixedAspectRatio). Under Free, the viewport's aspect equals the window's, and
            // the non-dominant world extent grows or shrinks with the window.
            float vpAspect = hostRect.Height > 0 ? hostRect.Width / (float)hostRect.Height : ds.GetEffectiveAspectRatio();
            if (ds.DominantAxis == DominantAxis.Height)
            {
                orthoH = ds.ResolutionHeight;
                orthoW = (int)(orthoH * vpAspect);
            }
            else
            {
                orthoW = ds.ResolutionWidth;
                orthoH = vpAspect > 0 ? (int)(orthoW / vpAspect) : ds.ResolutionHeight;
            }
        }

        camera.OrthogonalWidth = orthoW;
        camera.OrthogonalHeight = orthoH;
        camera.SizeUiRootToOrthogonalExtents();
    }

    // Sub-systems
    /// <summary>The MonoGame graphics device. Throws if accessed before <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>.</summary>
    public GraphicsDevice GraphicsDevice => _game!.GraphicsDevice;
    /// <summary>
    /// Engine-owned random number source — used by gameplay systems that want a seedable shared instance.
    /// Time-seeded by default; <see cref="EnableAutomationMode(int?)"/> replaces it with a deterministic
    /// instance so recorded automation runs reproduce exactly.
    /// </summary>
    public GameRandom Random { get; private set; } = new GameRandom();
    /// <summary>Polled keyboard, mouse, and gamepad state. Updated once per frame at the top of <see cref="Update"/>.</summary>
    public InputManager Input { get; } = new InputManager();
    /// <summary>Sound effect and music playback service.</summary>
    public AudioManager Audio { get; } = new AudioManager();
    /// <summary>
    /// Save and load game data by key, async, same code on every platform. Memory-only until a
    /// persistent <see cref="IO.GameStorage.Backend"/> is assigned.
    /// </summary>
    public IO.GameStorage Storage { get; } = new IO.GameStorage(new IO.InMemoryStorageBackend());
    // Picks the storage backend for a real boot. A bare constructor stays in-memory; only Initialize calls this.
    internal void ConfigureStorage(EngineInitSettings? settings)
    {
        string? name = settings?.StorageName;
        if (name is null)
        {
            Storage.Backend = new IO.UnconfiguredStorageBackend();
            return;
        }

        IO.StorageKey.ValidateStorageName(name, nameof(EngineInitSettings.StorageName));
        var factory = StorageBackendFactory;
        if (factory != null)
        {
            Storage.Backend = factory(name);
            return;
        }
        // A browser without a factory (a host that does not use FlatRedBall2.BlazorGL) stays in-memory,
        // with IsPersistent false, so a web build can never write to the WASM virtual file system by accident.
        if (IsBrowserHost) return;

        Storage.Backend = new IO.FileStorageBackend(
            settings!.StorageRootDirectory ?? IO.FileStorageBackend.DefaultRoot(name));
    }

    /// <summary>
    /// For host integrations: builds the storage backend from <see cref="EngineInitSettings.StorageName"/>
    /// when <c>Initialize</c> runs, replacing the platform default (files on desktop, memory on web).
    /// <c>FlatRedBall2.BlazorGL</c> sets it to browser storage; games do not need to. Set it before
    /// <c>Initialize</c>.
    /// </summary>
    public Func<string, IO.IStorageBackend>? StorageBackendFactory { get; set; }

    /// <summary>
    /// For host integrations: the browser Fullscreen API, used on the web by
    /// <see cref="ApplyWindowSettings"/> to honor <see cref="Rendering.WindowMode.FullscreenBorderless"/>.
    /// <c>FlatRedBall2.BlazorGL</c> sets it; games do not need to. Null on desktop.
    /// </summary>
    public Rendering.IBrowserFullscreenApi? BrowserFullscreen { get; set; }

    /// <summary>
    /// For host integrations: the canvas measurements used on the web to keep the back buffer at
    /// CSS size times <c>devicePixelRatio</c>, so phones and high-DPI screens render sharp.
    /// <c>FlatRedBall2.BlazorGL</c> sets it; games do not need to. Null on desktop.
    /// </summary>
    public Rendering.IBrowserCanvasApi? BrowserCanvas { get; set; }

    /// <summary>
    /// Whether <see cref="ApplyWindowSettings"/> can enter fullscreen on this platform. Always true on
    /// desktop. On the web it is false when the browser does not allow page fullscreen (iPhone Safari)
    /// or the host supplies no <see cref="BrowserFullscreen"/>; hide a fullscreen button when false.
    /// </summary>
    public bool IsFullscreenSupported => !IsBrowserHost || BrowserFullscreen?.IsEnabled == true;

    /// <summary>
    /// For host integrations: the browser Page Visibility API, which makes a hidden tab or a locked
    /// phone raise <see cref="FocusLost"/>. <c>FlatRedBall2.BlazorGL</c> sets it; games do not need
    /// to. Null on desktop.
    /// </summary>
    public Rendering.IBrowserPageVisibilityApi? BrowserPageVisibility
    {
        get => _browserPageVisibility;
        set
        {
            if (_browserPageVisibility != null) _browserPageVisibility.VisibilityChanged -= HandlePageVisibilityChanged;
            _browserPageVisibility = value;
            if (value != null) value.VisibilityChanged += HandlePageVisibilityChanged;
        }
    }
    private Rendering.IBrowserPageVisibilityApi? _browserPageVisibility;

    private readonly FocusTracker _focus = new();

    /// <summary>
    /// False while the game is out of focus: window deactivated on desktop; tab hidden, window
    /// blurred, phone locked or app switched on the web. True at startup even when the page has not
    /// been clicked yet.
    /// </summary>
    public bool IsFocused => _focus.IsFocused;

    /// <summary>
    /// Raised when <see cref="IsFocused"/> turns false; never at startup. Can run between frames
    /// (from the platform's event pump), so keep handlers to state changes such as pausing. Screens
    /// override <see cref="Screen.CustomFocusLost"/> instead, which needs no unsubscribe. Not raised
    /// in <c>--frb-auto</c> runs, whose windows lose focus routinely.
    /// </summary>
    public event Action? FocusLost;

    /// <summary>Raised when <see cref="IsFocused"/> turns true again after <see cref="FocusLost"/>.</summary>
    public event Action? FocusGained;

    private void HandlePageVisibilityChanged()
    {
        var api = _browserPageVisibility;
        if (api != null && _automationMode == null)
            _focus.OnPageVisibilityChanged(api.IsVisible, api.HasFocus);
    }

    private void HandleGameActivated(object? sender, EventArgs e)
    {
        if (_automationMode == null) _focus.OnWindowActivationChanged(true);
    }

    private void HandleGameDeactivated(object? sender, EventArgs e)
    {
        if (_automationMode == null) _focus.OnWindowActivationChanged(false);
    }

    private void RaiseFocusLost()
    {
        FocusLost?.Invoke();
        CurrentScreen.CustomFocusLost();
    }

    private void RaiseFocusGained()
    {
        FocusGained?.Invoke();
        CurrentScreen.CustomFocusGained();
    }

    /// <summary>The active screen's content loader. Auto-recreated each screen change.</summary>
    public ContentLoader Content { get; } = new ContentLoader();
    /// <summary>Engine clocks and async delay primitives. See <see cref="TimeManager"/>.</summary>
    public TimeManager Time { get; } = new TimeManager();
    /// <summary>Per-frame draw-call instrumentation. Off by default — see <see cref="Diagnostics.RenderDiagnostics.IsEnabled"/>.</summary>
    public RenderDiagnostics RenderDiagnostics { get; } = new RenderDiagnostics();

    /// <summary>Rolling FPS/timing/collision instrumentation. Off by default — see <see cref="Diagnostics.PerformanceMonitor.IsEnabled"/>.</summary>
    public PerformanceMonitor Performance { get; } = new PerformanceMonitor();

    /// <summary>
    /// Boot and load-time breakdown, reported once as an indented tree after the start-up screen
    /// finishes loading. Off by default — enable with <see cref="EngineInitSettings.ProfileStartup"/>
    /// rather than here, since <see cref="Initialize(Game, EngineInitSettings)"/> is itself the
    /// thing being measured.
    /// </summary>
    public StartupProfiler StartupTiming { get; } = new StartupProfiler();

    // Defaults to Debug.WriteLine (per .claude/code-style.md), matching the warn sink in
    // ValidateConfiguredGumFontFiles. Swapped in tests so the emitted report can be asserted
    // without depending on the test run being a Debug build.
    internal Action<string> StartupReportWriter { get; set; } =
        static message => { if (OperatingSystem.IsBrowser()) Console.WriteLine(message); else System.Diagnostics.Debug.WriteLine(message); };

    private bool _hasEmittedStartupReport;

    /// <summary>
    /// The Gum UI service owned by this engine instance. Use this to access the root element,
    /// load Gum projects, or configure themes.
    /// </summary>
    public GumService Gum => _gum;

    /// <summary>
    /// True when the engine has enabled Gum's hot-reload pipeline for a project under
    /// a watched directory. Auto-set by <see cref="Screen.WatchContentDirectory(string, System.Action{string}, string?)"/>
    /// when a <c>.gumx</c> file is found beneath the source directory it's pointed at —
    /// callers don't need to call <see cref="GumService.EnableHotReload"/> themselves.
    /// </summary>
    public bool IsGumHotReloadEnabled { get; private set; }

    internal void EnableGumHotReload(string absoluteGumxSourcePath)
    {
        if (IsGumHotReloadEnabled) return;
        _gum.EnableHotReload(absoluteGumxSourcePath);
        _gum.HotReloadCompleted += () => GumHotReloadCompleted?.Invoke();
        IsGumHotReloadEnabled = true;
        System.Diagnostics.Debug.WriteLine($"FlatRedBall2: Gum hot-reload enabled for {absoluteGumxSourcePath}");
    }

    /// <summary>
    /// Raised after Gum's hot-reload pass completes — a project file changed on disk and
    /// Gum has rebuilt the UI root's children from the updated <c>ElementSave</c>s.
    /// <para>
    /// Subscribe from your screen's <c>CustomInitialize</c> to react to project changes that
    /// Gum's in-place patch can't reach — e.g. entity-attached Gum visuals (cards, HUD elements
    /// owned by entities) whose <c>GraphicalUiElement</c> isn't a child of Gum's root and so
    /// is skipped by the in-place reload. The simplest reaction is <c>RestartScreen(HotReload)</c>;
    /// finer-grained handlers can rebuild only the affected entity visuals.
    /// </para>
    /// </summary>
    public event Action? GumHotReloadCompleted;

    /// <summary>The active screen's camera. Shortcut for <see cref="CurrentScreen"/>.<see cref="Screen.Camera"/>.</summary>
    public Camera Camera => CurrentScreen.Camera;

    /// <summary>The active screen's overlay. Shortcut for <see cref="CurrentScreen"/>.<see cref="Screen.Overlay"/>.</summary>
    public Overlay Overlay => CurrentScreen.Overlay;

    private Automation.AutomationMode? _automationMode;

    /// <summary>
    /// Activates automation mode when the game is launched with --frb-auto. No-op otherwise.
    /// Call it any time before your first screen starts, before or after
    /// <see cref="Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>. The simplest wiring is
    /// this call followed by <c>Initialize&lt;TScreen&gt;</c>.
    /// <para>
    /// This call site is compiled out entirely in Release builds of <b>your</b> project (via
    /// <see cref="System.Diagnostics.ConditionalAttribute"/> on "DEBUG") — it is safe to leave
    /// unconditionally in shipping code. Gating is based on your project's own Debug/Release
    /// configuration, not FlatRedBall2's.
    /// </para>
    /// <para>
    /// When automation activates, <see cref="Random"/> is replaced with a deterministic
    /// <see cref="GameRandom"/> so recorded NDJSON runs reproduce exactly. The swap happens at this
    /// call, so a call made after <c>Initialize&lt;TScreen&gt;</c> or <c>Start</c> is too late: that
    /// screen's <c>CustomInitialize</c> has already drawn from the time-seeded instance.
    /// </para>
    /// <para>
    /// Real keyboard, mouse, touch and gamepad input is ignored for the whole session; only injected
    /// input drives the game, even while the window has focus.
    /// </para>
    /// <para>
    /// Adding <c>--frb-auto-hide</c> (Windows only) also parks the game window off-screen at the back
    /// of the z-order and returns focus to the window beneath it. The window still renders.
    /// </para>
    /// <para>
    /// Adding <c>--frb-auto-out &lt;file&gt;</c> writes replies to that file instead of stdout, so they
    /// never mix with lines KNI or game code print. Throws <see cref="ArgumentException"/> when the path is missing.
    /// </para>
    /// <para>
    /// Independently of <c>--frb-auto</c>, each <c>--frb-content-override &lt;contentPath&gt;=&lt;file&gt;</c>
    /// makes loads through <see cref="IO.TitleContent.OpenStream(string)"/> read that file from this
    /// call on. Throws <see cref="System.IO.FileNotFoundException"/> when the file is missing.
    /// </para>
    /// </summary>
    /// <param name="seed">
    /// Seed for <see cref="Random"/> when automation activates. Ignored entirely when
    /// --frb-auto is absent — the call is a no-op in that case and <see cref="Random"/>
    /// keeps its default time-based seed. When --frb-auto is present, omitting this
    /// parameter (or passing <c>null</c>) seeds <see cref="Random"/> with <c>0</c>.
    /// </param>
    [System.Diagnostics.Conditional("DEBUG")]
    public void EnableAutomationMode(int? seed = null)
        => EnableAutomationMode(seed, System.Environment.GetCommandLineArgs());

    internal void EnableAutomationMode(int? seed, IReadOnlyList<string> args, System.IO.TextReader? input = null)
    {
        // Independent of --frb-auto: this call is only the Debug-only gate.
        ContentOverrides = IO.ContentOverrides.Parse(args);
        if (args.Contains("--frb-auto"))
        {
            var parker = Automation.AutomationWindowParker.IsHideRequested(args)
                ? Automation.AutomationWindowParker.CreateForCurrentPlatform()
                : null;
            var replyFile = Automation.AutomationMode.OpenReplyFile(args);
            StartAutomationMode(seed, input, replyFile, parker, ownsOutput: replyFile is not null);
        }
    }

    /// <summary>
    /// Activates automation mode unconditionally — bypassing the --frb-auto flag check.
    /// Internal entry point for tests and any future programmatic activation path.
    /// </summary>
    internal void StartAutomationMode(int? seed = null, System.IO.TextReader? input = null, System.IO.TextWriter? output = null,
        Automation.AutomationWindowParker? windowParker = null, bool ownsOutput = false)
    {
        Random = new GameRandom(seed ?? 0);
        Input.UseInjectedInputOnly();
        _automationMode = new Automation.AutomationMode(this, output) { WindowParker = windowParker, OwnsOutput = ownsOutput };
        _automationMode.Start(input);
    }

    /// <summary>
    /// Registers a named state provider for automation-mode queries: {"cmd":"query","target":"name"}.
    /// No-op if automation mode is not active.
    /// </summary>
    public void RegisterStateProvider(string name, Func<object> provider)
        => _automationMode?.RegisterStateProvider(name, provider);

    /// <summary>
    /// Registers a value setter for automation-mode set commands: {"cmd":"set","entity":"name","prop":"X","value":...}.
    /// No-op if automation mode is not active.
    /// </summary>
    public void RegisterValueSetter(string entityName, string propName, Action<double> setter)
        => _automationMode?.RegisterValueSetter(entityName, propName, setter);

    /// <summary>
    /// Stands the engine back down: destroys the current screen, releases the resources
    /// <see cref="Initialize(Game, EngineInitSettings)"/> created, and returns Gum to its
    /// uninitialized state. Safe to call more than once.
    /// </summary>
    /// <remarks>
    /// A game normally never calls this — the process is ending anyway. It exists because Gum keeps
    /// its project, managers and canvas size in process-wide statics, so a second engine cannot be
    /// initialized while a first still holds them. Tearing down releases them, which is what lets a
    /// test own an engine instead of sharing one, and what a hot restart would need.
    /// <para>
    /// The engine is reusable afterwards only by constructing a new one: this releases the graphics
    /// resources tied to the old <c>Game</c>, and re-initializing the same instance is not a case
    /// anything needs.
    /// </para>
    /// </remarks>
    public void Shutdown()
    {
        // Released before the _game guard: the reader thread does not depend on _game, and an
        // engine that only ever had automation started on it (tests) must still get it back.
        _automationMode?.Stop();
        _automationMode = null;

        if (_game is null)
            return;

        TeardownCurrentScreen();
        CurrentScreen = new Screen();

        global::Gum.Input.BrowserInputEvents.Default.MouseButtonChanged -= _browserButtonHandler;
        _browserButtonHandler = null;
        _gum.Uninitialize();

        _spriteBatch?.Dispose();
        _spriteBatch = null;
        _whitePixel?.Dispose();
        _whitePixel = null;

        _game.Activated -= HandleGameActivated;
        _game.Deactivated -= HandleGameDeactivated;
        _game = null;
        _graphicsManager = null;
        GlueProject = null;
        GlueProjectFile = null;
    }

    // Every automation frame, parked or not: a window loses focus to the user's app or to another
    // automated client, and Gum would then drop every injected click.
    internal static void TickAutomationWindow(Automation.AutomationWindowParker? parker, object? game)
    {
        parker?.Tick();
        Automation.AutomationWindowParker.ForceActive(game);
    }

    /// <summary>
    /// Per-frame engine tick. Call from <c>Game.Update</c>. Drives screen transitions, input
    /// polling, content hot-reload, time accumulation, async continuations, and the active
    /// screen's <see cref="Screen.CustomActivity"/> in that order.
    /// </summary>
    public void Update(GameTime gameTime)
    {
        long updateStart = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_automationMode != null)
        {
            // Before the step gate: a window waiting on its first step command must be parked too.
            TickAutomationWindow(_automationMode.WindowParker, _game);
            if (!_automationMode.TryAdvanceFrame(Time.CurrentFrame))
            {
                // An armed screenshot still needs one draw to capture — suppressing every
                // ungranted tick would starve it, since no further step is coming.
                //
                // Null-conditional, not null-forgiving: a headless engine (no Initialize, as in
                // the Screen/automation tests) has no Game to suppress, and there is no draw to
                // suppress either, so an ungranted tick is a plain no-op rather than a crash.
                if (!_automationMode.HasPendingScreenshot)
                    _game?.SuppressDraw();
                return;
            }
        }

        // Apply pending screen transition at start of frame
        if (_pendingScreenChange != null)
        {
            var change = _pendingScreenChange;
            _pendingScreenChange = null;
            change();
        }

        // Drain any pending content reloads BEFORE entity / collision / activity passes so the
        // reloaded content (configs, textures, etc.) is in place for the rest of the frame.
        long tWatch = System.Diagnostics.Stopwatch.GetTimestamp();
        CurrentScreen.TickContentDirectoryWatchers(DateTime.UtcNow);
        _frameProfile.ContentWatcherMs = ProfileClock.Ms(tWatch, System.Diagnostics.Stopwatch.GetTimestamp());

        SyncBrowserWindowMode();
        SyncBrowserCanvas();
        Time.Update(gameTime, CurrentScreen.IsPaused);

        long tInput = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_game != null)
        {
            var client = _game.Window.ClientBounds;
            Input.InternalCursor.WindowClientSize = (client.Width, client.Height);
            Input.InternalCursor.IsWindowFocused = _game.IsActive;
        }
        Input.Update(Time.UnscaledTimeSinceStart);
        _frameProfile.InputMs = ProfileClock.Ms(tInput, System.Diagnostics.Stopwatch.GetTimestamp());

        // Input state for this frame is now current, so point Gum Forms at it before anything
        // hit-tests the cursor or reads the focused control. Deliberately outside the
        // _spriteBatch guard below: the install is pure state and must not depend on a graphics
        // device existing.
        _automationMode?.EnsureGumInputInstalled();

        _frameProfile.AudioMs = 0;
        _frameProfile.GumUpdateMs = 0;
        if (_spriteBatch != null)
        {
            long tAudio = System.Diagnostics.Stopwatch.GetTimestamp();
            Audio.Update();
            _frameProfile.AudioMs = ProfileClock.Ms(tAudio, System.Diagnostics.Stopwatch.GetTimestamp());

            CurrentScreen.Overlay.BeginFrame();

            // Build the input/animation update list: legacy global root, every camera's UiRoot
            // (for split-screen UI), and the screen-level overlay root. UpdateLayout is NOT
            // called here — layout is the Draw loop's responsibility (it sets each root's
            // Width/Height each frame; Gum gates internally on equality and triggers its own
            // UpdateLayout when dims change).
            // Priority order (EntityVisualsRoot lowest, OverlayRoot highest) lives in BuildUpdateList.
            // OverlayRoot is the unified GumService.Root, so AddToRoot()/AddOverlay() content is
            // covered by it — no separate _gum.Root entry (it would be a duplicate).
            GumInputRouting.BuildUpdateList(CurrentScreen, _gumUpdateList);

            // Gum maps the cursor through one shared camera that holds whatever the last draw pass
            // left; give each root its own pixel -> canvas mapping instead (issue #664).
            var gumDevice = _spriteBatch.GraphicsDevice;
            var pp = gumDevice.PresentationParameters;
            gumDevice.Viewport = GumInputRouting.Apply(CurrentScreen, Input.Cursor.ScreenPosition,
                RenderingLibrary.SystemManagers.Default.Renderer.Camera, pp.BackBufferWidth, pp.BackBufferHeight,
                global::Gum.Forms.FormsUtilities.Cursor?.WindowPushed, _gum.PopupRoot, _gum.ModalRoot);

            long tGum = System.Diagnostics.Stopwatch.GetTimestamp();
            _gum.Update(gameTime, _gumUpdateList);
            _frameProfile.GumUpdateMs = ProfileClock.Ms(tGum, System.Diagnostics.Stopwatch.GetTimestamp());
        }

        // Complete any delay tasks whose conditions are now met, then flush their
        // continuations onto the game thread. This runs before CustomActivity so
        // screen/entity code sees the results of completed tasks in the same frame.
        Time.DoTaskLogic();
        _syncContext.Update();

        CurrentScreen.Update(Time.CurrentFrameTime);

        // Answer the step here rather than in Draw: MonoGame coalesces draws under a fixed timestep,
        // so three stepped Updates can share one Draw and a caller counting one response per step
        // waits forever for the rest. A screenshot still has to wait for Draw — the back buffer it
        // wants does not exist until then — and carries its own response.
        _automationMode?.FlushStepResponse(Time.CurrentFrame);

        _frameProfile.UpdateTotalMs = ProfileClock.Ms(updateStart, System.Diagnostics.Stopwatch.GetTimestamp());
        // FrameTotalMs is finalized at end of Draw (when both Update and Draw measurements exist
        // for this same frame); writing it here would mix this-frame Update with last-frame Draw.
    }

    /// <summary>
    /// Per-frame engine draw. Call from <c>Game.Draw</c>. Clears the full back buffer once
    /// (with <see cref="DisplaySettings"/>.<c>LetterboxColor</c> under
    /// <see cref="Rendering.AspectPolicy.Locked"/>, or with the first camera's
    /// <see cref="Camera.BackgroundColor"/> under <see cref="Rendering.AspectPolicy.Free"/>),
    /// then iterates <see cref="Screen.Cameras"/> and runs the screen's draw pass once per camera —
    /// each pass sets <see cref="GraphicsDevice.Viewport"/> to that camera's pixel viewport and
    /// uses its transform. Single-camera games pay no extra cost; split-screen games get one pass
    /// per player.
    /// </summary>
    public void Draw()
    {
        long drawStart = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_spriteBatch == null) return;

        RenderDiagnostics.BeginFrame();

        var gd = _spriteBatch.GraphicsDevice;
        var pp = gd.PresentationParameters;
        var primaryCamera = CurrentScreen.Camera;

        // Recompute every camera's pixel viewport from the current window dimensions. This picks up
        // NormalizedViewport changes made in CustomInitialize (after ApplyCameraSettings already ran)
        // and cameras added to Cameras at any point during the screen's lifetime, and keeps splits
        // correct on window resize without per-camera ClientSizeChanged plumbing.
        for (int i = 0; i < CurrentScreen.Cameras.Count; i++)
            UpdateCameraViewportAndExtents(CurrentScreen.Cameras[i], pp.BackBufferWidth, pp.BackBufferHeight);

        // Single full-window clear: letterbox color under Locked (gutter color stays in place even
        // when cameras don't cover the locked rect), or the primary camera's BackgroundColor under
        // Free where the cameras are expected to cover the whole window.
        gd.Viewport = new Viewport(0, 0, pp.BackBufferWidth, pp.BackBufferHeight);
        gd.Clear(DisplaySettings.AspectPolicy == Rendering.AspectPolicy.Locked
            ? DisplaySettings.LetterboxColor
            : primaryCamera.BackgroundColor);

        for (int i = 0; i < CurrentScreen.Cameras.Count; i++)
        {
            var camera = CurrentScreen.Cameras[i];

            // Paint each camera's BackgroundColor INSIDE its viewport via a SpriteBatch quad.
            // GraphicsDevice.Clear is not reliably viewport-respecting across backends; SpriteBatch.Draw
            // runs through the rasterizer with the active viewport.
            gd.Viewport = camera.Viewport;
            _spriteBatch.Begin();
            _spriteBatch.Draw(_whitePixel, new Rectangle(0, 0, camera.Viewport.Width, camera.Viewport.Height), camera.BackgroundColor);
            _spriteBatch.End();

            // Set this camera's UI root to its visible world extents. We do NOT touch
            // _gum.CanvasWidth/Height: the Gum global is only consulted to lay out elements that
            // have no parent, and FlatRedBall2 always parents UI under a UiRoot or OverlayRoot,
            // so children resolve against the immediate parent — the global is never read on our
            // code paths. Gum's Width/Height setters gate on equality and trigger their own
            // UpdateLayout when changed; no explicit gating needed here.
            camera.UiRoot.Width  = camera.OrthogonalWidth  / camera.Zoom;
            camera.UiRoot.Height = camera.OrthogonalHeight / camera.Zoom;
            // ScreenSpaceRoot deliberately NOT divided by Zoom — see Camera.SizeUiRootToOrthogonalExtents.
            camera.ScreenSpaceRoot.Width  = camera.OrthogonalWidth;
            camera.ScreenSpaceRoot.Height = camera.OrthogonalHeight;
            // Popup/modal roots share the camera's canvas so popups routed here (via
            // GraphicalUiElement.ResolvePopupRoots) lay out and clip against the same extents as the
            // HUD; their draw pass inherits this camera's zoom. (Edge-repositioning of the popup
            // itself is Gum's job — see vchelaru/Gum#3591.)
            camera.PopupRoot.Width  = camera.UiRoot.Width;
            camera.PopupRoot.Height = camera.UiRoot.Height;
            camera.ModalRoot.Width  = camera.UiRoot.Width;
            camera.ModalRoot.Height = camera.UiRoot.Height;

            CurrentScreen.Draw(_spriteBatch, RenderDiagnostics, camera);
        }

        // Post-camera overlay pass: full back-buffer viewport, full-window canvas. The screen's
        // OverlayRoot lays out against these dims and draws once, regardless of how many cameras
        // are on the screen — so pause menus and title cards span the whole window in split-screen.
        if (CurrentScreen.GumRenderables.Count > 0)
        {
            var fullWindow = new Viewport(0, 0, pp.BackBufferWidth, pp.BackBufferHeight);
            gd.Viewport = fullWindow;
            // Configure the overlay camera as a 1:1 pixel-space camera spanning the full back buffer.
            // ApplyToHostRect with NormalizedViewport=FullViewport and orthoH=BackBufferHeight gives
            // OrthogonalWidth=BackBufferWidth (derived from pixel aspect), and with Zoom=1 (default)
            // PixelsPerUnit = BackBufferHeight/BackBufferHeight*1 = 1. The Gum batch's world-to-screen
            // scale matrix becomes identity, so OverlayRoot's pixel-sized canvas renders 1:1
            // regardless of any in-world camera's Zoom.
            _overlayCamera.ApplyToHostRect(fullWindow, pp.BackBufferHeight);
            CurrentScreen.OverlayRoot.Width  = pp.BackBufferWidth;
            CurrentScreen.OverlayRoot.Height = pp.BackBufferHeight;
            // Entity visuals are world-projected; their canvas position is written each frame
            // by GumRenderable.Draw, in canvas units (OrthogonalWidth / Zoom wide), not back-buffer
            // pixels. This size is only a layout reference — cursor hit-testing does not depend on
            // it because EntityVisualsRoot sets RaiseChildrenEventsOutsideOfBounds.
            CurrentScreen.EntityVisualsRoot.Width  = pp.BackBufferWidth;
            CurrentScreen.EntityVisualsRoot.Height = pp.BackBufferHeight;
            // PopupRoot/ModalRoot are also sized here rather than left to Gum's own
            // FormsUtilities.Update (which sizes them from the GraphicalUiElement.CanvasWidth/
            // Height global): FRB2 never updates that global on resize under its own camera
            // pipeline (see the _gum.CanvasWidth/Height comment above), so relying on it would
            // leave popups stale-sized after a window resize.
            _gum.PopupRoot.Width  = pp.BackBufferWidth;
            _gum.PopupRoot.Height = pp.BackBufferHeight;
            _gum.ModalRoot.Width  = pp.BackBufferWidth;
            _gum.ModalRoot.Height = pp.BackBufferHeight;
            CurrentScreen.DrawOverlay(_spriteBatch, RenderDiagnostics, _overlayCamera);
        }

        _automationMode?.FulfillPendingScreenshot(gd, Time.CurrentFrame);

        // Read after every draw call this frame but before Present (which resets Metrics).
        var metrics = gd.Metrics;
        _frameProfile.DrawCallCount = metrics.DrawCount;
        _frameProfile.SpriteCount = metrics.SpriteCount;
        _frameProfile.PrimitiveCount = metrics.PrimitiveCount;
        _frameProfile.TextureCount = metrics.TextureCount;

        _frameProfile.DrawTotalMs = ProfileClock.Ms(drawStart, System.Diagnostics.Stopwatch.GetTimestamp());
        _frameProfile.RenderMs = _frameProfile.DrawTotalMs;
        _frameProfile.FrameTotalMs = _frameProfile.UpdateTotalMs + _frameProfile.DrawTotalMs;

        // Commit the in-progress profile — this is the only point where every field is populated
        // and consistent. Reads of LastFrame during the next frame see this coherent snapshot.
        _lastFrame = _frameProfile;
        // Feed the rolling window here (outside every timed phase above) so recording itself is
        // never counted against the frame it's recording.
        Performance.Record(_frameProfile, CurrentScreen.CollisionSystem.Relationships);
    }
}
