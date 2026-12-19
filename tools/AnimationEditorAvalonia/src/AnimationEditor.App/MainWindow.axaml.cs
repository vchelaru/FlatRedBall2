using AnimationEditor.App.Controls;
using AnimationEditor.Core.Logging;
using AnimationEditor.App.Services;
using AnimationEditor.App.Theming;
using AnimationEditor.Core;
using AnimationEditor.Core.Export;
using AnimationEditor.Core.Export.Gif;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.Conversions;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.Data;
using AnimationEditor.Core.Diagnostics;
using AnimationEditor.Core.Diff;
using AnimationEditor.Core.DragDrop;
using AnimationEditor.Core.HotReload;
using AnimationEditor.Core.Hotkeys;
using AnimationEditor.Core.IO;
using AnimationEditor.Editing;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Layout;
using AnimationEditor.Core.Models;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Sequences;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using AnimationEditor.Core.ViewModels;
using AnimationEditor.Views.Controls;
using AnimationEditor.Views.Dialogs;
using AnimationEditor.Views.Export;
using AnimationEditor.Views.Services;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.App;

public partial class MainWindow : Window
{
    private readonly IProjectManager _projectManager;

    /// <summary>The unit of the open file's frame lengths (#1829). Every length the window shows or edits is in it.</summary>
    private FrameLengthUnit CurrentFrameLengthUnit => FrameLengthUnit.Of(_projectManager.AnimationChainListSave);
    private readonly ISelectedState _selectedState;
    private readonly IAppCommands _appCommands;
    private readonly IAppState _appState;
    private readonly IApplicationEvents _events;
    private readonly IIoManager _ioManager;
    private readonly IObjectFinder _objectFinder;
    private readonly IUndoManager _undoManager;
    private readonly IPendingCutState _pendingCutState;
    private readonly Services.ThumbnailService _thumbnailService;
    private readonly ProjectTreeThumbnailService _projectTreeThumbnailService;
    private readonly IApplicationUpdater _applicationUpdater;
    private readonly IEditorDialogHost _dialogHost;
    private readonly FolderWatcher _pngFolderWatcher = new(PngFolderScanner.IsPngPath);

    // Watches the Open Project Folder tree for .achx/.achj/.tsx changes that never went through an
    // open tab (#843) -- e.g. a git pull or another editor touching a file the user never clicked.
    // The active tab's own .achx/PNGs are already covered by _appCommands.HotReloadWatcher.
    private readonly FolderWatcher _projectFolderWatcher = new(AchxFolderScanner.IsProjectTreePath);

    /// <summary>
    /// Completes once the most recent <see cref="IAppCommands.EditorProjectModelChanged"/>
    /// reaction (tab-cache sync + Project-tree thumbnail invalidation) finishes. Test seam --
    /// production code never awaits this; tests use it to observe the automatic
    /// save-&gt;invalidate chain deterministically instead of calling the invalidation method
    /// directly (which would prove the method works but not that the real event wiring reaches
    /// it with a matching path -- see issue #839's path-normalization bug).
    /// </summary>
    internal Task LastEditorProjectModelChangedTask { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Completes once the most recent <see cref="_projectFolderWatcher"/> change (or overflow) has
    /// been handled by <see cref="HandleProjectFolderChangesAsync"/>. Test seam, same pattern as
    /// <see cref="LastEditorProjectModelChangedTask"/> -- production code never awaits this.
    /// </summary>
    internal Task LastProjectFolderWatcherHandledTask { get; private set; } = Task.CompletedTask;

    private AppSettingsModel _appSettings = new();
    private readonly TabManager _tabManager = new();
    private string? _filesPanelRoot;
    private readonly TabController _tabController;
    // Guards _undoManager.StackChanged's preview-promote reaction (#841) against the Clear()/
    // RestoreSnapshot() calls LoadAnimationFileAsync itself makes while loading a file -- those
    // fire StackChanged too, and without this guard every preview-open would immediately
    // self-promote before the user did anything.
    private bool _suppressPreviewPromotion;

    private Border? _activeTabBorder;
    // Set while a strip click makes its tab active, which is the synchronous part of ActivateTabAsync.
    private TabEntry? _stripClickedTab;

    // ── Tab drag state ────────────────────────────────────────────────────────
    private TabEntry? _dragTab;
    private double _dragStartX;
    private bool _isDragging;
    private Border? _ghostBorder;
    private Border? _tabDropLine;

    // ── Frame drag-and-drop reorder state (issue #500) ──────────────────────────
    // The DataTransfer only carries a marker token; the actual frames + source chain
    // live in _pendingFrameDrag because the drag is always same-process.
    private static readonly DataFormat<string> FrameDragDataFormat =
        DataFormat.CreateStringApplicationFormat("animationeditor-frame-drag");
    private const string FrameDragToken = "frame";
    private FrameDragSource? _pendingFrameDrag;
    private Avalonia.Point? _frameDragPressPoint;
    private PointerPressedEventArgs? _frameDragPressArgs;
    private AnimationFrameSave? _frameDragCandidate;
    private List<object>? _frameDragSelectionSnapshot;
    private AnimationFrameSave? _pendingSingleSelectFrame;
    private bool _frameDragInProgress;
    private Border? _frameDropLine;
    private Border? _frameDropBox;

    // ── Chain drag-and-drop reorder state (issue #566) ──────────────────────────
    // Mirrors the frame path above, but for top-level animation-chain nodes. The
    // dragged chain(s) live in _pendingChainDrag since the drag is always same-process.
    private static readonly DataFormat<string> ChainDragDataFormat =
        DataFormat.CreateStringApplicationFormat("animationeditor-chain-drag");
    private const string ChainDragToken = "chain";
    private ChainDragSource? _pendingChainDrag;
    private AnimationChainSave? _chainDragCandidate;
    private Avalonia.Point? _chainDragPressPoint;
    private PointerPressedEventArgs? _chainDragPressArgs;
    private List<object>? _chainDragSelectionSnapshot;
    private AnimationChainSave? _pendingSingleSelectChain;
    private bool _chainDragInProgress;
    private bool _suppressPropRefresh;
    private bool _suppressTextureComboChanged;

    // ── Shape drag-and-drop reorder (issue #1285): a shape moves only among shapes of its own
    // type in its frame, since the file format saves shapes grouped by type. The dragged shape
    // lives in _pendingShapeDrag because the drag is always same-process.
    private static readonly DataFormat<string> ShapeDragDataFormat =
        DataFormat.CreateStringApplicationFormat("animationeditor-shape-drag");
    private const string ShapeDragToken = "shape";
    private (object Shape, AnimationFrameSave Frame)? _pendingShapeDrag;
    private object? _shapeDragCandidate;
    private Avalonia.Point? _shapeDragPressPoint;
    private PointerPressedEventArgs? _shapeDragPressArgs;
    private bool _shapeDragInProgress;

    // ── PNG Diff (#606) ─────────────────────────────────────────────────
    private readonly Services.PngBlameService _blameService = new();
    // Pixel-diff tolerance = 0: any inequality is a change. PNG is lossless, so a differing pixel
    // genuinely differs — there's no format noise to absorb, and a fuzz threshold would only hide real
    // changes. The one exposed control (the Grouping slider) tunes region merge distance, which
    // regroups boxes but never hides a change.
    private const int DiffTolerance = 0;
    // Debounces the Grouping slider so dragging re-merges once the user pauses, not per pixel-tick.
    private DispatcherTimer? _diffSliderDebounce;
    private readonly WindowDiagnosticsHub _diagnosticsHub = new();

    private List<AnimationChainSave>? _pendingPastedChains;
    private List<bool>? _pendingPastedChainExpand;

    private ScrollViewer? GetAnimTreeScrollViewer() =>
        AnimTree.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    /// <summary>
    /// Scrolls the selected row's header into the tree's viewport (#2198). The header, not the whole
    /// row: an expanded row's bounds span its children, which can be taller than the viewport.
    /// </summary>
    private void RevealSelectedTreeRow()
    {
        object? selected = _selectedState.SelectedShape
                        ?? _selectedState.SelectedFrame
                        ?? (object?)_selectedState.SelectedChain;
        if (selected is null || TreeBuilder.FindNodeForData(_treeRoots, selected) is not { } node) return;
        AnimTree.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(label => label.Name == "RowHeaderLabel" && ReferenceEquals(label.DataContext, node))
            ?.BringIntoView();
    }

    private void WithPreservedAnimTreeScroll(Action action)
    {
        var scroll = GetAnimTreeScrollViewer();
        var offset = scroll?.Offset ?? default;
        action();
        if (scroll is not null)
            scroll.Offset = offset;
    }

    private void QueuePastedChainExpandFromSources(
        IReadOnlyList<AnimationChainSave> sources,
        IReadOnlyList<AnimationChainSave> pasted)
    {
        _pendingPastedChains = pasted.ToList();
        _pendingPastedChainExpand = TreeBuilder
            .ExpandStatesForChainNames(_treeRoots, sources.Select(c => c.Name).ToList())
            .ToList();
    }

    private void ApplyPendingPastedChainExpand()
    {
        if (_pendingPastedChains is null || _pendingPastedChainExpand is null)
            return;
        TreeBuilder.ApplyExpandStates(_treeRoots, _pendingPastedChains, _pendingPastedChainExpand);
        _pendingPastedChains = null;
        _pendingPastedChainExpand = null;
    }

    private bool _suppressTreeSelectionHandling;
    private bool _suppressCompanionSave;
    private bool _suppressGuideVisibilitySync;

    // Shift+Up/Down range-select (#1023): the row a range grows from. Reset to whatever
    // OnTreeSelectionChanged sees as the plain (non-shift-range) selection so a stale anchor
    // never causes a surprising jump on the next Shift+Arrow. _isApplyingShiftRangeSelection
    // guards the handler's own AnimTree.SelectedItems mutation from resetting the anchor.
    private TreeNodeVm? _treeSelectionAnchor;
    private bool _isApplyingShiftRangeSelection;
    private readonly AltMenuActivationSuppressor _altMenuActivationSuppressor = new();

    // Coalesces a multi-row tree-selection gesture (Shift/Ctrl+Click range, Shift+Arrow
    // extension) that fires Avalonia's SelectionChanged once per row into a leading-edge
    // (immediate) sync plus at most one trailing catch-up sync -- see OnTreeSelectionChanged.
    private bool _treeSelectionBurstActive;
    private TreeNodeVm? _pendingTreeSelectionVm;

    // The platform application-data root under which settings live. Injected (not read from
    // Environment here) so headless tests can redirect it to a temp dir and never touch the
    // developer's real %APPDATA%\AnimationEditor\AESettings.json (see issue #438).
    private readonly string _applicationDataRoot;

    // Shared per-user config dir, NOT the build output — so recent files / tabs / theme survive
    // rebuilds, dotnet clean, and switching git worktrees (see issue #424). AppContext.BaseDirectory
    // resolves to bin/<Config>/<TFM>/, which is per-build / per-checkout.
    // Native title bar and system menu bar instead of the in-window ones. Production passes
    // OperatingSystem.IsMacOS(); tests leave it off so headless runs get the same window on every OS
    // (the headless platform has no native menu bar to click).
    private readonly bool _useMacOSChrome;

    // ⌘ on macOS, Ctrl elsewhere, for Ctrl-modified mouse gestures and their user-facing text.
    // Production passes CommandModifier.ForHost(OperatingSystem.IsMacOS()); tests pick either.
    private readonly CommandModifier _commandModifier;
    private bool IsMacOS => _commandModifier == CommandModifier.Meta;

    private FilePath SettingsFilePath =>
        AppSettingsLocation.ForApplicationDataRoot(_applicationDataRoot);

    internal MainWindow(
        IProjectManager projectManager,
        ISelectedState selectedState,
        IAppCommands appCommands,
        IAppState appState,
        IApplicationEvents events,
        IIoManager ioManager,
        IObjectFinder objectFinder,
        IUndoManager undoManager,
        IPendingCutState pendingCutState,
        Services.ThumbnailService thumbnailService,
        ProjectTreeThumbnailService projectTreeThumbnailService,
        string applicationDataRoot,
        IApplicationUpdater? applicationUpdater = null,
        IEditorDialogHost? dialogHost = null,
        bool useMacOSChrome = false,
        CommandModifier? commandModifier = null,
        PlatformWheelInput? wheelInput = null)
    {
        _applicationDataRoot = applicationDataRoot;
        _useMacOSChrome = useMacOSChrome;
        _commandModifier = commandModifier ?? CommandModifier.Control;

        _projectManager = projectManager;
        _selectedState = selectedState;
        _appCommands = appCommands;
        _appState = appState;
        _events = events;
        _ioManager = ioManager;
        _objectFinder = objectFinder;
        _undoManager = undoManager;
        _pendingCutState = pendingCutState;
        _thumbnailService = thumbnailService;
        _projectTreeThumbnailService = projectTreeThumbnailService;
        _applicationUpdater = applicationUpdater ?? new NoOpApplicationUpdater();
        // The dialogs that open straight through EditorDialogs (Adjust Frame Time, Add Multiple
        // Frames, Adjust Offsets, ...) go through this host; a test passes a scripted one, since a
        // real dialog window parks until a person closes it.
        _dialogHost = dialogHost ?? new WindowEditorDialogHost(this);
        // The controller reads expand state from the tree's own _treeRoots collection.
        _tabController = new TabController(_undoManager, _appCommands,
            () => TreeBuilder.CaptureExpandState(_treeRoots), _tabManager);
        _achxPane = new AchxTabPane(this);
        _pngPane = new PngTabPane(this);
        _sequencePane = new SequenceTabPane(this);
        _visiblePane = _achxPane;

        NumericExpressionInput.Install();
        InitializeComponent();
        TimelineResizeHandle.PointerPressed += OnTimelineResizePressed;
        TimelineResizeHandle.PointerMoved += OnTimelineResizeMoved;
        TimelineResizeHandle.PointerReleased += (_, e) => { _timelineDragging = false; e.Pointer.Capture(null); };
        TimelineResizeHandle.PointerCaptureLost += (_, _) => _timelineDragging = false;
        InitializeTabTrees();

        if (_useMacOSChrome)
            ApplyMacOSWindowChrome();

        PropertyChanged += (_, e) => { if (e.Property == OffScreenMarginProperty) Padding = OffScreenMargin; };

        WireAppCommands();
        LoadSettingsFile();
        ApplyPersistedTheme();
        ApplyPersistedCanvasColors();
        ApplyPersistedPreviewPaneHeight();
        ShowBoundingBoxCheck.IsChecked = _appSettings.ShowBoundingBox;
        PreviewCtrl.ShowBoundingBox = _appSettings.ShowBoundingBox;
        ShowShapesCheck.IsChecked = _appSettings.ShowShapes;
        PreviewCtrl.ShowShapes = _appSettings.ShowShapes;
        ShowOriginCheck.IsChecked = _appSettings.ShowOrigin;
        PreviewCtrl.ShowOrigin = _appSettings.ShowOrigin;
        ApplyPersistedSequenceView();
        ProjectPanel.ShowAllFolders = _appSettings.ShowAllProjectFolders;
        ProjectPanel.ShowAllFoldersChanged += show => _appSettings.ShowAllProjectFolders = show;
        ApplyPersistedSidebarWidth();
        ApplyPersistedWindowState();
        WireMenuEvents();
        WireWireframeToolbar();
        WireWireframeControl();
        WirePngViewport();
        WirePngBlame();
        WirePngUsageOverlay();
        WirePreviewControls();
        WireTreeView();
        WireWindowFileDrop();
        WirePropertyPanel();
        WireFrameEventsSection();
        WirePlaybackControls();
        WireTimelineTransport();
        WireKeyboard();
        WireNavigation();
        WireTabBar();
        WireRecoveredDocumentBanner();
        WireUpdateAvailableBanner();

        WireframeCtrl.CommandModifier = _commandModifier;
        WireframeCtrl.InitializeServices(_selectedState, _appState, _appCommands, _events, _projectManager, _undoManager, _pendingCutState, _objectFinder, msg => ShowProblem(msg));
        PreviewCtrl.InitializeServices(_selectedState, _appState, _appCommands, _events, _projectManager, _undoManager, _thumbnailService, _pendingCutState, msg => ShowProblem(msg));
        WireframeCtrl.OpenTextureInNewTabRequested += OpenPngAsTab;
        PreviewCtrl.OpenTextureInNewTabRequested += OpenPngAsTab;
        // The sequence preview gets a selection of its own that nothing ever selects in, so its shape and sprite
        // gestures have nothing of the achx document to edit. Its own playback timer has nothing to play.
        SequencePreview.InitializeServices(new SelectedState(_projectManager), _appState, _appCommands, _events, _projectManager, _undoManager, _thumbnailService, _pendingCutState, msg => ShowProblem(msg));
        SequencePreview.PauseAutoPlayback();
        FilesPanel.Initialize(_thumbnailService, this,
            msg => ShowProblem(msg), OpenPngAsTab, CopyTextToClipboard);
        ProjectPanel.Initialize(_projectTreeThumbnailService);
        ProjectPanel.FolderRevealRequested += relativePath => RevealProjectFolderInExplorer(relativePath);
        ProjectPanel.FileRevealRequested += relativePath => RevealProjectFileInExplorer(relativePath);
        ProjectPanel.FileCopyPathRequested += relativePath => CopyProjectFilePathToClipboard(relativePath);
        ProjectPanel.FileDeleteRequested += relativePath => _ = RunGuardedAsync(() => DeleteProjectFileAsync(relativePath), "Delete");
        ProjectPanel.FileDuplicateRequested += relativePath => _ = RunGuardedAsync(() => DuplicateProjectFileAsync(relativePath), "Duplicate");
        ProjectPanel.FileConvertToAchjRequested += relativePath => _ = RunGuardedAsync(() => ConvertProjectFileToAchjAsync(relativePath), "Convert to .achj");
        ProjectPanel.FolderConvertToAchjRequested += relativePath => _ = RunGuardedAsync(() => ConvertProjectFolderToAchjAsync(relativePath), "Convert to .achj");
        // Right-clicking blank space in the tree offers "New Animation" (#908) -- same flow as
        // File > New.
        ProjectPanel.NewAnimationRequested += () => OnNewClick(null, null!);
        ProjectPanel.NewAnimationFileRequested += request => _ = RunGuardedAsync(() => CreateNewAnimationFileAsync(request), "New file");
        // On scope toggle, re-supply the current referenced-texture set so "This File" reflects
        // the live .achx instead of the snapshot cached at the last refresh.
        FilesPanel.ScopeChanged += (_, _) => RefreshFilesPanel();
        ProjectPanel.CollapsedFolders.Changed += () => StoreCollapsedFolders(
            _appSettings.CollapsedAnimationFolders, _projectManager.ProjectFolderPath, ProjectPanel.CollapsedFolders);
        FilesPanel.CollapsedFolders.Changed += () => StoreCollapsedFolders(
            _appSettings.CollapsedImageFolders, _filesPanelRoot, FilesPanel.CollapsedFolders);
        // Single click previews the file in the one reusable preview tab; double-click (or
        // editing it -- see the _undoManager.StackChanged subscription in WireTabBar) promotes
        // it to a permanent tab (#841).
        ProjectPanel.FileSelected += entry =>
        {
            // Inert on a sequence tab (BrowserClickOpensPreview false): pressing a row to drag it onto the library must not switch tabs.
            if (entry.File is DiskEditorFile diskFile && ActivePane.BrowserClickOpensPreview)
                _ = RunGuardedAsync(() => LoadAnimationFileAsync(diskFile.FullPath, asPreview: true), "Open");
        };
        ProjectPanel.FileDoubleClicked += entry =>
        {
            if (entry.File is not DiskEditorFile diskFile) return;
            var path = new FilePath(diskFile.FullPath);
            // The single click already opened and showed the file as the preview tab, unless the active pane declined it;
            // then this is the open, and it focuses the tab when the file is already open, like File > Open.
            if (_tabManager.ActiveTab?.Path == path)
            {
                _tabManager.Promote(path);
                RebuildTabStrip();
            }
            else
                _ = RunGuardedAsync(() => LoadAnimationFileAsync(diskFile.FullPath), "Open");
        };
        ProjectPanel.DragPathFor = entry => (entry.File as DiskEditorFile)?.FullPath;
        // A texture changed on disk (whichever watcher saw it): the .seqj rows that draw it re-render.
        _thumbnailService.PathInvalidated += _ =>
            Dispatcher.UIThread.InvokeAsync(() => ProjectPanel.InvalidateSequenceThumbnails());
        _pngFolderWatcher.Changed += changed =>
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                // Evict the changed PNGs so the rebuild re-decodes them (and re-renders their
                // cached Files-panel thumbnails) instead of serving the stale pre-change image.
                foreach (var (path, _) in changed)
                    _thumbnailService.InvalidatePath(path);
                RefreshFilesPanel();
            });

        _projectFolderWatcher.Changed += changes =>
            Dispatcher.UIThread.InvokeAsync(() =>
                LastProjectFolderWatcherHandledTask = HandleProjectFolderChangesAsync(changes));
        _projectFolderWatcher.Overflowed += () =>
            Dispatcher.UIThread.InvokeAsync(() =>
                LastProjectFolderWatcherHandledTask = HandleProjectFolderChangesAsync(null));

        // Touchpad scroll pans, pinch zooms, mouse wheel zooms (#1237, #1238); every canvas shares
        // the one OS-specific detector.
        if (wheelInput is not null)
        {
            foreach (IWheelInputTarget canvas in new IWheelInputTarget[] { WireframeCtrl, PreviewCtrl, PngPane })
            {
                canvas.WheelSourceDetector = wheelInput.Detector;
            }
            Activated += (_, _) => wheelInput.Attach(this);
        }

        OpenEditorWindows = () => Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.Windows.OfType<MainWindow>().ToList()
            : [this];
        Opened += OnOpened;
        // Before the settings and tabs are written, so a name typed into an open rename is kept.
        Closing += OnWindowClosing;
        AddHandler(PointerPressedEvent, OnWindowPointerPressedCommitTreeRename, RoutingStrategies.Tunnel, handledEventsToo: true);
        Closed += (_, _) =>
        {
            // Each step is isolated: an exception escaping Closed skips Avalonia's own Closed handler (the one
            // that lets the desktop lifetime shut down) and, on Windows, kills the process with a fatal
            // callback exception, so a failed cleanup must never stop the steps after it.
            // Piggyback on SaveTabsToSettings' write rather than a separate SaveSettingsFile call.
            Services.CloseCleanup.Run(
                () => _appSettings.PreviewPaneHeight = AchxEditorPane.RowDefinitions[3].Height.Value,
                () => _appSettings.SequencePreviewPaneHeight = SequenceEditorPane.RowDefinitions[2].Height.Value,
                () => _appSettings.SequenceLibraryWidth = SequenceTopGrid.ColumnDefinitions[0].Width.Value,
                () => _appSettings.SequenceTrackColumnWidth = SequenceTimeline.Viewport.ColumnWidth,
                () => _appSettings.SidebarWidth =MainContentGrid.ColumnDefinitions[0].Width.Value,
                () => _appSettings.WindowMaximized = WindowState == WindowState.Maximized,
                SaveTabsToSettings,
                // A normal close is not a crash -- clear any stray recovery file so the next
                // launch doesn't falsely report "closed unexpectedly" (#894). An OS shutdown asked nothing,
                // so the unsaved documents come back at the next launch (#2074).
                () => { if (!_closingForOsShutdown) _appCommands.HandleApplicationClosing(); },
                () => _appCommands.HotReloadWatcher.Dispose(),
                () => PreviewCtrl.Playback.FrameIndexChanged -= OnPreviewPlaybackFrameIndexChanged,
                () => PreviewCtrl.IsPlayingChanged -= UpdatePlayPauseIcon,
                // The thumbnail service owns every cached chain/timeline icon; disposing it here
                // releases them all (and the decoded source sheets) as the window tears down.
                _thumbnailService.Dispose,
                _pngFolderWatcher.Dispose,
                _projectFolderWatcher.Dispose);
        };
    }

    // ── Tab bar ───────────────────────────────────────────────────────────────

    private void WireTabBar()
    {
        _tabManager.ActiveChanged += BindWireframeCamera;
        _tabManager.ActiveChanged += _ => Dispatcher.UIThread.InvokeAsync(RebuildTabStrip);
        // Only on a change of active tab: a rebuild for any other reason (a background close, a reorder)
        // must leave the strip where the user scrolled it. A clicked tab stays put too, or its close button
        // would slide under the pointer. Background runs after the rebuild and its layout.
        _tabManager.ActiveChanged += tab =>
        {
            if (tab != _stripClickedTab)
                Dispatcher.UIThread.Post(() => _activeTabBorder?.BringIntoView(), DispatcherPriority.Background);
        };
        // Persist the open-tab session on every change (open / switch / close / reorder), not just
        // on graceful window close — a debugger Stop or crash never fires Closed and would otherwise
        // lose the session (issue #439). Called synchronously so the write lands before any kill;
        // SaveTabsToSettings only reads tab state and writes a file, touching no UI controls.
        _tabManager.TabsChanged += SaveTabsToSettings;
        _tabManager.TabsChanged += PruneTabTrees;
        // The first edit with no tab open (Add Animation, a paste) is a new document. Without its tab it would be in no
        // list, and every way out would drop it without asking (#898, #2184). Not StackChanged: opening a document raises
        // that too, before its own tab exists.
        _undoManager.CommandRan += () =>
        {
            if (_tabManager.ActiveTab is not null) return;
            _tabController.EnsureCurrentDocumentHasTab(_projectManager);
            WireframeCtrl.RememberLiveCamera(); // the document stays on screen, so its tab starts with this camera
        };
        // Any recorded edit to the active preview tab promotes it to permanent (#841) -- leaving
        // it previewable would silently discard the edit the next time a different file is
        // single-clicked in the Project tree. Guarded against the load sequence's own
        // Clear()/RestoreSnapshot() calls via _suppressPreviewPromotion.
        _undoManager.StackChanged += () =>
        {
            if (_suppressPreviewPromotion) return;
            if (_tabManager.ActiveTab is { IsPreview: true } active)
            {
                _tabManager.Promote(active.Path);
                RebuildTabStrip();
            }
        };
    }

    private void RebuildTabStrip()
    {
        TabStrip.Children.Clear();
        _activeTabBorder = null;

        var tabs = _tabManager.Tabs;
        TabBarBorder.IsVisible = tabs.Count > 0;

        foreach (var tab in tabs)
        {
            bool isActive = tab == _tabManager.ActiveTab;
            var captured = tab;

            // Tab container
            var tabBorder = new Border
            {
                Background = isActive ? ThemedBrush("BgActive") : Avalonia.Media.Brushes.Transparent,
                BorderBrush = ThemedBrush("LineBrush"),
                BorderThickness = new Avalonia.Thickness(0, 0, 1, 0),
                Padding = new Avalonia.Thickness(0),
                Cursor = new Cursor(StandardCursorType.Hand),
            };

            ToolTip.SetTip(tabBorder, tab.Path.FullPath);

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Avalonia.Thickness(8, 0, 0, 0),
            };

            var label = new TextBlock
            {
                Text = tab.DisplayName,
                FontSize = 11,
                // Preview tabs (#841) render italicized -- the standard VS Code/JetBrains cue
                // that this tab is reused by the next single click instead of staying open.
                FontStyle = tab.IsPreview ? Avalonia.Media.FontStyle.Italic : Avalonia.Media.FontStyle.Normal,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Foreground = isActive ? ThemedBrush("Ink") : ThemedBrush("InkMid"),
            };
            Grid.SetColumn(label, 0);

            var closeBtn = new Button
            {
                Content = "✕",
                FontSize = 9,
                Width = 20,
                Height = 20,
                Padding = new Avalonia.Thickness(0),
                Background = Avalonia.Media.Brushes.Transparent,
                BorderThickness = new Avalonia.Thickness(0),
                Foreground = ThemedBrush("InkMid"),
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Margin = new Avalonia.Thickness(2, 0, 2, 0),
            };
            Grid.SetColumn(closeBtn, 1);
            closeBtn.Click += (_, _) => _ = RunGuardedAsync(() => CloseTabAsync(captured), "Close Tab");

            row.Children.Add(label);
            row.Children.Add(closeBtn);
            tabBorder.Child = row;

            // Attach a single managed ContextMenu (right-click → Detach / Copy / Close).  Letting Avalonia
            // own the menu via the ContextMenu property — rather than constructing and Open()-ing a
            // fresh ContextMenu on every right-click PointerPressed — is what prevents the menus from
            // stacking and failing to dismiss (issue #472): Avalonia reuses this one instance and
            // light-dismisses it on the next click.
            var tabMenu = new ContextMenu();
            // Detaching re-opens the file in a fresh editor window; kinds that window cannot
            // load omit it (PNG viewer tabs, issue #604).
            if (PaneFor(captured).CanDetach)
                tabMenu.Items.Add(new MenuItem
                {
                    Header = "Detach to New Window",
                    Command = new RelayCommand(() => _ = RunGuardedAsync(() => DetachTabAsync(captured), "Detach")),
                });
            // Issue #881: same action as the title-bar "Open Containing Folder", but for the
            // right-clicked tab (which may not be the active one).
            tabMenu.Items.Add(new MenuItem
            {
                Header = "Open Containing Folder",
                Command = new RelayCommand(() =>
                {
                    var error = Services.ShellExplorer.RevealFile(captured.Path.FullPath);
                    if (error is not null)
                        ShowProblem($"⚠ {error}");
                }),
            });
            // Issue #546: same action as the title-bar "Copy Full Path", but for the right-clicked
            // tab (which may not be the active one).
            tabMenu.Items.Add(new MenuItem
            {
                Header = "Copy Full Path",
                Command = new RelayCommand(() => CopyTextToClipboard(captured.Path.FullPath)),
            });
            tabMenu.Items.Add(new MenuItem
            {
                Header = "Close Tab",
                Command = new RelayCommand(() => _ = RunGuardedAsync(() => CloseTabAsync(captured), "Close Tab")),
            });
            tabBorder.ContextMenu = tabMenu;

            // Pointer handling: immediate pointer-capture on press (so PointerMoved fires even
            // when the cursor moves over other tabs).  Activation is deferred to PointerReleased
            // so that RebuildTabStrip is never called while a drag is in-flight.
            // Close-button presses are excluded from capture by checking args.Source.
            tabBorder.PointerPressed += (_, args) =>
            {
                var pt = args.GetCurrentPoint(tabBorder);
                if (pt.Properties.IsLeftButtonPressed)
                {
                    // Skip close-button presses so Button.Click still fires normally.
                    if (args.Source is Button) return;

                    // Capture immediately so PointerMoved always arrives here even when the
                    // cursor moves across other tabs.  Activation happens on release.
                    args.Pointer.Capture(tabBorder);
                    _dragTab = captured;
                    _dragStartX = args.GetPosition(TabStrip).X;
                    _isDragging = false;
                    args.Handled = true;
                }
            };

            tabBorder.PointerMoved += (_, args) =>
            {
                if (_dragTab != captured) return;
                double x = args.GetPosition(TabStrip).X;
                if (!_isDragging && Math.Abs(x - _dragStartX) > 5)
                {
                    _isDragging = true;
                    tabBorder.Cursor = new Cursor(StandardCursorType.DragMove);
                    tabBorder.Opacity = 0.4;

                    // Create a floating ghost label that follows the pointer
                    _ghostBorder = new Border
                    {
                        Background = new Avalonia.Media.SolidColorBrush(EditorColors.DragLabelBackground),
                        BorderBrush = new Avalonia.Media.SolidColorBrush(EditorColors.DropIndicator),
                        BorderThickness = new Avalonia.Thickness(1),
                        CornerRadius = new Avalonia.CornerRadius(3),
                        Padding = new Avalonia.Thickness(10, 5),
                        Opacity = 0.92,
                        IsHitTestVisible = false,
                        Child = new TextBlock
                        {
                            Text = captured.DisplayName,
                            FontSize = 11,
                            Foreground = new Avalonia.Media.SolidColorBrush(EditorColors.DragLabelText),
                        },
                    };
                    var initPos = args.GetPosition(DragOverlayCanvas);
                    Canvas.SetLeft(_ghostBorder, initPos.X + 10);
                    Canvas.SetTop(_ghostBorder, initPos.Y - 18);
                    DragOverlayCanvas.Children.Add(_ghostBorder);
                }

                if (_isDragging && _ghostBorder != null)
                {
                    var pos = args.GetPosition(DragOverlayCanvas);
                    Canvas.SetLeft(_ghostBorder, pos.X + 10);
                    Canvas.SetTop(_ghostBorder, pos.Y - 18);
                }

                if (_isDragging)
                    ShowTabDropLine(x);
            };

            tabBorder.PointerReleased += (_, args) =>
            {
                var uk = args.GetCurrentPoint(tabBorder).Properties.PointerUpdateKind;

                if (uk == PointerUpdateKind.MiddleButtonReleased)
                {
                    _ = RunGuardedAsync(() => CloseTabAsync(captured), "Close Tab");
                    args.Handled = true;
                    return;
                }

                if (_dragTab != captured || uk != PointerUpdateKind.LeftButtonReleased)
                    return;

                args.Pointer.Capture(null);
                tabBorder.Cursor = new Cursor(StandardCursorType.Hand);
                tabBorder.Opacity = 1.0;

                // Remove ghost overlay
                if (_ghostBorder != null)
                {
                    DragOverlayCanvas.Children.Remove(_ghostBorder);
                    _ghostBorder = null;
                }
                RemoveTabDropLine();

                if (_isDragging)
                {
                    int targetIdx = ComputeTabIndexAt(args.GetPosition(TabStrip).X);
                    // Dragging a preview tab to reorder it is a deliberate action (#841) --
                    // promote it, or the next single click elsewhere would silently replace the
                    // tab the user just spent effort repositioning.
                    _tabManager.Promote(captured.Path);
                    _tabManager.Move(captured.Path, targetIdx);
                    RebuildTabStrip();
                }
                else
                {
                    _stripClickedTab = captured;
                    _tabSwitchInFlight = RunGuardedAsync(() => ActivateTabAsync(captured), "Open");
                    _stripClickedTab = null;
                }

                _dragTab = null;
                _isDragging = false;
            };

            TabStrip.Children.Add(tabBorder);
            if (isActive) _activeTabBorder = tabBorder;
        }
    }

    // ── Tab kinds ───────────────────────────────────────────────────────────────

    // One per TabKind; see ITabPane. The achx pane also stands for "no tab open", and is the one
    // showing when the window opens.
    private readonly AchxTabPane _achxPane;
    private readonly PngTabPane _pngPane;
    private readonly SequenceTabPane _sequencePane;

    /// <summary>Replaces the sequence preview's playback clock, so a test drives time without waiting (as <see cref="PreviewControl.SetPlaybackClock"/> does).</summary>
    internal void SetSequencePlaybackClock(TickClock clock) => _sequencePane.SetPlaybackClock(clock);

    /// <summary>Runs one sequence playback tick now, as the timer would.</summary>
    internal void TickSequencePlayback() => _sequencePane.TickPlayback();
    private ITabPane _visiblePane;

    private ITabPane PaneFor(TabKind kind) => kind switch
    {
        TabKind.Png => _pngPane,
        TabKind.Sequence => _sequencePane,
        _ => _achxPane,
    };

    private ITabPane PaneFor(TabEntry? tab) => tab is null ? _achxPane : PaneFor(tab.Kind);

    private ITabPane ActivePane => PaneFor(_tabManager.ActiveTab);

    /// <summary>Hides the visible kind's pane and shows <paramref name="pane"/>. No-op when it is already showing.</summary>
    private void ShowPane(ITabPane pane)
    {
        if (pane == _visiblePane) return;
        _visiblePane.Hide();
        _visiblePane = pane;
        pane.Show();
        UpdateDocumentMenuItems();
        RefreshShortcutsPanel();
    }

    /// <summary>
    /// Snapshots the active tab before another one replaces it, and returns it for <see cref="ShowActiveTabAsync"/>.
    /// </summary>
    private TabEntry? CaptureLeavingActiveTab()
    {
        if (_tabManager.ActiveTab is { } leaving)
            PaneFor(leaving).CaptureLeaving(leaving);
        return _tabManager.ActiveTab;
    }

    /// <summary>
    /// Every change of active tab that has to load ends here, so the tab in front is always the document the editor
    /// holds: loads <see cref="TabManager.ActiveTab"/>, drops it when it does not load, and goes on with the tab the
    /// manager falls back to. With no tab left the editor is empty. Returns whether the tab that was active on entry
    /// is the one showing.
    /// </summary>
    /// <param name="live">
    /// The tab whose content the editor still holds (the one being left), or null when that tab closed. A failed load
    /// leaves it live, so it is never dropped, and falling back to it needs no load.
    /// </param>
    private async Task<bool> ShowActiveTabAsync(TabEntry? live = null, TabLoad load = TabLoad.Switch)
    {
        bool fellBack = false;
        while (_tabManager.ActiveTab is { } tab)
        {
            if (fellBack && tab == live && PaneFor(tab) == _visiblePane)
            {
                FollowActiveTab(tab);
                return false;
            }
            if (await ShowTabAsync(tab, load) || tab == live)
            {
                if (tab == _tabManager.ActiveTab) return !fellBack;
                // A file opened while the load asked something (handed over by a second instance) is now the one in front.
                live = tab;
            }
            else
                _tabManager.Close(tab.Path);
            fellBack = true;
        }
        ResetToNoTabsOpen();
        return false;
    }

    /// <summary>
    /// Shows <paramref name="tab"/>, already active in <see cref="_tabManager"/>, in its kind's pane
    /// and loads its content. Returns false when the content could not be loaded.
    /// Only <see cref="ShowActiveTabAsync"/> calls it.
    /// </summary>
    private async Task<bool> ShowTabAsync(TabEntry tab, TabLoad load)
    {
        var pane = PaneFor(tab);
        ShowPane(pane);
        bool loaded = await pane.LoadAsync(tab, load);
        FollowActiveTab(tab);
        return loaded;
    }

    /// <summary>Brings the Project panel selection, tab strip, title and status bar in line with the active <paramref name="tab"/>.</summary>
    private void FollowActiveTab(TabEntry tab)
    {
        SyncProjectPanelSelectionTo(tab);
        RebuildTabStrip();
        UpdateTitle();
        UpdateStatusBar();
    }

    /// <summary>
    /// Opens <paramref name="path"/> as a tab of a kind other than achx (a .png or .seqj), or focuses
    /// it if already open. Keeps the achx document as a background tab, as File &gt; Open does. A file
    /// that fails to load takes its tab back with it.
    /// </summary>
    /// <param name="asPreview">Opens it in the reusable preview tab, as a single click in the Project panel does.</param>
    private async Task OpenNonDocumentTabAsync(string path, bool asPreview = false)
    {
        var leaving = CaptureLeavingActiveTab();
        var filePath = new FilePath(path);
        if (asPreview) _tabManager.OpenPreview(filePath);
        else _tabManager.OpenOrFocus(filePath);
        bool shown = await ShowActiveTabAsync(leaving);
        // An achx records itself through CurrentFileChanged; a sequence file raises no such event. A .png is a viewer,
        // not a document to come back to, so it stays out of the list.
        if (shown && TabEntry.ResolveKind(filePath) == TabKind.Sequence)
            RecordRecentFile(path);
    }

    /// <summary>Puts <paramref name="path"/> at the top of File &gt; Open Recent and saves the list.</summary>
    private void RecordRecentFile(string path)
    {
        _appSettings.AddFile(new FilePath(path));
        SaveSettingsFile();
        RefreshRecentFiles();
    }

    /// <summary>
    /// Opens <paramref name="path"/> (a .png) as a viewer tab (issue #604), or focuses it if
    /// already open. Called from the Files panel on double-click.
    /// </summary>
    public void OpenPngAsTab(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        _ = RunGuardedAsync(() => OpenNonDocumentTabAsync(path), "Open");
    }

    // Lets tests await both background operations a PNG tab kicks off (history load + texture decode)
    // before deleting the temp dir they read from — otherwise cleanup races the live git/file handles.
    internal Task WhenPngTabLoaded() => Task.WhenAll(_blameLoadInFlight, _pngPane.TextureLoadInFlight);

    /// <summary>
    /// Keeps the Project list's selection following whichever tab just became active (#910) --
    /// the tab strip is otherwise the only way to switch tabs without the Project list itself
    /// having caused it. Tabs with no Project-list row (PNG, untitled) clear the selection
    /// instead of leaving a stale highlight.
    /// </summary>
    private void SyncProjectPanelSelectionTo(TabEntry tab)
    {
        var entry = PaneFor(tab).HasProjectPanelRow(tab)
            ? FindProjectPanelEntry(ProjectPanel.TreeRoots, tab.Path.FullPath)
            : null;
        ProjectPanel.SyncSelectionToActiveFile(entry);
    }

    // The switch a tab-strip click starts keeps loading after the click returns (a tab that has to reload from disk,
    // then its undo history is restored), so tests await it here instead of reading state mid-switch.
    private Task _tabSwitchInFlight = Task.CompletedTask;

    internal Task WhenTabSwitchSettled() => _tabSwitchInFlight;

    private async Task ActivateTabAsync(TabEntry tab)
    {
        if (tab == _tabManager.ActiveTab) return;

        // Every tab switch the user makes (strip click, Go to Definition) is a history entry; Back and Forward
        // suppress it.
        using var navigation = _navigation.BeginUserAction();

        // A pending cut deliberately survives a tab switch (#1026) -- paste on a different tab
        // completes it as a cross-tab move; ResolveCompletion decides staleness lazily at paste
        // time, so this is no longer a "just tidy up the highlight" clear.

        var leaving = CaptureLeavingActiveTab();
        _tabManager.Activate(tab.Path);
        // A tab that was restored but never opened, or whose file changed on disk, loads now.
        await ShowActiveTabAsync(leaving);
    }

    private void ActivateUntitledTabContent(TabEntry tab)
    {
        // ResetToBlankDocument (#1147) clears any native-tsx/texture-size/ReferencedPngs state
        // the previously-active tab left behind -- an untitled tab is never a tsx project, so
        // switching to one must not keep reporting IsNativeTsxProject true.
        _projectManager.ResetToBlankDocument();
        // See the comment in ActivateTabAsync (#1026) -- a pending cut survives this switch too.
        if (tab.CachedEditorModel is not null)
            _projectManager.AnimationChainListSave = tab.CachedEditorModel;
        RestoreGuides(tab);
        _appCommands.RestoreTabSelection(tab);
        _undoManager.Clear();
        if (tab.UndoSnapshot != null)
            _undoManager.RestoreSnapshot(tab.UndoSnapshot);
        RefreshTreeView();
        UpdateTitle();
        UpdateStatusBar();
    }

    private void SyncTabCacheFromEditor(string? path)
    {
        TabEntry? tab = path != null
            ? _tabManager.Tabs.FirstOrDefault(t => t.Path == new FilePath(path))
            : _tabManager.ActiveTab;
        // EditorProjectModelChanged is handled via Dispatcher.UIThread.InvokeAsync (#1038), so by
        // the time this runs the live document may have already moved on to a different tab (e.g.
        // two documents loaded back-to-back during startup, before the dispatcher catches up).
        // CaptureTabEditorState always captures whatever is *currently* live -- only safe when
        // `tab` is still the active one, or it silently poisons `tab`'s cache with someone else's
        // content, which a later cache-hit reactivation then serves back as if it were `tab`'s own.
        if (tab != null && tab == _tabManager.ActiveTab)
            _appCommands.CaptureTabEditorState(tab);
    }

    /// <summary>
    /// Opens <paramref name="filePath"/> as a new tab (or focuses it if already open).
    /// Called from <see cref="App"/> when the single-instance server receives a path from
    /// a second process.
    /// </summary>
    public async Task OpenFileAsTab(string filePath) => await LoadAnimationFileAsync(filePath);

    /// <summary>
    /// Restores the window if minimized and requests OS focus. Called from <see cref="App"/>
    /// alongside <see cref="OpenFileAsTab"/> when a second process hands off a file path over
    /// the single-instance pipe (issue #1009) -- without this, the file opens as a new tab but
    /// the window stays behind whatever else has focus.
    /// </summary>
    public void BringToForeground()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>
    /// Closes <paramref name="tab"/> once its kind agrees (<see cref="ITabPane.PrepareCloseAsync"/>:
    /// an untitled tab with content prompts to save, #928). Discarding falls through to
    /// <see cref="CloseTabCoreAsync"/>, which is what clears the crash-recovery file (#927).
    /// </summary>
    private bool _closeConfirmed;
    private bool _confirmingClose;
    private bool _closingForOsShutdown;

    /// <summary>
    /// Closing the window with a tab whose last save failed, or an Untitled tab with content, would drop its edits, so it asks first, once per such tab
    /// (the window-level counterpart of <see cref="ITabPane.PrepareCloseAsync"/>).
    /// </summary>
    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        // Before the settings and tabs are written, so what is typed is kept.
        SettleBeforeLeaving();
        _closingForOsShutdown = e.CloseReason == WindowCloseReason.OSShutdown;
        if (_closeConfirmed || _closingForOsShutdown
            || !(_sequencePane.HasUnsavedEdits || _achxPane.HasUnsavedEdits)) return;

        e.Cancel = true;
        _ = RunGuardedAsync(() => ConfirmWindowCloseAsync(), "Close");
    }

    private async Task ConfirmWindowCloseAsync()
    {
        if (!await ConfirmUnsavedEditsAsync()) return;
        _closeConfirmed = true;
        Close();
    }

    /// <summary>Asks about every tab whose edits no file has. Returns false when the user cancelled, or is being asked already.</summary>
    private async Task<bool> ConfirmUnsavedEditsAsync()
    {
        if (_confirmingClose) return false;
        _confirmingClose = true;
        try
        {
            return await _sequencePane.ConfirmWindowCloseAsync() && await _achxPane.ConfirmWindowCloseAsync();
        }
        finally
        {
            _confirmingClose = false;
        }
    }

    /// <summary>Closes the window without the unsaved-edits prompt. For tests that end with a failed save on purpose.</summary>
    internal void CloseWithoutPrompt()
    {
        _closeConfirmed = true;
        Close();
    }

    private bool IsOpenInTabOtherThan(TabEntry? own, string path) =>
        _tabManager.Tabs.Any(tab => tab != own && tab.Path == new FilePath(path));

    private async Task CloseTabAsync(TabEntry tab)
    {
        // Closing the active tab moves the user to another one, which is a history entry.
        using var navigation = _navigation.BeginUserAction();
        var toClose = await PrepareCloseAsync(tab);
        if (toClose is not null)
            await CloseTabCoreAsync(toClose);
    }

    // What is typed is part of the document that is asked about, saved or dropped.
    private Task<TabEntry?> PrepareCloseAsync(TabEntry tab)
    {
        SettleBeforeLeaving();
        return PaneFor(tab).PrepareCloseAsync(tab);
    }

    private async Task CloseTabCoreAsync(TabEntry tab)
    {
        PaneFor(tab).Closing(tab);
        bool wasActive = tab == _tabManager.ActiveTab;
        _tabManager.Close(tab.Path);
        // A front tab that stays is the live document; showing it again would load it over its own unsaved edits.
        if (wasActive)
            await ShowActiveTabAsync();
        else
            RebuildTabStrip();
    }

    /// <summary>
    /// Returns the editor to its startup-empty state: no document, no selection, no undo history.
    /// Called whenever the last open tab goes away, whether by closing it (<see cref="CloseTabCoreAsync"/>)
    /// or because it failed to load and was dropped (<see cref="ShowActiveTabAsync"/>).
    /// </summary>
    private void ResetToNoTabsOpen()
    {
        // ResetToBlankDocument (#1147) also clears any native-tsx/texture-size/ReferencedPngs
        // state the last tab left behind.
        ShowPane(_achxPane);
        ShowTree(_noTabTree);
        _projectManager.ResetToBlankDocument();
        _selectedState.Reset();
        _undoManager.Clear();
        ClearWireframeTexture();
        RestoreGuides(null);
        ProjectPanel.SyncSelectionToActiveFile(null);
        RefreshTreeView();
        RefreshFilesPanel();
        UpdateTitle();
        UpdateStatusBar();
    }

    /// <summary>
    /// Blanks the wireframe when no document is open (#1214). RefreshAll deliberately keeps the
    /// last texture when nothing is selected, so a new or empty document can seed its first frame
    /// from it (#618). With no document open that leftover texture only looks like live content.
    /// </summary>
    private void ClearWireframeTexture() => WireframeCtrl.LoadTexture(null);

    private void SaveTabsToSettings()
    {
        // Exclude unsaved (sentinel) Untitled tabs — they have no on-disk path to restore.
        _appSettings.OpenTabPaths = _tabManager.OpenTabPaths
            .Where(p => !TabManager.IsUntitledSentinel(p))
            .ToList();
        _appSettings.ActiveTabPath = IsUntitledTab(_tabManager.ActiveTab)
            ? null
            : _tabManager.ActiveTab?.Path.FullPath;
        SaveSettingsFile();
    }

    private async Task RestoreTabsAsync()
    {
        if (_appSettings.OpenTabPaths.Count == 0) return;

        // Filter to paths that still exist on disk
        var valid = _appSettings.OpenTabPaths
            .Where(p => File.Exists(p))
            .ToList();
        if (valid.Count == 0) return;

        _tabManager.RestoreFrom(valid, _appSettings.ActiveTabPath);
        RebuildTabStrip();

        // Load the active tab directly — bypassing LoadAnimationFileAsync avoids the early-return
        // in that method (OpenOrFocus would return Focused for a tab that RestoreFrom already
        // registered, skipping the actual file load).
        // A file that no longer opens (missing texture, declined UV conversion, unreadable file) is dropped there.
        await ShowActiveTabAsync(load: TabLoad.Restore);
    }

    // ── Startup ───────────────────────────────────────────────────────────────

    /// <summary>
    /// A window Detach to New Window made. The session (the tabs, project folder and unsaved documents the next launch
    /// opens) is the first window's: this one neither restores nor saves it.
    /// </summary>
    internal bool IsDetached { get; set; }

    /// <summary>The file the editor was started with (a double-click in Explorer), or null. Tests set it before the window opens.</summary>
    internal string? LaunchFile { get; set; } = Services.LaunchFile.FromArguments(Environment.GetCommandLineArgs().Skip(1).ToArray());

    private void OnOpened(object? sender, EventArgs e)
    {
        _ = RunGuardedAsync(() => HandleStartupAsync(), "Startup");
    }

    private async Task HandleStartupAsync()
    {
        if (MemoryProbeOptions.TryParse(Environment.GetCommandLineArgs(), out var probeOptions))
        {
            // The probe measures what loading a project costs, so it has to start from a window
            // with nothing restored — skip recovery, the CLI file, and saved tabs entirely.
            _projectManager.AnimationChainListSave = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
            await new MemoryProbeRunner(this, probeOptions!).RunAsync();

            // Exit hard rather than Close(): the Closed handler persists recent files and open
            // tabs, and a probe run must not overwrite the developer's real settings.
            Environment.Exit(0);
        }

        if (IsDetached)
            _projectManager.AnimationChainListSave = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        else
            await RestoreSessionAsync();

        RefreshFilesPanel();
        _ = RunGuardedAsync(() => RunStartupUpdateDownloadAsync(), "Update");
    }

    /// <summary>
    /// What a start of the editor opens: the tabs of the last session, the documents a crash left unsaved, the file it was
    /// started with in front of them, and the project folder.
    /// </summary>
    private async Task RestoreSessionAsync()
    {
        // Each step is guarded on its own: one that fails says so and the rest still run (#2085).
        // The tabs first: they replace whatever is open. A recovered document never replaces them either (#1020).
        _projectManager.AnimationChainListSave = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        await RunGuardedAsync(RestoreTabsAsync, "Restoring the open tabs");
        await RestoreRecoveredDocumentsAsync();
        if (LaunchFile is { } file)
            await RunGuardedAsync(() => LoadAnimationFileAsync(file), "Open");

        // Independent of the steps above -- the Project tab tree isn't tied to which
        // document tab is open (#772).
        if (_appSettings.LastProjectFolderPath is { } lastProjectFolder && Directory.Exists(lastProjectFolder))
            await RunGuardedAsync(() => LoadAndPersistProjectFolderAsync(lastProjectFolder, selectSidebarTab: false), "Open Project Folder");

        // Whichever step above set the active tab (RestoreTabsAsync, the recovered document, the
        // launch file, or none of them) did so directly rather than through
        // ActivateTabAsync, so it never synced the Project list's own selection (#910
        // follow-up) -- do it once here, now the tree is populated.
        if (_tabManager.ActiveTab is { } activeTab)
            SyncProjectPanelSelectionTo(activeTab);
    }

    /// <summary>
    /// Opens each document a crash left a recovery file of (<see cref="IIoManager.WriteRecoveryFile"/>) as an unsaved
    /// document, the one edited last in front. There is deliberately no "delete permanently?" prompt: the old modal made
    /// that call from memory, before the user could see what was in the file (#1020). Closing the tab discards it.
    /// </summary>
    private async Task RestoreRecoveredDocumentsAsync()
    {
        foreach (string path in _ioManager.FindRecoveryFiles())
            await RunGuardedAsync(() => { RestoreRecoveredDocument(path); return Task.CompletedTask; }, "Recovering an unsaved document");
        UpdateRecoveredDocumentBanner();
    }

    private void RestoreRecoveredDocument(string recoveryFile)
    {
        if (_ioManager.TryReadRecoveryFile(recoveryFile) is not { } recovered) return;
        if (recovered.AnimationChains.Count == 0)
        {
            _ioManager.DeleteRecoveryFile(recovered);
            return;
        }
        CaptureLeavingActiveTab();
        OpenAsNewUnsavedDocument(recovered, recovered.AnimationChains.FirstOrDefault());
        _tabManager.ActiveTab!.IsRecoveredDocument = true;
    }

    // ── Recovered-document banner ─────────────────────────────────────────────

    /// <summary>
    /// The banner describes the recovered tab, so it follows that tab instead of having its own
    /// dismiss button: shown while it is active, gone once it is closed or saved to a path
    /// (<see cref="TabEntry.IsRecoveredDocument"/>). <see cref="TabManager.TabsChanged"/> covers
    /// every one of those, including the Save As rename, which raises no ActiveChanged.
    /// </summary>
    private void WireRecoveredDocumentBanner() =>
        _tabManager.TabsChanged += UpdateRecoveredDocumentBanner;

    private void UpdateRecoveredDocumentBanner() =>
        RecoveredDocumentBanner.IsVisible = _tabManager.ActiveTab?.IsRecoveredDocument == true;

    // ── Automatic-update banner (issue #982) ──────────────────────────────────

    private void WireUpdateAvailableBanner()
    {
        RestartForUpdateBtn.Click += (_, _) => _ = RunGuardedAsync(() => RestartToApplyUpdateAsync(), "Restart");
        RetryUpdateBtn.Click += (_, _) => _ = RunGuardedAsync(() => RunStartupUpdateDownloadAsync(), "Update");
    }

    /// <summary>
    /// Applies a downloaded update and restarts. Shared by the persistent banner's Restart
    /// button and the About dialog's (issue #1033) — one restart action, not a copy per surface.
    /// It ends the process, so every window first asks what closing it asks (#2074).
    /// </summary>
    private async Task RestartToApplyUpdateAsync()
    {
        try
        {
            var windows = OpenEditorWindows();
            foreach (var window in windows)
            {
                window.SettleBeforeLeaving();
                if (!await window.ConfirmUnsavedEditsAsync()) return;
            }
            foreach (var window in windows)
            {
                window.SaveTabsToSettings();
                window._appCommands.HandleApplicationClosing();
            }
            try
            {
                _applicationUpdater.ApplyUpdateAndRestart();
            }
            finally
            {
                // Still here: it did not restart, and the documents are still open.
                foreach (var window in windows)
                    window._achxPane.WriteRecoveryFiles();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Update restart failed.", ex);
            ShowUpdateDownloadFailure("The update is ready, but restarting to install it failed. Please try again.");
        }
    }

    /// <summary>The editor windows of this process. Tests, which have no desktop lifetime, replace it.</summary>
    internal Func<IReadOnlyList<MainWindow>> OpenEditorWindows { get; set; }

    private void ShowUpdateDownloadFailure(string message)
    {
        UpdateAvailableBannerText.Text = message;
        RestartForUpdateBtn.IsVisible = false;
        RetryUpdateBtn.IsVisible = true;
        UpdateAvailableBanner.IsVisible = true;
    }

    private void ShowUpdateDownloadProgress(int percent)
    {
        if (_updateCheckInFlight is null)
            return;

        UpdateAvailableBannerText.Text = $"Downloading AnimationEditor update ({percent}%)…";
        RestartForUpdateBtn.IsVisible = false;
        RetryUpdateBtn.IsVisible = false;
        UpdateAvailableBanner.IsVisible = true;
    }

    // ── AppCommands wiring ────────────────────────────────────────────────────

    private void WireAppCommands()
    {
        _appCommands.DoOnUiThread = action => Dispatcher.UIThread.InvokeAsync(action);
        _appCommands.ConfirmAsync = ShowConfirmDialogAsync;
        _appCommands.PromptStringAsync = ShowStringInputDialogAsync;
        ShowSaveDiscardCancelDialogAsync = ShowSaveDiscardCancelDialogAsyncCore;

        // File dialog service
        _appCommands.FileDialogService = new Services.AvaloniaFileDialogService(this);
        _appCommands.LoadFailed += (path, ex) =>
            Dispatcher.UIThread.InvokeAsync(() => ShowLoadFailedDialogAsync(path, ex));

        _appCommands.HotReloadFailed += (path, reason) =>
            Dispatcher.UIThread.InvokeAsync(() =>
                ShowProblem($"⚠ Reload skipped for '{Path.GetFileName(path)}': {reason} Saving to it is paused until it reloads."));

        _appCommands.EditorProjectModelChanged += path =>
            LastEditorProjectModelChangedTask = Dispatcher.UIThread.InvokeAsync(async () =>
            {
                // A pending cut deliberately survives this (#1026) -- see ActivateTabAsync.
                SyncTabCacheFromEditor(path);
                await InvalidateProjectPanelThumbnailIfTrackedAsync(path);
            });

        _pendingCutState.Changed += () =>
            Dispatcher.UIThread.InvokeAsync(SyncPendingCutHighlights);

        // Tree events — fully wired (WireTreeView connects these after tree is constructed)
        _appCommands.RefreshTreeViewRequested           += () => Dispatcher.UIThread.InvokeAsync(RefreshTreeView);
        _appCommands.RebuildTreeViewRequested           += expandedChainNames => Dispatcher.UIThread.InvokeAsync(() => RebuildTreeView(expandedChainNames));
        // Raised when another document comes to the front, before its companion file, whose guides win, is applied.
        _appCommands.RebuildTreeViewRequested           += _ => RestoreGuides(_tabManager.ActiveTab);
        _appCommands.RefreshChainNodeRequested          += c  => Dispatcher.UIThread.InvokeAsync(() => RefreshChainNode(c));
        _appCommands.RefreshFrameNodeRequested          += f  => Dispatcher.UIThread.InvokeAsync(() => RefreshFrameNode(f));
        // Background runs after the dispatched tree refresh and its layout pass, so the moved row is at its new place.
        _events.TreeReordered += () => Dispatcher.UIThread.Post(RevealSelectedTreeRow, DispatcherPriority.Background);
        _appCommands.RefreshAnimationFrameDisplayRequested += () => PreviewCtrl.InvalidateVisual();
        // RefreshWireframeRequested is handled by WireframeControl directly

        _events.CurrentFileChanged     += path =>
        {
            // Capture the promotion candidate synchronously, at raise time. The continuation
            // below is queued, and whichever tab is active by the time it runs is not
            // necessarily the one this file was loaded into -- startup opens a crash-recovered
            // document immediately after a restored tab's load raises this, and the queued
            // continuation would otherwise rename the recovered tab to the restored file.
            var toPromote = _tabManager.ActiveTab;
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                RecordRecentFile(path);
                UpdateTitle();
                UpdateStatusBar();
                RefreshFilesPanel();
                SyncGridControlsToProject();

                // If that tab was an Untitled sentinel, promote it to the real file path.
                if (toPromote != null && IsUntitledTab(toPromote))
                {
                    _tabManager.Rename(toPromote.Path, new FilePath(path));
                    RebuildTabStrip();
                }
            });
        };
        // Save As on a file-backed tab: the document now lives at the new path (auto-save writes
        // there), so the tab follows it; otherwise the strip keeps naming the old file and a later
        // open of that file focuses this tab's foreign content. An Untitled tab is promoted by the
        // CurrentFileChanged handler above instead, and a path another tab holds is left alone.
        _appCommands.SaveAsCompleted += path =>
        {
            var savedFrom = _tabManager.ActiveTab;
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                var newPath = new FilePath(path);
                if (savedFrom is { Kind: TabKind.Achx } && !IsUntitledTab(savedFrom) && savedFrom.Path != newPath
                    && !_tabManager.Tabs.Any(tab => tab.Path == newPath))
                {
                    _tabManager.Rename(savedFrom.Path, newPath);
                    RebuildTabStrip();
                }
                // The texture names are relative to the new folder.
                RefreshPropertyPanel();
            });
        };
        _events.AvailableTexturesChanged += () => Dispatcher.UIThread.InvokeAsync(RefreshTextureCombo);

        _undoManager.StackChanged         += () => Dispatcher.UIThread.InvokeAsync(UpdateStatusBar);
        _events.AnimationChainsChanged    += HandleAnimationChainsChanged;
        _selectedState.SelectionChanged   += HandleSelectionChanged;

        _appCommands.ItemsDeleted += label =>
        {
            _toastDeletion = _undoManager.UndoHistory.LastOrDefault();
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (IsToastDeletionLast()) ShowItemDeleted(label);
            });
        };
        _undoManager.StackChanged += HideStaleDeletedToast;
        _tabManager.TabsChanged   += HideStaleDeletedToast;

        _appCommands.ChainNamesRemoved += removed => WarnAboutBrokenSequences(_projectManager.FileName, removed);

        _appCommands.ExportCompleted += (path, warnings) =>
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                var name = System.IO.Path.GetFileName(path);
                ShowInfo(warnings.Count == 0
                    ? $"Exported {name}"
                    : $"Exported {name} — {string.Join(" ", warnings)}");
            });

        _appCommands.SaveCompletedWithWarnings += (path, warnings) =>
            Dispatcher.UIThread.InvokeAsync(() =>
                ShowProblem($"Saved {new FilePath(path).NoPath}, but {(new FilePath(path).Extension == "tsx" ? "not every change applied" : "not everything is kept")}"
                    + $" — {string.Join(" ", warnings)}"));
        _appCommands.IsPathOpenInAnotherTab = path => IsOpenInTabOtherThan(_tabManager.ActiveTab, path);
        _appCommands.IsDocumentTabInFront = IsDocumentTabInFront;
        _appCommands.SaveAsRefused += message => Dispatcher.UIThread.InvokeAsync(() => ShowProblem(message));
        _appCommands.SaveFailed += message =>
            Dispatcher.UIThread.InvokeAsync(() => ShowProblem($"{AutoSaveFailedPrefix}{message}"));
        _appCommands.InfoRaised += message => Dispatcher.UIThread.InvokeAsync(() => ShowInfo(message));

        Notifications.WireUndo(UndoToastDeletion);

        // Wire hot reload watcher
        _appCommands.HotReloadWatcher = new HotReloadWatcher();
        _appCommands.WireHotReloadWatcher();

        _events.PngChangedOnDisk += path =>
            Dispatcher.UIThread.InvokeAsync(() => OnPngChangedOnDisk(path));
        _events.AchxDeletedOnDisk += path =>
            Dispatcher.UIThread.InvokeAsync(() =>
                ShowInfo($"'{System.IO.Path.GetFileName(path)}' was deleted from disk."));
        _events.AchxReloadedFromDisk += _ => CancelAchxDrags();
        _events.AchxReloadedFromDisk += path =>
            Dispatcher.UIThread.InvokeAsync(() =>
                ShowInfo($"Reloaded {System.IO.Path.GetFileName(path)}"));

        _ioManager.SettingsLoaded += s =>
        {
            // The wireframe camera has one owner, the active tab's CameraMemory: the file only seeds a tab that has
            // never been shown (a reload from disk keeps the camera it has), and the texture load picks it up.
            WireframeCtrl.CameraMemory.Seed(new TextureCamera(
                s.WireframePanX,
                s.WireframePanY,
                Math.Clamp(s.WireframeZoomPercent / 100f, CanvasTransform.MinZoom, CanvasTransform.MaxZoom)));
            // The preview has no texture swap to fight, so it takes its camera and guides in the same turn as the
            // document: the wireframe's texture load saves the companion.
            if (Dispatcher.UIThread.CheckAccess())
                ApplyCompanionPreview(s);
            Dispatcher.UIThread.InvokeAsync(() => ApplyCompanionSettings(s));
        };
    }

    /// <summary>
    /// Points the wireframe at <paramref name="tab"/>'s camera memory, first filing the camera on screen under the
    /// tab it belongs to. Called whenever a tab becomes active, before its document loads.
    /// </summary>
    private void BindWireframeCamera(TabEntry? tab)
    {
        if (tab is null || ReferenceEquals(WireframeCtrl.CameraMemory, tab.CameraMemory)) return;
        WireframeCtrl.RememberLiveCamera();
        WireframeCtrl.CameraMemory = tab.CameraMemory;
    }

    // ── Wireframe toolbar wiring ──────────────────────────────────────────────

    private bool _suppressModeToggle;

    private void WireWireframeToolbar()
    {
        TextureCombo.SelectionChanged += OnTextureComboChanged;
        MoveModeToggle.IsCheckedChanged += OnMoveModeToggled;
        MagicWandToggle.IsCheckedChanged += OnMagicWandToggled;
        ToolTip.SetTip(MagicWandToggle,
            $"Magic Wand mode — hover to preview region; double-click to apply; {_commandModifier.DisplayName}+click to add new frame");
        SnapToGridCheck.IsCheckedChanged += OnSnapToGridChanged;
        GridSizeInput.Value = 16m;
        GridSizeInput.ValueChanged += (_, _) => ApplyGridSize();
        WireframeZoom.Attach(WireframeCtrl);

        // Default to Move mode
        MoveModeToggle.IsChecked = true;
        WireframeCtrl.IsMagicWandMode = false;

        // Apply initial grid state
        WireframeCtrl.SetGrid(false, 16);
    }

    private void OnTextureComboChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressTextureComboChanged) return;
        if (TextureCombo.SelectedItem is not string absolutePath) return;

        var frames = InspectorFrames();
        if (frames.Count == 0)
        {
            WireframeCtrl.LoadTexture(absolutePath);
            return;
        }

        if (frames.All(IsFrameLocked))
        {
            ShowLocked(_objectFinder.GetAnimationChainContaining(frames[0])!);
            SyncTextureCombo();
            return;
        }

        var result = FrameTextureEdit.SetResolved(_projectManager, _appCommands, frames, absolutePath, _fileProbe);
        if (result.Success) WireframeCtrl.LoadTexture(absolutePath);
        ReportTextureResult(result);
        if (!result.Success) SyncTextureCombo();   // the list goes back to the image the frame kept
    }

    private void OnMoveModeToggled(object? sender, RoutedEventArgs e)
    {
        if (_suppressModeToggle) return;

        // Move can't be toggled off directly — clicking it again while it's already
        // the active mode has no effect, matching a radio group's behavior.
        if (MoveModeToggle.IsChecked != true)
        {
            MoveModeToggle.IsChecked = true;
            return;
        }

        _suppressModeToggle = true;
        MagicWandToggle.IsChecked = false;
        _suppressModeToggle = false;
        WireframeCtrl.IsMagicWandMode = false;
    }

    private void OnMagicWandToggled(object? sender, RoutedEventArgs e)
    {
        if (_suppressModeToggle) return;

        // Toggling Magic Wand off falls back to Move mode rather than leaving both
        // toolbar toggles unchecked with IsMagicWandMode stuck on (issue #575).
        if (MagicWandToggle.IsChecked != true)
        {
            MoveModeToggle.IsChecked = true;
            return;
        }

        _suppressModeToggle = true;
        MoveModeToggle.IsChecked = false;
        _suppressModeToggle = false;
        WireframeCtrl.IsMagicWandMode = true;
    }

    private void OnSnapToGridChanged(object? sender, RoutedEventArgs e)
    {
        // A native tsx project's grid can't be turned off (issue #1140) -- revert the uncheck.
        if (_projectManager.IsNativeTsxProject && SnapToGridCheck.IsChecked != true)
        {
            SnapToGridCheck.IsChecked = true;
            return;
        }

        WireframeCtrl.SetGrid(SnapToGridCheck.IsChecked == true, CurrentGrid());
        SaveCompanionFile();
    }

    private int GetGridSizeFromInput() => (int)(GridSizeInput.Value ?? 16m);

    /// <summary>The grid the wireframe should snap to: a native tsx project's own tile grid
    /// (margin/spacing included), else the toolbar's plain square size.</summary>
    private TileGrid CurrentGrid() => _projectManager.TsxTileGrid ?? TileGrid.Uniform(GetGridSizeFromInput());

    /// <summary>
    /// A native tsx project's grid is fixed to the tsx's own tile grid (tile size, margin,
    /// spacing), not user-configurable (issue #1140): sets the toolbar grid controls to match and
    /// turns snap-to-grid on. Any further edit to the size is reverted by <see
    /// cref="ApplyGridSize"/>. Deliberately doesn't touch <see
    /// cref="Avalonia.Controls.Control.IsEnabled"/> on either control -- GridSizeInput's IsEnabled
    /// is XAML-bound to SnapToGridCheck.IsChecked, and setting it directly here would permanently
    /// replace that binding with a local value (Avalonia clears an active binding when its target
    /// property is set imperatively), breaking the enable/disable-by-checkbox behavior for every
    /// achx/achj project opened afterward. The toolbar's single size box shows the tile width; the
    /// wireframe gets the full grid, so a non-square tile, margin, and spacing all snap correctly
    /// even though the box can't display them.
    /// </summary>
    private void SyncGridControlsToProject()
    {
        if (_projectManager.IsNativeTsxProject && _projectManager.TsxTileGrid is { } tileGrid)
        {
            GridSizeInput.Value = tileGrid.CellWidth;
            SnapToGridCheck.IsChecked = true;
            WireframeCtrl.SetGrid(true, tileGrid);
        }
    }

    private void ApplyGridSize()
    {
        // A native tsx project's grid is fixed to the tsx's own tile grid (issue #1140) -- revert
        // any edit rather than applying it.
        if (_projectManager.IsNativeTsxProject && _projectManager.TsxTileGrid is { } lockedGrid
            && GetGridSizeFromInput() != lockedGrid.CellWidth)
        {
            GridSizeInput.Value = lockedGrid.CellWidth;
            return;
        }

        if (SnapToGridCheck.IsChecked == true)
            WireframeCtrl.SetGrid(true, CurrentGrid());
        SaveCompanionFile();
    }

    // ── WireframeControl event wiring ─────────────────────────────────────────

    private void WireWireframeControl()
    {
        WireframeCtrl.FrameRegionChanged     += OnFrameRegionChanged;
        WireframeCtrl.ChainRegionChanged     += OnChainRegionChanged;
        WireframeCtrl.FrameLiveUpdated       += OnFrameLiveUpdated;
        WireframeCtrl.FrameCreatedFromRegion += OnFrameCreatedFromRegion;
        // An image too big to decode (#1552); every texture load path raises it, so no call site checks.
        WireframeCtrl.TextureLoadError += message => ShowProblem(message);
        PngPane.TextureLoadError += message => ShowProblem(message);
        // Same apply path the ANIMATIONS tree's PNG drop uses (issue #560).
        WireframeCtrl.HandlePngDrop          = HandlePngDropAsync;
        // "Add Frame" (menu/button, no explicit texture) falls back to whatever the canvas is
        // currently showing when the document has nothing else to offer. A missing texture shows
        // nothing and has no size, so a frame given it would be one pixel once its file appears.
        _appCommands.CanvasDefaultTexturePath = () =>
        {
            var texPath = WireframeCtrl.BitmapSize == (0, 0) ? null : WireframeCtrl.LoadedTexturePathCasePreserved;
            return string.IsNullOrEmpty(texPath) ? null : RelativizeTexturePath(texPath);
        };
        _appCommands.DecodedTextureSize = SkiaFileDecoder.ReadSize;
        // WireframeZoom follows the live zoom itself (ZoomControl.Attach subscribes ZoomChanged);
        // this handler only persists the settled state — once the smooth wheel-zoom (#425) stops
        // animating (IsZoomAnimating == false), not on every frame.
        WireframeCtrl.ZoomChanged            += _ =>
        {
            if (!WireframeCtrl.IsZoomAnimating) SaveCompanionFile();
        };
        WireframeCtrl.PanChanged             += (_, _) => SaveCompanionFile();

        // ── Wireframe scrollbars (#422) ──
        // Persist on scroll-end only (not per tick), matching the pan-drag save semantics.
        PanScrollBinder.Attach(WireframeCtrl, WireframeHScroll, WireframeVScroll, SaveCompanionFile);
    }

    // ── PngPreviewControl scrollbar wiring (#604) ─────────────────────────────

    private void WirePngViewport()
    {
        // No companion-file persistence — a PNG tab carries no editor state.
        PanScrollBinder.Attach(PngPane, PngHScroll, PngVScroll);
        // The PNG bar's zoom widget both shows the live zoom and drives it (type/step to 1:1 for
        // screenshots), sharing the wireframe/preview implementation.
        PngZoom.Attach(PngPane);
    }

    // ── PNG Diff wiring (#606) ──────────────────────────────────────────

    private void WirePngBlame()
    {
        // A revision select frames + reveals the change; a slider drag just re-merges in place.
        RevisionList.SelectionChanged += (_, _) => UpdateDiffOverlay(frame: true);
        // Re-tapping the already-selected revision doesn't fire SelectionChanged, so replay the reveal
        // here. A tap that *changes* selection also lands here, but its SelectionChanged already bumped
        // the latest-wins token, so this second call's compute is discarded before it paints — no
        // double reveal. handledEventsToo: selection marks the press handled, but the tap still routes.
        RevisionList.AddHandler(InputElement.TappedEvent, OnRevisionTapped, handledEventsToo: true);
        DiffGroupingSlider.PropertyChanged += OnDiffSliderPropertyChanged;
    }

    private void OnRevisionTapped(object? sender, TappedEventArgs e)
    {
        // Only when the tap landed on the currently-selected row (not empty list space).
        if (e.Source is Avalonia.Visual v &&
            v.FindAncestorOfType<ListBoxItem>() is { DataContext: Models.RevisionEntryVm vm } &&
            ReferenceEquals(RevisionList.SelectedItem, vm))
        {
            UpdateDiffOverlay(frame: true);
        }
    }

    private void OnDiffSliderPropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty) return;

        // Reflect the value immediately; debounce the (potentially expensive) re-diff so a drag
        // recomputes once the user settles rather than on every intermediate value.
        DiffGroupingValue.Text = ((int)DiffGroupingSlider.Value).ToString();

        _diffSliderDebounce ??= CreateDiffSliderDebounceTimer();
        _diffSliderDebounce.Stop();
        _diffSliderDebounce.Start();
    }

    private DispatcherTimer CreateDiffSliderDebounceTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        timer.Tick += (_, _) => { timer.Stop(); UpdateDiffOverlay(frame: false); };
        return timer;
    }

    /// <summary>
    /// Loads <paramref name="absolutePath"/>'s git history into the Diff revision list, or
    /// shows a fallback message (not a repo / untracked / LFS / git missing). Clears any prior overlay.
    /// </summary>
    // True while PngPane is displaying a historical revision's image rather than the current on-disk
    // file, so a later deselect knows to restore the current image.
    private bool _pngShowingRevision;

    // Latest-wins guard: only the newest requested history load populates the list, so a slow load
    // for a tab the user already left never clobbers the current one. Read/written on the UI thread.
    private int _blameLoadId;

    // The most recent history load, awaited by the next one so the loads run in issue order — that
    // keeps the service's state on the most-recently-requested file even under fast tab switches.
    private Task _blameLoadInFlight = Task.CompletedTask;

    /// <summary>
    /// Starts loading <paramref name="absolutePath"/>'s git history into the revision list. The git
    /// calls (dominated by <c>git log --follow</c>) run off the UI thread so switching to a PNG tab
    /// doesn't freeze the app; the list fills in when the load completes. Fire-and-forget by design.
    /// </summary>
    private async void LoadBlameForPng(string absolutePath)
    {
        // The tab just (re)loaded the current on-disk image into PngPane, so we're no longer showing a
        // historical revision.
        _pngShowingRevision = false;
        PngPane.SetSwipeBefore(null);

        int loadId = ++_blameLoadId;

        // Clear the previous file's revisions immediately and show a transient loading state so the
        // stale list never lingers while the (potentially slow) git log runs.
        RevisionList.ItemsSource = null;
        RevisionList.SelectedItem = null;
        PngPane.SetDiffRegions(Array.Empty<PixelRegion>(), frame: false);
        DiffBlameStatus.Text = "Loading history…";
        DiffBlameStatus.IsVisible = true;

        var previous = _blameLoadInFlight;
        _blameLoadInFlight = LoadBlameCoreAsync(absolutePath, loadId, previous);
        await _blameLoadInFlight;
    }

    private async Task LoadBlameCoreAsync(string absolutePath, int loadId, Task previous)
    {
        // Serialize behind any in-flight load so the service's state ends on the most-recently-
        // requested file; a prior load's failure must not block this one.
        try { await previous; } catch { }

        PngBlameResult result;
        try
        {
            result = await Task.Run(() => _blameService.Load(absolutePath));
        }
        catch (Exception ex)
        {
            AppLog.Event("error", $"[PngBlame] history load failed: {ex}");
            if (loadId == _blameLoadId)
            {
                DiffBlameStatus.Text = "History could not be loaded.";
                DiffBlameStatus.IsVisible = true;
            }
            return;
        }

        // Only the newest requested load populates the list (latest-wins).
        if (loadId == _blameLoadId)
            PopulateRevisionList(result);
    }

    private void PopulateRevisionList(PngBlameResult result)
    {
        var rows = new List<Models.RevisionEntryVm>(result.Entries.Count);
        for (int i = 0; i < result.Entries.Count; i++)
        {
            var rev = result.Entries[i];
            string meta = rev.IsWorkingTree ? "uncommitted" : $"{rev.ShortHash} · {rev.Date:yyyy-MM-dd}";
            rows.Add(new Models.RevisionEntryVm(i, rev.Subject, meta));
        }

        RevisionList.ItemsSource = rows;
        RevisionList.SelectedItem = null;
        PngPane.SetDiffRegions(Array.Empty<PixelRegion>(), frame: false);
        ShowDiffBlameStatus(result.Status, rows.Count);
    }

    private void ShowDiffBlameStatus(Core.Git.GitHistoryStatus status, int revisionCount)
    {
        string? message = status switch
        {
            Core.Git.GitHistoryStatus.Ok when revisionCount == 0 => "No git history was found for this file.",
            Core.Git.GitHistoryStatus.Ok => null,
            Core.Git.GitHistoryStatus.NotARepository =>
                "This file isn't inside a git repository, so there's no history to compare.",
            Core.Git.GitHistoryStatus.Untracked =>
                "This file isn't committed to git yet — commit it to compare revisions.",
            Core.Git.GitHistoryStatus.LfsPointer =>
                "This file is stored with Git LFS; committed versions are pointers, not images, so pixel diffing isn't available.",
            Core.Git.GitHistoryStatus.GitUnavailable =>
                "git isn't available on your PATH, so history can't be loaded.",
            _ => null,
        };

        DiffBlameStatus.Text = message ?? "";
        DiffBlameStatus.IsVisible = message is not null;
    }

    // Bumped per diff request; a completed background compute only paints if it's still the latest,
    // so rapid revision clicks / slider drags don't stack or paint stale boxes.
    private int _diffRequestId;

    // Computes and shows the changed-region boxes for the selected revision at the current slider
    // settings. The compute runs off the UI thread (#606) — the service caches decoded blobs and the
    // change mask, so an already-computed revision (or a slider drag) returns near-instantly.
    private async void UpdateDiffOverlay(bool frame)
    {
        if (RevisionList.SelectedItem is not Models.RevisionEntryVm vm)
        {
            PngPane.SetDiffRegions(Array.Empty<PixelRegion>(), frame: false);
            PngPane.SetSwipeBefore(null);
            if (_pngShowingRevision)
            {
                _pngShowingRevision = false;
                PngPane.ForceReloadTexture();   // back to the current on-disk image
            }
            return;
        }

        int tolerance = DiffTolerance;
        int distance = (int)DiffGroupingSlider.Value;
        int requestId = ++_diffRequestId;

        IReadOnlyList<PixelRegion> regions;
        ImageData? revisionImage;
        SkiaSharp.SKImage? beforeImage;
        try
        {
            (regions, revisionImage, beforeImage) = await Task.Run(() =>
            {
                var r = _blameService.ComputeRegions(vm.Index, tolerance, distance);
                // Fetch the revision's image only when we're swapping it (a revision select, not a
                // same-revision slider drag) — keeps the merge-distance drag from reloading the image.
                var img = frame ? _blameService.GetRevisionImage(vm.Index) : null;
                // The previous revision for the swipe divider (#2262). ComputeRegions just decoded it
                // as the diff's "before", so this is a cache hit, and the image is built here so the
                // UI thread never copies a large sheet. Null for the oldest revision: no divider.
                var prev = frame ? _blameService.GetRevisionImage(vm.Index + 1) : null;
                var before = prev is null ? null : Controls.PngPreviewControl.CreateImage(prev);
                return (r, img, before);
            });
        }
        catch (Exception ex)
        {
            AppLog.Event("error", $"[PngBlame] compute failed: {ex}");
            return;
        }

        // Resumes on the UI thread; ignore if a newer request has since been issued.
        if (requestId != _diffRequestId)
            return;

        // Show the selected revision's actual pixels so the boxes overlay what changed then, not the
        // current art (the boxes are framed against this image, so this must precede SetDiffRegions).
        if (frame && revisionImage is not null)
        {
            PngPane.ShowRevisionImage(revisionImage);
            _pngShowingRevision = true;
            PngPane.SetSwipeBefore(beforeImage);
        }
        PngPane.SetDiffRegions(regions, frame);
    }

    // ── PNG Usage Overlay wiring (#953) ────────────────────────────────────────

    private readonly PngUsageScanService _pngUsageScanService = new();

    // Session cache keyed by the PNG's absolute path, so re-toggling the overlay for the same
    // image doesn't re-run the (potentially expensive) whole-project scan.
    private readonly Dictionary<string, IReadOnlyList<UsageChainRegions>> _pngUsageCache =
        new(StringComparer.OrdinalIgnoreCase);

    // Latest-wins guard: a tab switch or re-toggle while a scan is in flight supersedes it, mirroring
    // _diffRequestId/_blameLoadId above.
    private int _pngUsageScanRequestId;

    // Single reused ContextMenu instance for the overlapping-chains disambiguation popup -- see the
    // #472 comment on the tab context menu for why a fresh instance per click stacks/fails to dismiss.
    private ContextMenu? _usageChainPickerMenu;

    private void WirePngUsageOverlay()
    {
        PngUsageOverlayToggle.IsCheckedChanged += OnPngUsageOverlayToggled;
        PngPane.UsageRegionsClicked += OnUsageRegionsClicked;
    }

    /// <summary>Hides the overlay, resets the toggle, and supersedes any in-flight scan -- called
    /// whenever a (possibly different) PNG tab is shown, so a stale scan for the previous image
    /// can never paint over the new one.</summary>
    private void ResetPngUsageOverlay()
    {
        _pngUsageScanRequestId++;
        PngUsageOverlayToggle.IsChecked = false;
        PngPane.SetUsageRegions(Array.Empty<UsageChainRegions>());
        PngUsageOverlayStatus.IsVisible = false;
    }

    private async void OnPngUsageOverlayToggled(object? sender, RoutedEventArgs e)
    {
        if (PngUsageOverlayToggle.IsChecked != true)
        {
            PngPane.SetUsageRegions(Array.Empty<UsageChainRegions>());
            PngUsageOverlayStatus.IsVisible = false;
            return;
        }

        var pngPath = PngPane.LoadedTexturePathCasePreserved;
        if (string.IsNullOrEmpty(pngPath)) return;

        if (_pngUsageCache.TryGetValue(pngPath, out var cached))
        {
            PngPane.SetUsageRegions(cached);
            ShowPngUsageStatus(cached);
            return;
        }

        int requestId = ++_pngUsageScanRequestId;
        PngUsageOverlayStatus.Text = "Scanning project for usage…";
        PngUsageOverlayStatus.IsVisible = true;

        // Same root as the Files panel (#875): the explicitly-opened project folder wins over the
        // achx-inferred fallback, and this works even with zero .achx tabs open.
        string? root = _projectManager.ProjectFolderPath ?? _projectManager.ResolveFilesPanelRoot();
        if (string.IsNullOrEmpty(root))
        {
            PngUsageOverlayStatus.Text = "No project folder open to scan.";
            return;
        }

        var (width, height) = PngPane.BitmapSize;
        if (width == 0 || height == 0) return;

        IReadOnlyList<UsageChainRegions> groups;
        try
        {
            groups = await _pngUsageScanService.ScanAsync(new DiskEditorFolder(root), pngPath, width, height);
        }
        catch (Exception ex)
        {
            AppLog.Event("error", $"[PngUsage] scan failed: {ex}");
            if (requestId == _pngUsageScanRequestId)
                PngUsageOverlayStatus.Text = "Usage scan failed.";
            return;
        }

        if (requestId != _pngUsageScanRequestId) return; // superseded by a tab switch / re-toggle

        _pngUsageCache[pngPath] = groups;
        PngPane.SetUsageRegions(groups);
        ShowPngUsageStatus(groups);
    }

    private void ShowPngUsageStatus(IReadOnlyList<UsageChainRegions> groups)
    {
        PngUsageOverlayStatus.Text = groups.Count == 0
            ? "No chains reference this image."
            : $"{Plural.Format(groups.Count, "chain")} {Plural.Noun(groups.Count, "references", "reference")} this image.";
        PngUsageOverlayStatus.IsVisible = true;
    }

    /// <summary>
    /// A single match navigates directly; overlapping chains (more than one candidate under the
    /// click point) show a small picker popup so the user chooses which one to jump to.
    /// </summary>
    private void OnUsageRegionsClicked(IReadOnlyList<UsageChainRegions> candidates)
    {
        if (candidates.Count == 1)
        {
            _ = RunGuardedAsync(() => NavigateToUsageChainAsync(candidates[0]), "Go to Definition");
            return;
        }

        _usageChainPickerMenu ??= new ContextMenu();
        _usageChainPickerMenu.Items.Clear();
        foreach (var candidate in candidates)
        {
            _usageChainPickerMenu.Items.Add(new MenuItem
            {
                Header = $"{candidate.Chain.Name} — {candidate.Entry.FileName}",
                Command = new RelayCommand(() => _ = RunGuardedAsync(() => NavigateToUsageChainAsync(candidate), "Go to Definition")),
            });
        }
        _usageChainPickerMenu.Placement = PlacementMode.Pointer;
        _usageChainPickerMenu.Open(PngPane);
    }

    /// <summary>
    /// Opens (or focuses) the chain's owning .achx as a normal tab and selects the chain, same as
    /// picking it from the Project tree -- no prior helper in this codebase opened a *different*
    /// file and selected a specific chain in it, so this sequences the two: load the file, let the
    /// tree-rebuild dispatch (queued by <see cref="AppCommands.FinishLoadIntoEditor"/>) run, then
    /// look the chain up by name in the freshly-loaded project and sync the tree selection to it.
    /// </summary>
    private async Task NavigateToUsageChainAsync(UsageChainRegions target)
    {
        if (target.Entry.File is not DiskEditorFile diskFile) return;

        await OpenAndSelectChainAsync(diskFile.FullPath, target.Chain.Name);
    }

    /// <summary>
    /// Opens (or focuses) the animation file at <paramref name="path"/> as a tab and focuses the chain named
    /// <paramref name="chainName"/> in it as a double-click on its tree row does (selected, expanded, scrolled
    /// into view, frames fitted in the wireframe). An open tab is activated the way a click on the tab strip
    /// does, so the file's own undo history comes back; focuses nothing when the file has no such chain.
    /// </summary>
    internal async Task OpenAndSelectChainAsync(string path, string chainName)
    {
        using var navigation = _navigation.BeginUserAction();
        await OpenAndSelectChainCoreAsync(path, chainName);
    }

    private async Task OpenAndSelectChainCoreAsync(string path, string chainName)
    {
        var filePath = new FilePath(path);
        if (_tabManager.Tabs.FirstOrDefault(t => t.Path == filePath) is { } open)
            await ActivateTabAsync(open);
        else
            await OpenFileAsTab(path);
        // The tree rebuild is dispatched (not awaited) by FinishLoadIntoEditor; flush the UI-thread
        // queue so it has run before we look the chain up in _treeRoots.
        await Dispatcher.UIThread.InvokeAsync(() => { });

        // The file did not load: another document is showing, and its chain of that name is not the one asked for.
        if (_tabManager.ActiveTab?.Path != filePath) return;

        var reloadedChain = _projectManager.AnimationChainListSave?.AnimationChains
            .FirstOrDefault(c => c.Name == chainName);
        if (reloadedChain is null) return;

        _selectedState.SelectedChain = reloadedChain;
        SyncTreeSelection();
        var node = TreeBuilder.FindNodeForData(_treeRoots, reloadedChain);
        if (node is not null)
            node.IsExpanded = true;

        // Layout and the selection's texture load come first: the wireframe has no size right after a
        // tab switch, and fitting a chain to a view with no bitmap or size does nothing.
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        if (node is not null && AnimTree.TreeContainerFromItem(node) is TreeViewItem row)
            row.BringIntoView();
        FocusChain(reloadedChain);
    }

    /// <summary>
    /// The part of a chain-row double-click that the selecting click does not already do: move the
    /// wireframe camera onto the chain's frames. Shared by the tree gesture and Go to Definition.
    /// </summary>
    private void FocusChain(AnimationChainSave chain) => WireframeCtrl.FitChainToView(chain);

    private void OnChainRegionChanged(AnimationChainSave chain)
    {
        _events.RaiseAnimationChainsChanged();
    }

    private void OnFrameLiveUpdated(AnimationFrameSave frame)
    {
        // Called on UI thread during drag — refresh property panel and preview without saving.
        // RefreshAnimationFrameDisplay also repaints WireframeCtrl (it subscribes to the same
        // event) so the origin crosshair tracks this drag too — see WireframeControl.InitializeServices.
        RefreshPropertyPanel();
        _appCommands.RefreshAnimationFrameDisplay();
    }

    private void OnFrameRegionChanged(AnimationFrameSave frame)
    {
        _appCommands.RefreshTreeNode(frame);
        _events.RaiseAnimationChainsChanged();
    }

    private void OnFrameCreatedFromRegion(int minX, int minY, int maxX, int maxY)
    {
        var selectedChains = _selectedState.SelectedChains;
        var primaryChain = selectedChains.Count > 0 ? selectedChains[0] : _selectedState.SelectedChain;
        if (primaryChain is null) return;

        // Must use the case-preserved accessor, not LoadedTexturePath (a lowercased cache key) --
        // otherwise the frame's TextureName gets written with the wrong case on a case-sensitive
        // filesystem (#941).
        var texPath = WireframeCtrl.LoadedTexturePathCasePreserved;
        if (string.IsNullOrEmpty(texPath)) return;

        var (bitmapW, bitmapH) = WireframeCtrl.BitmapSize;
        if (bitmapW == 0 || bitmapH == 0) return;

        if (TsxEdit.CheckImage(_projectManager, texPath) is { } refused)
        {
            ReportTextureResult(refused);
            return;
        }

        string relPath = RelativizeTexturePath(texPath);

        var chainsToAddTo = selectedChains.Count > 1 ? selectedChains : new List<AnimationChainSave> { primaryChain };

        var region = new FrameRegion(minX, minY, maxX, maxY);
        if (chainsToAddTo.Where(chain => !chain.IsLocked).Select(chain => TsxEdit.CheckFrameSize(_projectManager, chain, region)).FirstOrDefault(r => r is not null) is { } otherSize)
        {
            ShowProblem($"⚠ {otherSize.Errors[0]}");
            return;
        }

        if (chainsToAddTo.Count == 1)
        {
            // AddFrameFromPixelBounds selects the new frame — desired behavior for single-chain.
            _appCommands.AddFrameFromPixelBounds(primaryChain, relPath, minX, minY, maxX, maxY);
        }
        else
        {
            _appCommands.AddFrameFromPixelBounds(chainsToAddTo, relPath, minX, minY, maxX, maxY);
        }
    }

    /// <summary>Converts an absolute texture path to .achx-relative form (unsaved project: verbatim).</summary>
    private string RelativizeTexturePath(string absolutePath) =>
        !string.IsNullOrEmpty(_projectManager.FileName)
            ? Path.GetRelativePath(
                Path.GetDirectoryName(_projectManager.FileName) ?? string.Empty,
                absolutePath).Replace('\\', '/')
            : absolutePath;

    // ── Core event handlers ───────────────────────────────────────────────────

    /// <summary>
    /// UI-refresh reaction to <see cref="IApplicationEvents.AnimationChainsChanged"/>. The actual
    /// save is handled by <c>AppCommands</c>'s own subscription to the same event (issue #839
    /// follow-up: that used to live here, which made "does an edit actually persist" untestable
    /// without a full Avalonia window). <c>AppCommands</c> is constructed before <see
    /// cref="MainWindow"/> (see <c>App.axaml.cs</c>'s DI registration order), so its subscription
    /// fires first — the save has already happened by the time <see cref="UpdateTitle"/> below
    /// reads <c>SaveState</c>.
    /// </summary>
    private void HandleAnimationChainsChanged()
    {
        if (!string.IsNullOrEmpty(_projectManager.FileName))
        {
            SaveCompanionFile();
            UpdateTitle();
        }

        Dispatcher.UIThread.InvokeAsync(RefreshTimelineStrip);
        Dispatcher.UIThread.InvokeAsync(RefreshTreeThumbnails);
        // Cheap per-chain check, so it runs on every edit; the full tsx validation in
        // SyncTsxDecorationsIntoTree re-validates the whole tileset and does not.
        Dispatcher.UIThread.InvokeAsync(() =>
            TreeBuilder.ApplyEmptyAnimationWarnings(_treeRoots, _projectManager.IsNativeTsxProject));
        // Re-sync the property inspector so its values (flip toggles, frame length,
        // offsets, …) reflect the model after any mutation — including undo/redo.
        Dispatcher.UIThread.InvokeAsync(RefreshPropertyPanel);
        Dispatcher.UIThread.InvokeAsync(UpdateStatusBar);
    }

    private void HandleSelectionChanged()
    {
        // #897: seal any still-open coalescing window here -- on a genuine selection change --
        // rather than in RefreshPropertyPanel, which HandleAnimationChainsChanged also calls after
        // *every* commit (including each one a coalescing session is made of). Sealing there would
        // close the window right after each tick and defeat coalescing entirely.
        _appCommands.SealPendingEdits();
        AppLog.Event("selection", $"{_selectedState.SelectedChains.Count} chain(s); chain '{_selectedState.SelectedChain?.Name ?? "none"}', " +
            $"frame {(_selectedState.SelectedFrame is { } selectedFrame ? _selectedState.SelectedChain?.Frames.IndexOf(selectedFrame) : null)?.ToString() ?? "none"}, " +
            $"shape {_selectedState.SelectedShape?.GetType().Name ?? "none"}");
        // Sync the texture combo to the texture of the currently selected frame/chain
        Dispatcher.UIThread.InvokeAsync(() => TimeSelectionPerf("SyncTextureCombo", SyncTextureCombo));
        // Sync tree selection
        Dispatcher.UIThread.InvokeAsync(() => TimeSelectionPerf("SyncTreeSelection", () => SyncTreeSelection()));
        // Refresh property inspector
        Dispatcher.UIThread.InvokeAsync(() => TimeSelectionPerf("RefreshPropertyPanel", RefreshPropertyPanel));
        // Refresh timeline strip
        Dispatcher.UIThread.InvokeAsync(() => TimeSelectionPerf("RefreshTimelineStrip", RefreshTimelineStrip));
        // The status counts are selection-aware (they show "N chains selected" for a
        // multi-select), so re-run them when the selection changes (#623).
        Dispatcher.UIThread.InvokeAsync(() => TimeSelectionPerf("UpdateStatusBar", UpdateStatusBar));
    }

    // ── Companion file (.aeproperties) ────────────────────────────────────────

    private AESettingsSave BuildCompanionSettings() => new AESettingsSave
    {
        SnapToGrid           = SnapToGridCheck.IsChecked == true,
        GridSize             = GetGridSizeFromInput(),
        WireframeZoomPercent = (int)MathF.Round(WireframeCtrl.Zoom * 100f),
        PreviewZoomPercent   = (int)MathF.Round(PreviewCtrl.Zoom * 100f),
        WireframePanX        = WireframeCtrl.CameraState.PanX,
        WireframePanY        = WireframeCtrl.CameraState.PanY,
        PreviewPanX          = PreviewCtrl.PanOffset.X,
        PreviewPanY          = PreviewCtrl.PanOffset.Y,
        OffsetMultiplier     = _appState.OffsetMultiplier,
        ExpandedNodes        = TreeBuilder.GetExpandedChainNames(_treeRoots).ToList(),
        ExpandedFrames       = TreeBuilder.GetExpandedFrames(_treeRoots).ToList(),
        HorizontalGuides     = PreviewCtrl.HGuides.ToList(),
        VerticalGuides       = PreviewCtrl.VGuides.ToList(),
    };

    private void SaveCompanionFile()
    {
        if (_suppressCompanionSave) return;
        if (string.IsNullOrEmpty(_projectManager.FileName)) return;
        _ioManager.SaveCompanionFileFor(new FilePath(_projectManager.FileName), BuildCompanionSettings());
    }

    private void ApplyCompanionPreview(AESettingsSave settings)
    {
        bool wasSuppressed = _suppressCompanionSave;
        _suppressCompanionSave = true;
        try
        {
            PreviewCtrl.SetGuides(settings.HorizontalGuides, settings.VerticalGuides);
            PreviewCtrl.SetZoomPercent(settings.PreviewZoomPercent);
            PreviewCtrl.SetPan(settings.PreviewPanX, settings.PreviewPanY);
        }
        finally
        {
            _suppressCompanionSave = wasSuppressed;
        }
    }

    /// <summary>Shows the guides <paramref name="tab"/> was left with, none when it has not been shown or there is no tab.</summary>
    private void RestoreGuides(TabEntry? tab) =>
        PreviewCtrl.SetGuides(tab?.CachedGuides?.Horizontal ?? [], tab?.CachedGuides?.Vertical ?? []);

    private void ApplyCompanionSettings(AESettingsSave settings)
    {
        _suppressCompanionSave = true;
        try
        {
            SnapToGridCheck.IsChecked = settings.SnapToGrid;
            GridSizeInput.Value       = settings.GridSize;
            WireframeCtrl.SetGrid(settings.SnapToGrid, CurrentGrid());

            var expandedSet = settings.ExpandedNodes.ToHashSet();
            foreach (var node in _treeRoots)
            {
                if (node.Data is AnimationChainSave chain)
                    node.IsExpanded = expandedSet.Contains(chain.Name);
            }
            TreeBuilder.ApplyExpandedFrames(_treeRoots, settings.ExpandedFrames);
        }
        finally
        {
            _suppressCompanionSave = false;
        }
    }

    private void WireTreeRootsCompanionSave(ObservableCollection<TreeNodeVm> roots)
    {
        roots.CollectionChanged += (_, args) =>
        {
            if (args.NewItems != null)
                foreach (TreeNodeVm vm in args.NewItems)
                    HookExpandedChanged(vm);
            if (args.OldItems != null)
                foreach (TreeNodeVm vm in args.OldItems)
                    UnhookExpandedChanged(vm);
        };
    }

    // Chain nodes and their frame children both persist IsExpanded, and frames are added and
    // removed under a live chain node, so each node also watches its own Children.
    private void HookExpandedChanged(TreeNodeVm vm)
    {
        vm.PropertyChanged += OnTreeNodeIsExpandedChanged;
        vm.Children.CollectionChanged += OnTreeNodeChildrenChanged;
        foreach (var child in vm.Children)
            HookExpandedChanged(child);
    }

    private void UnhookExpandedChanged(TreeNodeVm vm)
    {
        vm.PropertyChanged -= OnTreeNodeIsExpandedChanged;
        vm.Children.CollectionChanged -= OnTreeNodeChildrenChanged;
        foreach (var child in vm.Children)
            UnhookExpandedChanged(child);
    }

    private void OnTreeNodeChildrenChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
    {
        if (args.NewItems != null)
            foreach (TreeNodeVm vm in args.NewItems)
                HookExpandedChanged(vm);
        if (args.OldItems != null)
            foreach (TreeNodeVm vm in args.OldItems)
                UnhookExpandedChanged(vm);
    }

    private void OnTreeNodeIsExpandedChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TreeNodeVm.IsExpanded))
            SaveCompanionFile();
    }

    // ── Status bar ────────────────────────────────────────────────────────────

    private static readonly Avalonia.Media.SolidColorBrush _autoSaveBrush =
        new(Avalonia.Media.Color.FromRgb(0x6d, 0xd2, 0x8d));
    private static readonly Avalonia.Media.SolidColorBrush _unsavedBrush =
        new(Avalonia.Media.Color.FromRgb(0xf0, 0xc6, 0x74));
    private static readonly Avalonia.Media.SolidColorBrush _failedBrush =
        new(Avalonia.Media.Color.FromRgb(0xe0, 0x55, 0x55));

    // The active tab's kind decides the contents, so a background document never shows through.
    private void UpdateStatusBar()
    {
        var status = ActivePane.Status(_tabManager.ActiveTab);
        StatusSaveLabel.Text = status.SaveLabel;
        StatusDot.IsVisible  = status.SaveBrush is not null;
        StatusDot.Fill       = status.SaveBrush;
        StatusFilename.Text  = status.FileName;
        StatusCounts.Text    = status.Counts;
    }



    private void RefreshHistoryPanel()
    {
        var undoHistory = _undoManager.UndoHistory;
        var redoHistory = _undoManager.RedoHistory;
        // Applied (undo) rows use full-strength ink; redo rows are muted. All brushes come from
        // theme tokens so the panel stays legible in both light and dark (this method re-runs on
        // ActualThemeVariantChanged). The current entry gets an accent fill with on-accent text —
        // reusing the body ink there would paint dark-on-red and fail contrast in light mode.
        bool dark = ActualThemeVariant != ThemeVariant.Light;
        IBrush appliedInk = ThemedBrush("Ink");
        IBrush redoInk    = new SolidColorBrush(Color.Parse(dark ? "#6a6e76" : "#9aa1ad"));
        IBrush accentFill = ThemedBrush("Accent");
        IBrush onAccent   = ThemedBrush("OnAccent");
        // Ordering/marking (oldest-applied first, current entry, then redo entries) lives in
        // Core's HistoryRowBuilder (#748), where it is unit-tested; only the brush mapping below
        // lives here.
        var items = HistoryRowBuilder.BuildRows(undoHistory, redoHistory)
            .Select(row => row.IsCurrent
                ? new Models.HistoryEntryVm(row.Description, onAccent, accentFill, IsCurrent: true)
                : new Models.HistoryEntryVm(row.Description, row.IsRedo ? redoInk : appliedInk, Brushes.Transparent))
            .ToList();
        HistoryList.ItemsSource = items;
        int currentIndex = undoHistory.Count - 1;
        ScrollHistoryToCurrent(currentIndex, items.Count);

        HistoryUndoButton.IsEnabled = _undoManager.CanUndo;
        HistoryRedoButton.IsEnabled = _undoManager.CanRedo;
    }

    private void ScrollHistoryToCurrent(int currentIndex, int totalCount)
    {
        if (totalCount == 0 || currentIndex < 0) return;
        Dispatcher.UIThread.Post(() =>
        {
            double extent   = HistoryScrollViewer.Extent.Height;
            double viewport = HistoryScrollViewer.Viewport.Height;
            double newOffset = Helpers.HistoryScrollHelper.ComputeScrollOffset(
                currentIndex, totalCount, extent, viewport,
                HistoryScrollViewer.Offset.Y) ?? HistoryScrollViewer.Offset.Y;
            HistoryScrollViewer.Offset = new Avalonia.Vector(0, newOffset);
        }, Avalonia.Threading.DispatcherPriority.Render);
    }

    // History is a tab in the sidebar tab strip (#544), so "show history" is just selecting it.
    private void SelectHistoryTab() => SidebarTabs.SelectedItem = HistoryTab;

    // ── Texture combo helpers ─────────────────────────────────────────────────

    /// <summary>Rebuild the texture dropdown from all frames in the loaded .achx.</summary>
    private void RefreshTextureCombo()
    {
        _suppressTextureComboChanged = true;
        try
        {
            TextureCombo.Items.Clear();

            var acls = _projectManager.AnimationChainListSave;
            if (acls is null || string.IsNullOrEmpty(_projectManager.FileName)) return;

            string achxFolder = (Path.GetDirectoryName(_projectManager.FileName) ?? string.Empty);

            // Case-preserved (FullPath, not Standardized) -- these values get written back into
            // frame TextureNames by Ctrl+click/"+" Add Frame, and Standardized is lowercased for
            // cache-key comparison only. De-dupe case-insensitively so a texture referenced with
            // inconsistent casing across frames still collapses to one dropdown entry.
            var paths = acls.AnimationChains
                .SelectMany(c => c.Frames)
                .Where(f => !string.IsNullOrEmpty(f.TextureName))
                .Select(f =>
                {
                    var abs = System.IO.Path.IsPathRooted(f.TextureName)
                        ? f.TextureName
                        : Path.Combine(achxFolder, f.TextureName);
                    return new FilePath(abs).FullPath;
                })
                .Union(_projectManager.ReferencedPngs.Select(p => p.FullPath))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var p in paths)
                TextureCombo.Items.Add(p);

            if (paths.Count > 0)
            {
                TextureCombo.SelectedIndex = 0;
                WireframeCtrl.LoadTexture(paths[0]);
            }
        }
        finally
        {
            _suppressTextureComboChanged = false;
        }
    }

    /// <summary>Sync the combo selection to whichever texture the selected frame uses.</summary>
    private void SyncTextureCombo()
    {
        string? texPath = null;

        // Prefer selected frame, then fall back to selected chains/chain for texture lookup.
        var frame = _selectedState.SelectedFrame
            ?? _selectedState.SelectedChains.SelectMany(c => c.Frames).FirstOrDefault()
            ?? _selectedState.SelectedChain?.Frames?.FirstOrDefault();

        // Borrow the first texture referenced anywhere in the project ONLY when no frame is selected
        // (an empty chain), so the combo + wireframe show something Ctrl-clickable to seed the first
        // frame (issue #618). A selected frame with no texture is left un-assigned rather than
        // borrowing another frame's. Mirrors WireframeControl.DetermineTexturePath's fallback (#616).
        string? textureName = frame?.TextureName;
        if (string.IsNullOrEmpty(textureName) && _selectedState.SelectedFrame is null)
            textureName = TextureListBuilder.GetFirstTextureName(_projectManager.AnimationChainListSave);

        if (!string.IsNullOrEmpty(textureName) && !string.IsNullOrEmpty(_projectManager.FileName))
        {
            string achxFolder = (Path.GetDirectoryName(_projectManager.FileName) ?? string.Empty);
            var abs = System.IO.Path.IsPathRooted(textureName)
                ? textureName
                : Path.Combine(achxFolder, textureName);
            // Case-preserved -- see RefreshTextureCombo's comment.
            texPath = new FilePath(abs).FullPath;
        }

        if (texPath != null && TextureCombo.Items.Contains(texPath))
        {
            if (TextureCombo.SelectedItem as string != texPath)
            {
                _suppressTextureComboChanged = true;
                try { TextureCombo.SelectedItem = texPath; }
                finally { _suppressTextureComboChanged = false; }
                WireframeCtrl.LoadTexture(texPath);
            }
        }
        else if (texPath != null)
        {
            WireframeCtrl.LoadTexture(texPath);
        }
        else if (_selectedState.SelectedFrame is { } selectedFrame && string.IsNullOrEmpty(selectedFrame.TextureName))
        {
            // A frame is selected but has no texture: clear the combo so it doesn't imply one is
            // assigned. Suppress so the clear doesn't fire OnTextureComboChanged. The wireframe is
            // blanked separately by DetermineTexturePath's RefreshAll (#616).
            _suppressTextureComboChanged = true;
            try { TextureCombo.SelectedItem = null; }
            finally { _suppressTextureComboChanged = false; }
        }

        RefreshTextureNameLabel();
    }

    private void RefreshTextureNameLabel()
    {
        string? name = _selectedState.SelectedTextureName;
        string label = string.IsNullOrEmpty(name) ? string.Empty : Path.GetFileName(name);
        TextureNameLabel.Text = label;
        TextureNameLabel.IsVisible = label.Length > 0;
    }

    // ── Custom title bar ─────────────────────────────────────────────────────

    /// <summary>
    /// Switches to native macOS window decorations (traffic-light buttons on the left)
    /// and hides the custom title bar and resize grips, which are only needed on
    /// Windows/Linux where <c>WindowDecorations="None"</c> is in effect.
    /// macOS handles window resizing natively when <c>WindowDecorations.Full</c> is active.
    /// </summary>
    private void ApplyMacOSWindowChrome()
    {
        WindowDecorations = WindowDecorations.Full;
        TitleBarBorder.IsVisible = false;
        GripN.IsVisible  = false;
        GripS.IsVisible  = false;
        GripW.IsVisible  = false;
        GripE.IsVisible  = false;
        GripNW.IsVisible = false;
        GripNE.IsVisible = false;
        GripSW.IsVisible = false;
        GripSE.IsVisible = false;
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnTitleFileOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        var folder = Path.GetDirectoryName(TitlePath);
        if (!string.IsNullOrEmpty(folder))
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
    }

    /// <summary>
    /// Resolves a Project-tree row's <see cref="AchxTreeNodeVm.RelativePath"/> (folder or file) to
    /// an absolute path against <see cref="ProjectManager.ProjectFolderPath"/> (issue #841
    /// follow-up: "Reveal in File Manager" on a folder row; issue #886: "Copy Full Path" / "Open
    /// Containing Folder" on a file row). Split out from <see cref="RevealProjectFolderInExplorer"/>
    /// so this pure resolution is unit-testable without going through <c>Process.Start</c>.
    /// </summary>
    internal string? ResolveProjectFolderAbsolutePath(string relativePath) =>
        _projectManager.ProjectFolderPath is not { } root
            ? null
            : relativePath.Length == 0
                ? root
                // AchxTreeNodeVm.RelativePath is always forward-slash separated (see
                // AchxFolderTreeBuilder) -- Path.Combine only joins its two arguments, it doesn't
                // normalize separators *inside* either one, so an un-normalized "/" here would
                // survive straight into the path handed to Process.Start.
                : Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private void RevealProjectFolderInExplorer(string relativePath)
    {
        var absolutePath = ResolveProjectFolderAbsolutePath(relativePath);
        if (absolutePath is null) return;

        if (!Directory.Exists(absolutePath))
        {
            ShowProblem($"Folder not found: {absolutePath}");
            return;
        }

        Process.Start(new ProcessStartInfo { FileName = absolutePath, UseShellExecute = true });
    }

    // Issue #886: same two actions as the document tab strip's context menu (#881/#884), for a
    // Project-tree file row instead of an open tab.
    private void RevealProjectFileInExplorer(string relativePath)
    {
        var absolutePath = ResolveProjectFolderAbsolutePath(relativePath);
        if (absolutePath is null) return;

        var error = Services.ShellExplorer.RevealFile(absolutePath);
        if (error is not null)
            ShowProblem($"⚠ {error}");
    }

    private void CopyProjectFilePathToClipboard(string relativePath)
    {
        var absolutePath = ResolveProjectFolderAbsolutePath(relativePath);
        if (absolutePath is null) return;

        CopyTextToClipboard(absolutePath);
    }

    /// <summary>
    /// Issue #919: right-click Delete on a Project-tree file row. Confirms first (the move isn't
    /// undoable) then hands off to <see cref="DeleteToRecycleBin"/>. On success, also closes the
    /// file's tab if it's open -- otherwise Save would silently resurrect it outside the recycle
    /// bin. No explicit tree refresh -- the project folder watcher's
    /// <see cref="HandleProjectFolderChangesAsync"/> already rescans on any create/delete under
    /// the watched folder (its <c>structureChanged</c> path), the same as it would for an
    /// external deletion (e.g. `git pull`, another editor). Internal
    /// (not private), same reason as <see cref="OpenProjectFolderForTestAsync"/>: production only
    /// ever reaches it via <see cref="Controls.ProjectPanelControl.FileDeleteRequested"/>, but
    /// tests exercise the confirm-gate/recycle-bin wiring directly.
    /// </summary>
    internal async Task DeleteProjectFileAsync(string relativePath)
    {
        var absolutePath = ResolveProjectFolderAbsolutePath(relativePath);
        if (absolutePath is null) return;

        SettleBeforeLeaving(); // now, because closing the tab of the deleted file must not write it again
        var fileName = new FilePath(absolutePath).NoPath;
        bool confirmed = await _appCommands.ConfirmAsync(
            $"Delete \"{fileName}\"? This cannot be undone.", "Delete File");
        if (!confirmed) return;

        var chains = ChainNamesIn(absolutePath);
        var error = DeleteToRecycleBin(absolutePath);
        if (error is not null)
        {
            ShowProblem($"⚠ {error}");
            return;
        }

        // The file is gone -- leaving its tab open would let Save silently resurrect it outside
        // the recycle bin, defeating the confirm dialog above. No "unsaved changes?" prompt here:
        // the user already confirmed a destructive, non-undoable action.
        if (_tabManager.Tabs.FirstOrDefault(t => t.Path == new FilePath(absolutePath)) is { } openTab)
            await CloseTabCoreAsync(openTab);

        if (await BrokenByDeletedFileAsync(absolutePath, chains) is { } broken) ShowProblem(broken);
    }

    /// <summary>
    /// Issue #1208: right-click Duplicate on a Project-tree file row. Byte-copies the file into the
    /// same folder under <see cref="NewAnimationFileNaming.SuggestDuplicateFileName"/>'s name, so
    /// texture paths (relative to the file) still resolve, then opens the copy the way "New
    /// Animation File" does. The <c>.aeproperties</c> companion file is not copied. An open file whose last
    /// save failed is saved first, and when that fails again nothing is copied. The folder
    /// watcher refreshes the tree, same as <see cref="DeleteProjectFileAsync"/>.
    /// </summary>
    internal async Task DuplicateProjectFileAsync(string relativePath)
    {
        var sourcePath = ResolveProjectFolderAbsolutePath(relativePath);
        if (sourcePath is null) return;

        SettleBeforeLeaving(); // now, because the file is copied before opening the copy leaves this document
        var fileName = new FilePath(sourcePath).NoPath;
        var (savedEdits, reason) = SaveFailedEditsOf(sourcePath);
        if (reason is not null)
        {
            // Posted because the failed save's own banner is, and would replace this one.
            await Dispatcher.UIThread.InvokeAsync(() =>
                ShowProblem($"⚠ Could not duplicate {fileName}: its unsaved edits could not be saved ({reason})"));
            return;
        }
        if (savedEdits) Notifications.HideProblem(AutoSaveFailedPrefix);

        var folder = Path.GetDirectoryName(sourcePath)!;
        string copyPath;
        try
        {
            var copyName = NewAnimationFileNaming.SuggestDuplicateFileName(
                fileName,
                Directory.EnumerateFiles(folder).Select(f => new FilePath(f).NoPath));
            copyPath = Path.Combine(folder, copyName);
            File.Copy(sourcePath, copyPath, overwrite: false);
        }
        catch (Exception ex)
        {
            ShowProblem($"⚠ Could not duplicate {fileName}: {ex.Message}");
            return;
        }

        await LoadAnimationFileAsync(copyPath);
    }

    /// <summary>
    /// Writes the edits a failed save left in the open tab of <paramref name="path"/>, for a command that reads the file.
    /// Returns whether it wrote some, and why that failed again.
    /// </summary>
    private (bool Saved, string? Error) SaveFailedEditsOf(string path)
    {
        if (_tabManager.Tabs.FirstOrDefault(t => t.Path == new FilePath(path)) is not { } tab || !PaneFor(tab).HasFailedSave(tab))
            return (false, null);
        var error = PaneFor(tab).SaveFailedEdits(tab);
        return (error is null, error);
    }

    /// <summary>
    /// Issue #1376: right-click "Convert to .achj" on a Project-tree <c>.achx</c> row.
    /// </summary>
    internal async Task ConvertProjectFileToAchjAsync(string relativePath)
    {
        var sourcePath = ResolveProjectFolderAbsolutePath(relativePath);
        if (sourcePath is null) return;

        await ConvertToAchjAsync(() => new[] { sourcePath });
    }

    /// <summary>
    /// Issue #1376: right-click "Convert Animations to .achj" on a Project-tree folder row;
    /// converts every <c>.achx</c> under it (not under <c>bin</c>/<c>obj</c>).
    /// </summary>
    internal async Task ConvertProjectFolderToAchjAsync(string relativePath)
    {
        var folder = ResolveProjectFolderAbsolutePath(relativePath);
        if (folder is null) return;

        if (AchxToAchjBatch.FindSources(folder).Count == 0)
        {
            ShowStatusMessage("No .achx files to convert in this folder.");
            return;
        }

        await ConvertToAchjAsync(() => AchxToAchjBatch.FindSources(folder));
    }

    /// <summary>A conversion is planned, shown or run.</summary>
    internal bool IsConverting { get; private set; }

    /// <summary>
    /// Shows the plan (<see cref="AchxConversionPlan"/>) and, once the user agrees, makes it again from disk: the same one
    /// runs, a different one is shown instead. The tab of a converted file is closed, same reason as
    /// <see cref="DeleteProjectFileAsync"/>.
    /// </summary>
    private async Task ConvertToAchjAsync(Func<IReadOnlyList<string>> findSources)
    {
        if (IsConverting) return; // picked again while it is planned
        IsConverting = true;
        SettleBeforeLeaving(); // as in DeleteProjectFileAsync
        try
        {
            var folder = _projectManager.ProjectFolderPath!;
            var plan = await PlanConversionAsync(findSources(), folder, null);
            for (bool isNewPlan = false; ; isNewPlan = true)
            {
                var run = await EditorDialogs.ShowConversionPlanAsync(_dialogHost, plan, isNewPlan, async progress =>
                {
                    _sequencePane.CatchUpWithDisk();
                    var now = await PlanConversionAsync(findSources(), folder, plan);
                    return (Plan: now, Outcome: now.SameAs(plan) ? await RunConversionAsync(now, progress) : null).ToTuple();
                });
                if (run is null) return;
                plan = run.Item1;
                if (run.Item2 is not { } outcome) continue;

                if (outcome.Differences.Count > 0)
                    // Posted because a failed save's own banner is, and would replace this one.
                    await Dispatcher.UIThread.InvokeAsync(() => ShowProblem(outcome.Message(plan)));
                else
                {
                    if (plan.Converted.Any(file => file.SavesEdits)) Notifications.HideProblem(AutoSaveFailedPrefix);
                    ShowStatusMessage(outcome.Message(plan));
                }
                return;
            }
        }
        finally
        {
            IsConverting = false;
        }
    }

    private Task<AchxConversionPlan> PlanConversionAsync(IReadOnlyList<string> sources, string folder, AchxConversionPlan? before)
    {
        var openDocuments = new OpenDocuments(
            sources.Select(OpenTabOf).OfType<TabEntry>().ToDictionary(tab => tab.Path, tab => _achxPane.UnsavedEdits(tab)),
            _sequencePane.Documents.ToDictionary(document => document.Path,
                document => document.HasUnsavedEdits ? SequenceListSave.FromJsonString(document.Save.ToJsonString()) : null));
        return Task.Run(() => AchxConversionPlan.Build(sources, folder, openDocuments, before));
    }

    private TabEntry? OpenTabOf(string path) => _tabManager.Tabs.FirstOrDefault(open => open.Path == new FilePath(path));

    /// <summary>Runs <paramref name="plan"/> off the UI thread, and on it only what needs an open document.</summary>
    private Task<ConversionOutcome> RunConversionAsync(AchxConversionPlan plan, IProgress<ConversionProgress> progress)
    {
        var steps = new ConversionSteps(
            source => Dispatcher.UIThread.Invoke(() => SaveFailedEditsOf(source).Error),
            DeleteToRecycleBin,
            (path, files) => Dispatcher.UIThread.Invoke(() => _sequencePane.ChangeSourceExtension(path, files, AchxConversionPlan.TargetExtension,
                (save, target) => AchxConversion.ReplaceRecyclingOriginal(save, target, DeleteToRecycleBin))))
        {
            // Closed at once, so nothing tells the user that the open file is gone.
            Recycled = source => Dispatcher.UIThread.InvokeAsync(async () =>
            {
                if (OpenTabOf(source) is { } openTab) await CloseTabCoreAsync(openTab);
            }).GetAwaiter().GetResult(),
            Progress = progress.Report,
        };
        return Task.Run(() => AchxConversion.Run(plan, steps));
    }

    /// <summary>
    /// Test seam for the actual OS recycle-bin move -- defaults to <see cref="RecycleBin.Delete"/>.
    /// UI-layer-only (used by exactly one caller, <see cref="DeleteProjectFileAsync"/>), same
    /// reasoning as <see cref="ShowTwoButtonDialogAsync"/> for not living on the shared
    /// <c>IAppCommands</c> delegate surface: it doesn't need ~20 unrelated test stubs to know
    /// about it.
    /// </summary>
    internal Func<string, string?> DeleteToRecycleBin { get; set; } = RecycleBin.Delete;

    /// <summary>
    /// Issue #1018: right-click "New Animation File" (or "New Sequence File") on a Project-tree
    /// folder row, after the user named it inline. The panel has already rejected a name colliding with anything it can see,
    /// but the scan behind the tree can be stale (an external <c>git pull</c>, another editor), so
    /// this writes with <see cref="FileMode.CreateNew"/> and reports rather than overwriting. No
    /// explicit tree refresh -- the project folder watcher rescans on any create under the watched
    /// folder, same as <see cref="DeleteProjectFileAsync"/> relies on for a delete. Internal
    /// (not private) so tests can drive it without a real context menu.
    /// </summary>
    internal async Task CreateNewAnimationFileAsync(NewAnimationFileRequest request)
    {
        var folder = ResolveProjectFolderAbsolutePath(request.FolderRelativePath);
        if (folder is null) return;

        var absolutePath = Path.Combine(folder, request.FileName);
        // Unlike File > New Sequence File there is no save dialog to confirm an overwrite, so both kinds refuse an existing file.
        var result = AchxFolderScanner.IsSequencePath(request.FileName)
            ? NewFileEdit.CreateSequenceFile(absolutePath)
            : NewFileEdit.CreateAnimationFile(absolutePath);
        if (!result.Success)
        {
            ShowProblem($"⚠ {result.Errors[0]}");
            return;
        }

        await LoadAnimationFileAsync(absolutePath);
    }

    private void OnTitleFileCopyPathClick(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(TitlePath))
            CopyTextToClipboard(TitlePath);
    }

    private void OnMinimizeBtnClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeBtnClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseBtnClick(object? sender, RoutedEventArgs e) => Close();

    private void OnResizeGrip(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var edge = (sender as Control)?.Name switch
        {
            "GripN"  => WindowEdge.North,
            "GripS"  => WindowEdge.South,
            "GripE"  => WindowEdge.East,
            "GripW"  => WindowEdge.West,
            "GripNE" => WindowEdge.NorthEast,
            "GripNW" => WindowEdge.NorthWest,
            "GripSE" => WindowEdge.SouthEast,
            "GripSW" => WindowEdge.SouthWest,
            _        => (WindowEdge?)null,
        };
        if (edge.HasValue) BeginResizeDrag(edge.Value, e);
    }

    // ── Menu wiring ───────────────────────────────────────────────────────────

    private void WireMenuEvents()
    {
        MenuNew.Click    += OnNewClick;
        MenuNewSequence.Click += (_, _) => _ = RunGuardedAsync(() => NewSequenceFileAsync(), "New Sequence File");
        MenuLoad.Click   += OnLoadClick;
        MenuOpenProjectFolder.Click += OnOpenProjectFolderClick;
        MenuCloseProject.Click += OnCloseProjectClick;
        // ProjectFolderPath has several setters, so refresh when the menu opens rather than on each.
        MenuFile.SubmenuOpened += (_, _) => MenuCloseProject.IsEnabled = HasProjectFolderOpen;
        MenuSave.Click   += OnSaveClick;
        MenuSaveAs.Click += OnSaveAsClick;
        MenuExportPixiJs.Click += OnExportPixiJsClick;
        MenuExportGodot.Click += OnExportGodotClick;
        MenuExportGif.Click += (_, _) => _ = RunGuardedAsync(() => ExportAnimatedImageAsync(AnimatedImageFormat.Gif), "GIF export");
        MenuExportWebp.Click += (_, _) => _ = RunGuardedAsync(() => ExportAnimatedImageAsync(AnimatedImageFormat.Webp), "WebP export");
        MenuAbout.Click  += OnAboutClick;
        MenuViewLog.Click += OnViewLogClick;
        MenuOpenLogFolder.Click += OnOpenLogFolderClick;
        MenuChatOnDiscord.Click += (_, _) => OpenUrl("https://discord.gg/qBGnE8JwgP");
        // ToggleType="CheckBox" flips IsChecked before Click fires, so just apply the new state.
        // F3 itself is dispatched through the hotkey registry (see WireKeyboard/BuildHotkeyDefinitions).
        MenuShowDiagnostics.Click += (_, _) => ApplyDiagnostics(MenuShowDiagnostics.IsChecked == true);
        FrameProbeBegin.Hub = FrameProbeEnd.Hub = _diagnosticsHub;
        Closed += (_, _) => _diagnosticsHub.Enabled = false;   // its watcher thread must not outlive the window
        SequenceTimeline.DiagnosticsExtraLines = _diagnosticsHub.Lines;
        MenuSettings.Click += OnSettingsClick;
        // A Mac runs Cmd+C/X/V through these items, so with a text box focused they edit its text, not the selection.
        MenuCopy.Click          += (_, _) => { if (FocusManager?.GetFocusedElement() is TextBox box) box.Copy(); else ActivePane.CopySelection(); };
        MenuCut.Click           += (_, _) => { if (FocusManager?.GetFocusedElement() is TextBox box) box.Cut(); else ActivePane.CutSelection(); };
        MenuPaste.Click         += (_, _) => { if (FocusManager?.GetFocusedElement() is TextBox box) box.Paste(); else ActivePane.PasteSelection(); };
        MenuDuplicate.Click     += (_, _) => ActivePane.DuplicateSelection();

        MenuReloadFromDisk.Click += (_, _) => ActivePane.ReloadFromDisk();
        MenuEnableHotReload.Click += (_, _) =>
        {
            _appCommands.HotReloadWatcher.IsEnabled = MenuEnableHotReload.IsChecked == true;
        };

        MenuUndo.Click += (_, _) => Undo();
        MenuRedo.Click += (_, _) => Redo();
        _undoManager.StackChanged += () =>
        {
            UpdateDocumentMenuItems();
            RefreshHistoryPanel();
        };
        RefreshHistoryPanel();

        HistoryUndoButton.Click += (_, _) => Undo();
        HistoryRedoButton.Click += (_, _) => Redo();
        MenuShowHistory.Click   += (_, _) => SelectHistoryTab();
        var shortcutsTabToggle = new Helpers.ToggleableSidebarTab(SidebarTabs, ShortcutsTab, InspectorTab, MenuShowShortcuts);
        ShortcutsTabCloseButton.Click += (_, _) => shortcutsTabToggle.Hide();
        ShortcutsTabHeader.PointerReleased += (_, args) =>
        {
            if (args.GetCurrentPoint(ShortcutsTabHeader).Properties.PointerUpdateKind == PointerUpdateKind.MiddleButtonReleased)
            {
                shortcutsTabToggle.Hide();
                args.Handled = true;
            }
        };

        MenuWireframeZoomIn.Click  += (_, _) => WireframeZoom.StepUp();
        MenuWireframeZoomOut.Click += (_, _) => WireframeZoom.StepDown();
        // Preview zoom drives whichever preview the active tab shows: the achx one, or the sequence tab's.
        MenuPreviewZoomIn.Click    += (_, _) => ActivePreviewZoom.StepUp();
        MenuPreviewZoomOut.Click   += (_, _) => ActivePreviewZoom.StepDown();
        MenuTimelineZoomIn.Click   += (_, _) => SequenceTimelineZoom.StepUp();
        MenuTimelineZoomOut.Click  += (_, _) => SequenceTimelineZoom.StepDown();
        MenuTimelineFit.Click      += (_, _) => SequenceTimeline.FitToSequence();

        // C#-built surfaces (tab strip, history rows) hold static brush snapshots, so
        // rebuild them when the variant changes. XAML surfaces follow via DynamicResource.
        ActualThemeVariantChanged += (_, _) => { RebuildTabStrip(); RefreshHistoryPanel(); };

        RefreshRecentFiles();
        CollectScopedMenuItems(MainMenu.Items, topLevel: true);
        UpdateDocumentMenuItems();

        // On macOS the menus live in the system menu bar (NativeMenu); hide the duplicate in-window copy.
        if (_useMacOSChrome)
            MainMenu.IsVisible = false;
    }

    // Menu items that work in every tab kind. Every leaf item in the main menu not listed here or in
    // DocumentScopedMenuItems acts on the achx document, so a new item is achx-scoped unless it is
    // added to one of them (as HotkeyScope defaults).
    private MenuItem[] AppScopedMenuItems =>
    [
        MenuNavBack, MenuNavForward, MenuNew, MenuNewSequence, MenuLoad, MenuLoadRecent, MenuOpenProjectFolder, MenuCloseProject, MenuEnableHotReload,
        MenuSettings, MenuShowDiagnostics, MenuShowShortcuts, MenuViewLog, MenuOpenLogFolder, MenuChatOnDiscord, MenuAbout,
    ];

    // Menu items that act on whichever document the active tab edits (see HotkeyScope.Document).
    private MenuItem[] DocumentScopedMenuItems => [MenuSave, MenuSaveAs, MenuUndo, MenuRedo, MenuShowHistory, MenuReloadFromDisk, MenuPreviewZoomIn, MenuPreviewZoomOut];

    // Items that act on the sequence timeline, so only a sequence tab takes them.
    private MenuItem[] SequenceOnlyMenuItems => [MenuTimelineZoomIn, MenuTimelineZoomOut, MenuTimelineFit];

    private ZoomControl ActivePreviewZoom => ReferenceEquals(_visiblePane, _sequencePane) ? SequencePreviewZoom : PreviewZoom;

    // Copy, Cut, Paste and Duplicate are enabled by the active pane (ITabPane.CanCopyPaste), not by scope: a sequence tab
    // takes them only while its list or its timeline is the focused surface.
    private MenuItem[] PaneEnabledMenuItems => [MenuCopy, MenuCut, MenuPaste, MenuDuplicate];

    private readonly List<(MenuItem Item, HotkeyScope Scope)> _scopedMenuItems = new();

    // A submenu parent (File > Export) is not a command, so it follows its children: enabled while any child is.
    private readonly List<MenuItem> _scopedParentItems = new();

    private void CollectScopedMenuItems(IEnumerable<object?> items, bool topLevel = false)
    {
        var appScoped = AppScopedMenuItems;
        var documentScoped = DocumentScopedMenuItems;
        var paneEnabled = PaneEnabledMenuItems;
        var sequenceOnly = SequenceOnlyMenuItems;
        foreach (var item in items.OfType<MenuItem>())
        {
            if (appScoped.Contains(item) || paneEnabled.Contains(item) || sequenceOnly.Contains(item)) continue;
            if (item.Items.OfType<MenuItem>().Any())
            {
                CollectScopedMenuItems(item.Items);
                if (!topLevel) _scopedParentItems.Add(item);
            }
            else
                _scopedMenuItems.Add((item, documentScoped.Contains(item) ? HotkeyScope.Document : HotkeyScope.Achx));
        }
    }

    /// <summary>
    /// Disables each menu item whose scope the visible pane refuses (achx commands on a PNG or sequence
    /// tab, document commands on a PNG tab), so none can act on a document hidden behind another tab kind.
    /// </summary>
    private void UpdateDocumentMenuItems()
    {
        foreach (var (item, scope) in _scopedMenuItems)
            item.IsEnabled = _visiblePane.Accepts(scope);
        bool documentActive = _visiblePane.Accepts(HotkeyScope.Document);
        MenuCopy.IsEnabled = MenuCut.IsEnabled = MenuPaste.IsEnabled = MenuDuplicate.IsEnabled = _visiblePane.CanCopyPaste;
        foreach (var item in SequenceOnlyMenuItems)
            item.IsEnabled = ReferenceEquals(_visiblePane, _sequencePane);
        // Nested parents were collected before the parents holding them, so each sees its children's final state.
        foreach (var parent in _scopedParentItems)
            parent.IsEnabled = parent.Items.OfType<MenuItem>().Any(child => child.IsEnabled);
        MenuUndo.IsEnabled = documentActive && _undoManager.CanUndo;
        MenuRedo.IsEnabled = documentActive && _undoManager.CanRedo;
    }

    /// <summary>
    /// The macOS system menu bar: a live mirror of the in-window menu (<see cref="NativeMenuBuilder"/>), so a new
    /// item or gesture needs adding only to <c>MainMenu</c>.
    /// </summary>
    internal NativeMenu CreateNativeMenu() => NativeMenuBuilder.Build(MainMenu);

    private void RefreshRecentFiles()
    {
        MenuLoadRecent.Items.Clear();
        var files = _appSettings.RecentFiles.Take(5).ToList();
        var fileLabels = AnimationEditor.Core.Paths.RecentEntryLabels.Build(files);
        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            // A menu header treats "_x" as an access key, so a literal underscore in the name is doubled.
            var item = new MenuItem { Header = fileLabels[i].Replace("_", "__") };
            ToolTip.SetTip(item, file);
            var captured = file;
            item.Click += (_, _) => _ = RunGuardedAsync(() => LoadAnimationFileAsync(captured), "Open");
            MenuLoadRecent.Items.Add(item);
        }

        if (_appSettings.RecentProjectFolders.Count == 0) return;
        if (MenuLoadRecent.Items.Count > 0)
            MenuLoadRecent.Items.Add(new Separator());
        var folderLabels = AnimationEditor.Core.Paths.RecentEntryLabels.Build(_appSettings.RecentProjectFolders);
        for (int i = 0; i < _appSettings.RecentProjectFolders.Count; i++)
        {
            var folder = _appSettings.RecentProjectFolders[i];
            var label = folderLabels[i];
            var item = new MenuItem { Header = (label.Length > 0 ? label : folder).Replace("_", "__") };
            ToolTip.SetTip(item, folder);
            var captured = folder;
            item.Click += (_, _) => _ = RunGuardedAsync(() => OpenRecentProjectFolderAsync(captured), "Open Project Folder");
            MenuLoadRecent.Items.Add(item);
        }
    }

    private async Task OpenRecentProjectFolderAsync(string folder)
    {
        if (!Directory.Exists(folder))
        {
            ShowProblem($"Project folder not found: {folder}");
            return;
        }
        await LoadAndPersistProjectFolderAsync(folder);
    }
    // ── File menu handlers ────────────────────────────────────────────────────

    private void OnNewClick(object? sender, RoutedEventArgs e)
    {
        // The open tab is being left for the new one: snapshot it, or switching back finds it blank (and
        // closing the window cannot tell it holds an unsaved Untitled document).
        CaptureLeavingActiveTab();

        OpenAsNewUnsavedDocument(new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel });

        _ = RunGuardedAsync(() => _appCommands.SaveCurrentAnimationChainListAsync(), "Save");
    }

    /// <summary>
    /// Replaces the in-memory document with <paramref name="content"/> as a new, unsaved
    /// (Untitled) document, resets selection/undo/tree state, and opens/activates a tab for it.
    /// Shared by <see cref="OnNewClick"/> and the startup crash-recovery path so both
    /// "start editing from a fresh in-memory document" paths can't drift apart again — #892 was
    /// exactly that: the recovery path duplicated everything except the tab-opening step.
    /// </summary>
    private void OpenAsNewUnsavedDocument(AnimationChainListSave content, AnimationChainSave? selectedChain = null)
    {
        // ResetToBlankDocument (#1147) clears any native-tsx/texture-size/ReferencedPngs state
        // the previously-active tab left behind before content replaces the fresh blank ACLS.
        _projectManager.ResetToBlankDocument();
        _projectManager.AnimationChainListSave = content;
        RestoreGuides(null);
        _selectedState.Reset();
        if (selectedChain is not null)
            _selectedState.SelectedChain = selectedChain;
        _undoManager.Clear();
        RefreshTreeView();

        // Open a new numbered Untitled tab and activate it.
        var displayName = TabManager.ComputeUntitledDisplayName(
            _tabManager.Tabs.Select(t => t.DisplayName).ToList());
        var sentinelPath = new FilePath(_tabManager.NewUntitledSentinelPath());
        _tabManager.OpenOrFocus(sentinelPath, displayName);
        // The tab that was in front may be a .seqj or a .png (#2023).
        ShowPane(ActivePane);
        RebuildTabStrip();
        // ResetToBlankDocument above doesn't raise CurrentFileChanged (it's a plain field
        // reset, not a load), so the title bar needs an explicit refresh here -- otherwise it
        // keeps showing whatever file was open before (#1147: reachable via File > New when the
        // follow-up Save As dialog is cancelled, since that's the only other path that would
        // have updated it).
        UpdateTitle();
    }

    private void OnLoadClick(object? sender, RoutedEventArgs e) => _ = RunGuardedAsync(() => LoadAsync(), "Open");

    private async Task LoadAsync()
    {
        var path = await _appCommands.FileDialogService.PickOpenFileAsync("Open Animation Chain", OpenFileFilters.AnimationFiles);
        if (path is not null)
            await LoadAnimationFileAsync(path);
    }

    private void OnOpenProjectFolderClick(object? sender, RoutedEventArgs e) => _ = RunGuardedAsync(() => OpenProjectFolderAsync(), "Open Project Folder");

    private void OnCloseProjectClick(object? sender, RoutedEventArgs e) => CloseProjectFolder();

    private bool HasProjectFolderOpen => _projectManager.ProjectFolderPath is not null;

    /// <summary>
    /// Closes the Open Project Folder (issues #948, #1360): closes the tabs whose file lives under
    /// the folder, clears the folder scope, and, when no tab is left, resets the editor to the same
    /// blank state as a fresh app launch (<see cref="IAppCommands.CloseProject"/>). Tabs for files
    /// opened from elsewhere and Untitled tabs are not part of the project and stay open. A tab with
    /// edits its file lacks (a failed save) asks first, as closing it does; Cancel, or a save that fails
    /// again, leaves the project and every tab open.
    /// </summary>
    internal void CloseProjectFolder() => _ = RunGuardedAsync(() => CloseProjectFolderAsync(), "Close Project Folder");

    private async Task CloseProjectFolderAsync()
    {
        if (_projectManager.ProjectFolderPath is { } folder)
        {
            if (_confirmingClose) return;
            _confirmingClose = true;
            try
            {
                var inFolder = _tabManager.Tabs.Where(tab => tab.IsInsideFolder(new FilePath(folder))).ToList();
                foreach (var tab in inFolder)
                    if (await PrepareCloseAsync(tab) is null) return;
                foreach (var tab in inFolder)
                    PaneFor(tab).Closing(tab);
            }
            finally
            {
                _confirmingClose = false;
            }
        }
        CloseProject(closeAllTabs: false);
    }

    /// <summary>
    /// Like <see cref="CloseProjectFolder"/> but also closes every other tab, with no prompt. For
    /// <see cref="MemoryProbeRunner"/>, which needs a blank baseline between cycles.
    /// </summary>
    internal void CloseProjectAndAllTabs() => CloseProject(closeAllTabs: true);

    private void CloseProject(bool closeAllTabs)
    {
        SettleBeforeLeaving();
        var activeBefore = _tabManager.ActiveTab;
        if (closeAllTabs)
            _tabManager.RestoreFrom(Array.Empty<string>(), null);
        else if (_projectManager.ProjectFolderPath is { } folder)
            _tabManager.CloseTabsInFolder(new FilePath(folder));

        _projectFolderWatcher.Watch(null);
        if (_tabManager.ActiveTab is null)
        {
            _appCommands.CloseProject();
            ShowPane(_achxPane);
            ClearWireframeTexture();
            RestoreGuides(null);
        }
        else
        {
            _projectManager.ProjectFolderPath = null;
            // The active tab was in the folder: load the one the manager fell back to. An
            // untouched active tab is the live document and must not be reset or reloaded.
            if (_tabManager.ActiveTab != activeBefore)
                _ = RunGuardedAsync(() => ShowActiveTabAsync(), "Open");
        }

        RebuildTabStrip();
        ProjectPanel.SyncSelectionToActiveFile(null);
        ProjectPanel.Clear();
        RefreshTreeView();
        RefreshFilesPanel();
        UpdateTitle();
        UpdateStatusBar();
        _appCommands.SyncHotReloadWatcher();

        // "Close" is an explicit action, unlike a normal exit -- don't let the next launch
        // silently reopen the folder that was just closed. The remaining tabs are persisted by
        // TabsChanged (SaveTabsToSettings) as each one closes.
        _appSettings.LastProjectFolderPath = null;
        SaveSettingsFile();
    }

    /// <summary>
    /// Open Project Folder (#770): picks a folder, then loads + persists it via
    /// <see cref="LoadAndPersistProjectFolderAsync"/> so the next launch remembers it (#772).
    /// </summary>
    private async Task OpenProjectFolderAsync()
    {
        var path = await _appCommands.FileDialogService.PickFolderAsync("Open Project Folder");
        if (string.IsNullOrEmpty(path)) return;

        await LoadAndPersistProjectFolderAsync(path);
    }

    /// <summary>
    /// The one way a folder becomes the loaded project folder (Open Project Folder, a recent-folder
    /// click, the startup restore): scans it, then records it in <see cref="AppSettingsModel.RecentProjectFolders"/>
    /// and <see cref="AppSettingsModel.LastProjectFolderPath"/>, saves settings and refreshes Open Recent.
    /// <paramref name="selectSidebarTab"/> is false at startup, which leaves the sidebar as restored.
    /// </summary>
    private async Task LoadAndPersistProjectFolderAsync(string path, bool selectSidebarTab = true)
    {
        var achxCount = await LoadProjectFolderAsync(path);

        // #875 follow-up: an empty Project tab is a dead end. The Textures tab is immediately
        // useful in that case -- its Project scope (#875) lists the folder's PNGs without needing
        // any .achx open.
        if (selectSidebarTab)
            SidebarTabs.SelectedItem = achxCount == 0 ? FilesTab : ProjectTab;

        // Immediate, not deferred to window Closed -- a debugger Stop or crash skips Closed
        // entirely (see TabSessionPersistenceTests / issue #439), so this must be safe there too.
        _appSettings.AddProjectFolder(path);
        SaveSettingsFile();
        RefreshRecentFiles();
    }

    /// <summary>
    /// Recursively discovers every .achx under <paramref name="path"/> via
    /// <see cref="AchxFolderScanner"/> and populates the Project tab instead of guessing which one
    /// to load -- the folder can have more than one .achx (a normal Content-folder layout). Shared
    /// by the interactive Open Project Folder flow and by startup's last-folder restore (#772).
    /// Also sets <see cref="ProjectManager.ProjectFolderPath"/> and refreshes the Files/Textures
    /// panel (#875) so its Project scope reflects the newly-opened folder even with zero .achx
    /// tabs open. Returns the number of .achx files found, so callers can react to an empty
    /// result (e.g. auto-selecting a more useful tab).
    /// </summary>
    private async Task<int> LoadProjectFolderAsync(string path)
    {
        _projectManager.ProjectFolderPath = path;
        _projectFolderWatcher.Watch(path);
        return await ScanProjectFolderAsync(path);
    }

    private async Task<int> ScanProjectFolderAsync(string path)
    {
        var rootFolder = new DiskEditorFolder(path);
        var scan = await AchxFolderScanner.ScanProjectAsync(rootFolder);
        var entries = scan.Files;
        ProjectPanel.CollapsedFolders.Load(GetCollapsedFolders(_appSettings.CollapsedAnimationFolders, path));
        ProjectPanel.SetEntries(scan);
        ShowStatusMessage(entries.Count == 0
            ? $"No .achx files found under \"{rootFolder.Name}\"."
            : $"Found {Plural.Format(entries.Count, ".achx file")} under \"{rootFolder.Name}\".");
        RefreshFilesPanel();
        return entries.Count;
    }

    /// <summary>
    /// Refreshes the Project tab's thumbnail for <paramref name="savedPath"/> if that file is
    /// also present in the currently-scanned Project tree (issue #839 follow-up: a save wasn't
    /// reflected there at all before this). No-op for a file outside the scanned folder, or when
    /// the Project tab has never been populated. Internal (not private) and returns
    /// <see cref="Task"/> so tests can await the full save-&gt;invalidate-&gt;regenerate pipeline
    /// deterministically.
    /// </summary>
    internal Task InvalidateProjectPanelThumbnailIfTrackedAsync(string? savedPath)
    {
        if (string.IsNullOrEmpty(savedPath)) return Task.CompletedTask;

        var entry = FindProjectPanelEntry(ProjectPanel.TreeRoots, savedPath);
        var own = entry is not null ? ProjectPanel.InvalidateThumbnail(entry) : Task.CompletedTask;
        // A .seqj row draws from its sources, so a saved animation file (or sequence) refreshes those rows too.
        return SequenceRowsDependOn(savedPath) ? Task.WhenAll(own, ProjectPanel.InvalidateSequenceThumbnails()) : own;
    }

    /// <summary>Whether a change to <paramref name="path"/> can change what a <c>.seqj</c> row shows: an animation file it
    /// may reference, or a <c>.seqj</c>. Textures arrive through <see cref="ThumbnailService.PathInvalidated"/>.</summary>
    private static bool SequenceRowsDependOn(string path) =>
        AchxFolderScanner.IsAchxPath(path) || AchxFolderScanner.IsSequencePath(path);

    /// <summary>
    /// Reacts to the Project-tree folder watcher for <c>.achx</c> files that were never opened as
    /// a tab (#843) -- e.g. a git pull or another editor touching a file external to this app.
    /// <see cref="IAppCommands.EditorProjectModelChanged"/> (wired in <see cref="WireAppCommands"/>)
    /// already covers the *currently open* tab via <see cref="IAppCommands.HotReloadWatcher"/>;
    /// this covers everything else still visible in the Project tree.
    /// </summary>
    /// <param name="changes">
    /// The changed paths, or <c>null</c> when the folder watcher overflowed and individual paths
    /// were lost -- treated the same as "everything changed."
    /// </param>
    private async Task HandleProjectFolderChangesAsync(
        IReadOnlyList<(string Path, WatcherChangeType Type)>? changes)
    {
        if (_projectManager.ProjectFolderPath is null) return;

        // A create or delete changes tree *structure*, not just a thumbnail -- and a full rescan
        // is exactly what ScanProjectFolderAsync already does on every Open Project Folder, so
        // reuse it rather than hand-rolling incremental tree add/remove. Detected from ground
        // truth (does the path exist on disk / is it already a tree node) rather than the
        // coalesced WatcherChangeType: a brand-new file's Create is immediately followed by a
        // Modified from the save's own content write (File.Create then write the same stream is
        // the common pattern, e.g. AnimationChainListSave.Save), and FileChangeCoalescer.Record's
        // same-path upsert keeps only the *last* event's type -- so a new file's coalesced type
        // is Modified, not Created, and gating on the type alone would silently miss it.
        bool structureChanged = changes is null || changes.Any(c =>
            !File.Exists(c.Path) || FindProjectPanelEntry(ProjectPanel.TreeRoots, c.Path) is null);
        if (structureChanged)
        {
            _projectFolderWatcher.RestartIfStopped();
            await ScanProjectFolderAsync(_projectManager.ProjectFolderPath);
            return;
        }

        foreach (var (path, _) in changes!)
        {
            // If this is the currently-open document, EditorProjectModelChanged (wired above)
            // already invalidated its thumbnail -- skip to avoid double-decoding the same file.
            if (_projectManager.FileName is { } active && new FilePath(active) == new FilePath(path))
                continue;

            var entry = FindProjectPanelEntry(ProjectPanel.TreeRoots, path);
            if (entry is not null)
                await ProjectPanel.InvalidateThumbnail(entry);
            if (SequenceRowsDependOn(path))
                await ProjectPanel.InvalidateSequenceThumbnails();
        }
    }

    private static AchxFileEntry? FindProjectPanelEntry(
        IEnumerable<AchxTreeNodeVm> nodes, string absolutePath)
    {
        // FilePath equality, not a raw string compare: ProjectManager.FileName is set from
        // FilePath.FullPath (forward-slash normalized -- see LoadAnimationChain), but
        // DiskEditorFile.FullPath comes straight from Directory.EnumerateFiles (raw OS
        // backslash on Windows). A plain string.Equals never matched, so a real save's
        // EditorProjectModelChanged silently failed to find its tree entry (issue #839).
        var target = new FilePath(absolutePath);
        foreach (var node in nodes)
        {
            if (node.Entry?.File is DiskEditorFile diskFile && new FilePath(diskFile.FullPath) == target)
                return node.Entry;

            var found = FindProjectPanelEntry(node.Children, absolutePath);
            if (found is not null) return found;
        }
        return null;
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e) => _ = RunGuardedAsync(() => ActivePane.SaveAsync(_tabManager.ActiveTab), "Save");

    private void OnSaveAsClick(object? sender, RoutedEventArgs e) => _ = RunGuardedAsync(() => ActivePane.SaveAsAsync(_tabManager.ActiveTab), "Save As");

    private void OnExportPixiJsClick(object? sender, RoutedEventArgs e) =>
        _ = RunGuardedAsync(() => ExportAsync(ExportFormat.PixiJs), "PixiJS export");

    private void OnExportGodotClick(object? sender, RoutedEventArgs e) =>
        _ = RunGuardedAsync(() => ExportAsync(ExportFormat.Godot), "Godot export");

    private Task ExportAsync(ExportFormat format)
    {
        SettleBeforeLeaving(); // the macOS menu bar takes no focus off a typed field
        return _appCommands.ExportAsync(format);
    }

    // Remembered for the session so a second export starts from the last choices.
    private readonly Dictionary<AnimatedImageFormat, AnimationExportOptions> _animatedExportOptions = new();

    /// <summary>
    /// Exports the selected animations (stacked like the group preview, gliding by the curves stored
    /// on their frames) as an animated image. Asks for options, then a path, then renders off the UI thread.
    /// </summary>
    private async Task ExportAnimatedImageAsync(AnimatedImageFormat format)
    {
        var sources = _selectedState.PreviewChains
            .Where(chain => chain.Frames.Count > 0)
            .Select(chain => new ExportSourceChain(chain, CurrentFrameLengthUnit))
            .ToList();
        if (sources.Count == 0)
        {
            ShowProblem($"Select an animation with frames to export as a {format.Name}.");
            return;
        }

        if (!_animatedExportOptions.TryGetValue(format, out var initial))
            initial = new AnimationExportOptions(format.FrameRates[0], Transparent: true, PreviewCtrl.CanvasBackgroundArgb, Scale: 1);
        var options = await EditorDialogs.ShowExportAnimatedImageAsync(
            _dialogHost, format, initial, seed => PickCustomColorAsync($"{format.Name} Background", Color.FromUInt32(seed)));
        if (options is null) return;
        _animatedExportOptions[format] = options;

        var path = await _appCommands.FileDialogService.PickSaveFileAsync(
            $"Export as {format.Name}", format.Extension,
            new[] { new FileTypeChoice(format.Extension, format.FileTypeDescription) });
        if (string.IsNullOrEmpty(path)) return;
        if (SaveTarget.IsAnotherType(path, format.Extension))
        {
            ShowProblem(SaveTarget.WrongTypeMessage(path, "a ." + format.Extension));
            return;
        }

        ShowStatusMessage($"Exporting {format.Name}…");
        // Resolved here, on the UI thread, because it reads project state.
        var texturePaths = new Dictionary<AnimationFrameSave, string?>(ReferenceEqualityComparer.Instance);
        foreach (var frame in sources.SelectMany(source => source.Chain.Frames))
            texturePaths[frame] = _thumbnailService.ResolveTexturePath(frame);
        float offsetMultiplier = _appState.OffsetMultiplier;

        byte[] image = await Task.Run(() => AnimatedImageRenderers.Render(
            format, sources, frame => texturePaths.GetValueOrDefault(frame), offsetMultiplier, options));
        await File.WriteAllBytesAsync(path, image);
        ShowInfo($"Exported {Path.GetFileName(path)}");
    }

    internal const string ReleasesUrl = "https://github.com/vchelaru/FlatRedBall2/releases";

    private void OnAboutClick(object? sender, RoutedEventArgs e)
        => _ = RunGuardedAsync(() => ShowAboutDialogAsync(), "About");

    /// <summary>
    /// Opening the About dialog behaves as if its "Check for Updates" button were already clicked:
    /// it starts the real update check-and-download immediately and shows a spinner until the
    /// result is in. This is the exact same mechanism (<see cref="RunApplicationUpdateCheckAsync"/>)
    /// and restart action (<see cref="RestartToApplyUpdateAsync"/>) the persistent startup banner uses —
    /// About previously ran its own separate GitHub-release comparison whose "Get Update" button
    /// only opened a browser tab, so it never actually fetched anything (issue #1033).
    /// </summary>
    private async Task ShowAboutDialogAsync()
    {
        var window = BuildAboutWindowWithLiveRefresh(
            refresh: () => RunApplicationUpdateCheckAsync(),
            onRestart: () => _ = RunGuardedAsync(() => RestartToApplyUpdateAsync(), "Restart"));
        await window.ShowDialog(this);
    }

    /// <summary>
    /// Builds the About window and immediately starts a check, rendering the spinner state before
    /// returning. <paramref name="refresh"/> is invoked both for that initial check and every later
    /// click of the "Check for Updates"/"Retry" button that replaces the spinner once it resolves —
    /// one code path drives both, rather than a separate pre-fetch-before-show and a separate
    /// in-place refresh. Extracted from <see cref="ShowAboutDialogAsync"/> for testability without
    /// invoking <see cref="Window.ShowDialog"/>.
    /// </summary>
    internal static Window BuildAboutWindowWithLiveRefresh(Func<Task<ApplicationUpdateResult>> refresh, Action onRestart)
    {
        var window = new Window
        {
            Title = "About AnimationEditor",
            Width = 420,
            Height = 240,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
        };

        ApplicationUpdateResult? current = null;

        async Task RunCheckAsync()
        {
            window.Content = BuildAboutContent(current, RunCheckAsync, isChecking: true, onRestart);
            current = await refresh();
            window.Content = BuildAboutContent(current, RunCheckAsync, isChecking: false, onRestart);
        }

        _ = RunCheckAsync();
        return window;
    }

    private Task<ApplicationUpdateResult>? _updateCheckInFlight;

    /// <summary>
    /// Runs the real update check + download via <see cref="_applicationUpdater"/> — the single
    /// mechanism shared by the startup banner (<see cref="RunStartupUpdateDownloadAsync"/>) and the
    /// About dialog (issue #1033). A caller that arrives while a check is already running (e.g.
    /// About opened during the startup check) shares that same in-flight task instead of racing a
    /// second concurrent download.
    /// </summary>
    private Task<ApplicationUpdateResult> RunApplicationUpdateCheckAsync(Action<int>? onProgress = null)
    {
        if (_updateCheckInFlight is { IsCompleted: false } running)
            return running;

        async Task<ApplicationUpdateResult> RunAsync()
        {
            try
            {
                return await _applicationUpdater.DownloadUpdateAsync(percent =>
                    Dispatcher.UIThread.Post(() => onProgress?.Invoke(percent)));
            }
            finally
            {
                _updateCheckInFlight = null;
            }
        }

        var task = RunAsync();
        _updateCheckInFlight = task;
        return task;
    }

    private async Task RunStartupUpdateDownloadAsync()
    {
        var result = await RunApplicationUpdateCheckAsync(ShowUpdateDownloadProgress);

        switch (result.Status)
        {
            case ApplicationUpdateStatus.NoUpdate:
                UpdateAvailableBanner.IsVisible = false;
                break;
            case ApplicationUpdateStatus.ReadyToRestart:
                UpdateAvailableBannerText.Text = DescribeUpdateStatus(result);
                RestartForUpdateBtn.IsVisible = true;
                RetryUpdateBtn.IsVisible = false;
                UpdateAvailableBanner.IsVisible = true;
                break;
            case ApplicationUpdateStatus.Failed:
                ShowUpdateDownloadFailure(result.FailureMessage!);
                break;
        }
    }

    /// <summary>Status text shared by the startup banner and the About dialog (issue #1033).</summary>
    private static string DescribeUpdateStatus(ApplicationUpdateResult result) => result.Status switch
    {
        ApplicationUpdateStatus.ReadyToRestart => $"AnimationEditor v{result.Version} is ready. Restart to install it.",
        ApplicationUpdateStatus.Failed => result.FailureMessage!,
        _ => "You're up to date.",
    };

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        var themedPalette = CanvasPalette.For(ActualThemeVariant != ThemeVariant.Light);
        var dialog = Settings.SettingsWindowBuilder.Build(
            new Settings.SettingsWindowModel
            {
                Theme = _appSettings.Theme,
                CanvasBackgroundArgb = _appSettings.CanvasBackgroundArgb,
                ThemeDefaultBackgroundArgb = ToArgb(themedPalette.Background),
                GuideLineArgb = _appSettings.GuideLineArgb,
                ThemeDefaultGuideLineArgb = ToArgb(themedPalette.GuideLine),
                FillFrameRectangles = _appSettings.FillFrameRectangles,
            },
            new Settings.SettingsWindowCallbacks
            {
                OnThemeChanged = SetTheme,
                OnCanvasBackgroundChanged = SetCanvasBackground,
                OnPickCustomCanvasBackground = PickCustomCanvasBackgroundAsync,
                OnGuideLineChanged = SetGuideLineColor,
                OnPickCustomGuideLine = PickCustomGuideLineColorAsync,
                OnFillFrameRectanglesChanged = SetFillFrameRectangles,
            });
        _ = dialog.ShowDialog(this);
    }

    /// <summary>Flips the render-diagnostics overlay on both canvas panels and syncs the menu
    /// checkmark. Called by the F3 accelerator; the menu Click applies its own already-toggled state.</summary>
    private void ToggleDiagnostics()
    {
        bool on = MenuShowDiagnostics.IsChecked != true;
        MenuShowDiagnostics.IsChecked = on;   // setting IsChecked does not raise Click, so no re-entry
        ApplyDiagnostics(on);
    }

    private void ApplyDiagnostics(bool on)
    {
        WireframeCtrl.DiagnosticsEnabled = on;
        PreviewCtrl.DiagnosticsEnabled   = on;
        SequenceTimeline.DiagnosticsEnabled = on;
        _diagnosticsHub.Enabled = on;
        FrameProbeBegin.InvalidateVisual();
        FrameProbeEnd.InvalidateVisual();
        // Avalonia's own frames-per-second readout for the whole window. Not its layout and render time graphs: those repaint
        // the whole window on every frame, which would slow exactly what is being measured.
        RendererDiagnostics.DebugOverlays = on ? Avalonia.Rendering.RendererDebugOverlays.Fps : Avalonia.Rendering.RendererDebugOverlays.None;
    }

    private void OnOpenLogFolderClick(object? sender, RoutedEventArgs e)
    {
        var path = Services.CrashLogging.LogFilePath;
        if (path == null)
        {
            ShowStatusMessage("No log yet.");
            return;
        }
        var error = Services.ShellExplorer.RevealFile(path);
        if (error != null)
            ShowProblem($"\u26a0 Could not open the log folder: {error}");
    }

    private void OnViewLogClick(object? sender, RoutedEventArgs e)
    {
        var path = Services.CrashLogging.LogFilePath;
        if (path == null || !File.Exists(path))
        {
            ShowStatusMessage("No log yet.");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowProblem($"⚠ Could not open log: {ex.Message}");
        }
    }

    /// <summary>
    /// Builds the content panel for the About dialog. <paramref name="updateStatus"/> is <c>null</c>
    /// when no check has run yet (default text: "Check for updates:"). <paramref name="onRefresh"/>,
    /// when given, drives a "Check for Updates"/"Retry" button (issue #1033) that reruns the real
    /// update check without closing the dialog — replaced by a spinner while
    /// <paramref name="isChecking"/> is true, or by a "Restart Now" button (via
    /// <paramref name="onRestart"/>) once a download is <see cref="ApplicationUpdateStatus.ReadyToRestart"/>.
    /// Extracted for testability.
    /// </summary>
    internal static Control BuildAboutContent(
        ApplicationUpdateResult? updateStatus = null,
        Func<Task>? onRefresh = null,
        bool isChecking = false,
        Action? onRestart = null)
    {
        var ver = typeof(MainWindow).Assembly.GetName().Version;
        var versionText = ver is null ? "unknown" : $"{ver.Major}.{ver.Minor}.{ver.Build}";
        var statusText = updateStatus is null ? "Check for updates:" : DescribeUpdateStatus(updateStatus);

        var panel = new StackPanel
        {
            Margin = new Avalonia.Thickness(20),
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "AnimationEditor", FontSize = 16 },
                new TextBlock { Text = $"Version {versionText}" },
                new TextBlock { Text = "© FlatRedBall Contributors" },
                new TextBlock { Text = statusText, Margin = new Avalonia.Thickness(0, 12, 0, 0) },
                BuildOpenUrlButton(ReleasesUrl, "View Releases on GitHub"),
            }
        };

        if (isChecking)
            panel.Children.Add(BuildCheckingIndicator());
        else if (updateStatus?.Status == ApplicationUpdateStatus.ReadyToRestart && onRestart is not null)
            panel.Children.Add(BuildRestartButton(onRestart));
        else if (onRefresh is not null)
            panel.Children.Add(BuildRefreshButton(onRefresh,
                updateStatus?.Status == ApplicationUpdateStatus.Failed ? "Retry" : "Check for Updates"));

        return panel;
    }

    /// <summary>Builds the About dialog's "Check for Updates"/"Retry" button (issue #1033).</summary>
    private static Button BuildRefreshButton(Func<Task> onRefresh, string label)
    {
        var button = new Button { Name = "AboutRefreshBtn", Content = label };
        button.Click += (_, _) => _ = onRefresh();
        return button;
    }

    /// <summary>Builds the About dialog's "Restart Now" button once a download is ready — calls the
    /// exact same <see cref="RestartToApplyUpdateAsync"/> the persistent banner's button does (issue #1033).</summary>
    private static Button BuildRestartButton(Action onRestart)
    {
        var button = new Button { Name = "AboutRestartBtn", Content = "Restart Now" };
        button.Click += (_, _) => onRestart();
        return button;
    }

    /// <summary>Replaces the "Check for Updates" button while a check is in flight (issue #1033).</summary>
    private static Control BuildCheckingIndicator() =>
        new StackPanel
        {
            Name = "AboutRefreshSpinner",
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new ProgressBar { IsIndeterminate = true, Width = 16, Height = 16 },
                new TextBlock { Text = "Checking for updates…" },
            }
        };

    /// <summary>
    /// Opens a URL in the user's default browser. Network/shell failures are swallowed —
    /// there's no useful recovery action for the user beyond trying the link themselves.
    /// </summary>
    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    /// <summary>
    /// Builds a button that opens the given URL in the user's default browser when clicked.
    /// The URL is stashed on <see cref="Button.Tag"/> so tests can verify it without triggering navigation.
    /// </summary>
    private static Button BuildOpenUrlButton(string url, string label)
    {
        var button = new Button { Content = label, Tag = url };
        button.Click += (_, _) => OpenUrl(url);
        return button;
    }

    // ── Preview controls wiring ───────────────────────────────────────────────

    private void WirePreviewControls()
    {
        OnionSkinToggle.IsCheckedChanged += (_, _) =>
            PreviewCtrl.ShowOnionSkin = OnionSkinToggle.IsChecked == true;

        // Shapes, Origin and Bounding Box are one setting each for both tab kinds: the sequence preview's toggle follows.
        ShowShapesCheck.IsCheckedChanged += (_, _) =>
        {
            var show = ShowShapesCheck.IsChecked == true;
            PreviewCtrl.ShowShapes = show;
            _appSettings.ShowShapes = show;
            SequenceShowShapes.IsChecked = show;
        };
        PreviewCtrl.ShowShapesChanged += () => ShowShapesCheck.IsChecked = PreviewCtrl.ShowShapes;

        ShowOriginCheck.IsCheckedChanged += (_, _) =>
        {
            var show = ShowOriginCheck.IsChecked == true;
            PreviewCtrl.ShowOrigin = show;
            _appSettings.ShowOrigin = show;
            SequenceShowOrigin.IsChecked = show;
        };

        ShowBoundingBoxCheck.IsCheckedChanged += (_, _) =>
        {
            var show = ShowBoundingBoxCheck.IsChecked == true;
            PreviewCtrl.ShowBoundingBox = show;
            _appSettings.ShowBoundingBox = show;
            // One setting for both tab kinds: the sequence preview's toggle follows.
            SequenceShowBoundingBox.IsChecked = show;
        };

        ShowUserGuidesCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppressGuideVisibilitySync) return;
            PreviewCtrl.ShowUserGuides = ShowUserGuidesCheck.IsChecked == true;
        };
        // PreviewControl auto-reveals guides when a new one is added while hidden (#689);
        // resync the toolbar toggle and its visibility (only shown once a guide exists).
        PreviewCtrl.GuidesChanged += UpdateGuideToggleVisibility;

        // Mirrors the Inspector's Loop checkbox (#1120) -- both read/write the same
        // AnimationChainSave.Loop through SetChainLoop, so they can never disagree. Suppressed
        // while RefreshPropertyPanel is programmatically syncing this control's IsChecked, same
        // guard PropChainLocked uses.
        LoopToggle.IsCheckedChanged += (_, _) =>
        {
            if (_suppressPropRefresh) return;
            var chains = ChainsForChainProperties();
            if (chains.Count == 0 || LoopToggle.IsChecked is not { } loop) return;
            _appCommands.SetChainsLoop(chains, loop);
        };
        // PingPong and Reverse (#1538) work the same way, mirroring the Inspector's checkboxes.
        PingPongToggle.IsCheckedChanged += (_, _) => ApplyChainPlaybackMode(PingPongToggle, _appCommands.SetChainsPingPong);
        ReverseToggle.IsCheckedChanged += (_, _) => ApplyChainPlaybackMode(ReverseToggle, _appCommands.SetChainsReverse);

        TimelineStrip.ItemsSource = _timelineFrames;
        // The keyframe lanes sit outside the cells' ScrollViewer so they must follow its scroll (#1478).
        TimelineScroll.ScrollChanged += (_, _) =>
        {
            foreach (var lane in KeyframeLanes.Children.OfType<KeyframeLaneControl>())
                lane.ScrollOffset = TimelineScroll.Offset.X;
        };
        GroupTimelineTracks.ItemsSource = _groupTimelineTracks;

        PreviewZoom.Attach(PreviewCtrl);

        // PreviewZoom tracks the live zoom itself (ZoomControl.Attach subscribes ZoomChanged); this
        // handler only persists the settled state — once the smooth zoom stops animating
        // (IsZoomAnimating == false), not on every animation tick (#451).
        PreviewCtrl.ZoomChanged += _ =>
        {
            if (!PreviewCtrl.IsZoomAnimating) SaveCompanionFile();
        };
        PreviewCtrl.PanChanged  += (_, _) => SaveCompanionFile();
        PreviewCtrl.Playback.FrameIndexChanged += OnPreviewPlaybackFrameIndexChanged;
        PreviewCtrl.Playback.PlaybackTicked += OnPlaybackTicked;
        PreviewCtrl.GroupTracksChanged += RefreshGroupTimelineTracks;
        PreviewCtrl.GroupPlaybackTicked += RefreshGroupTimelineScrubbers;
        PreviewCtrl.ActiveVertexChanged += HighlightVertexRow;
        // Same "no save, just a live refresh" handler the WireframeControl frame-region drag uses,
        // so dragging a frame's offset in the Preview panel tracks in the property panel too (#900 follow-up).
        PreviewCtrl.FrameLiveUpdated += OnFrameLiveUpdated;

        // ── Preview scrollbars (#415) ──
        // Persist on scroll-end only (not per tick), matching the pan-drag save semantics.
        PanScrollBinder.Attach(PreviewCtrl, PreviewHScroll, PreviewVScroll, SaveCompanionFile);

        UpdateGuideToggleVisibility();
    }

    /// <summary>
    /// Shows the "Guides" toggle only once at least one guide has been placed (#689), and
    /// mirrors its checked state to <see cref="PreviewControl.ShowUserGuides"/> — including
    /// after the control auto-reveals guides on creation, which happens without going through
    /// this toggle's own click handler.
    /// </summary>
    private void UpdateGuideToggleVisibility()
    {
        ShowUserGuidesCheck.IsVisible = PreviewCtrl.HGuideCount > 0 || PreviewCtrl.VGuideCount > 0;
        _suppressGuideVisibilitySync = true;
        ShowUserGuidesCheck.IsChecked = PreviewCtrl.ShowUserGuides;
        _suppressGuideVisibilitySync = false;
    }

    private void OnPreviewPlaybackFrameIndexChanged(int index)
    {
        if (_selectedState.SelectedFrame is not null)
            return;

        Dispatcher.UIThread.Post(
            () => UpdateTimelineScrubber(index),
            DispatcherPriority.Background);
    }

    private void OnPlaybackTicked()
    {
        if (_selectedState.SelectedFrame is not null)
            return;

        int idx = PreviewCtrl.Playback.CurrentFrameIndex;
        if (idx < 0 || idx >= _timelineFrames.Count)
            return;

        double elapsed = PreviewCtrl.Playback.FrameElapsed;
        double travelWidth = Math.Max(0, _timelineFrames[idx].Width - TimelineFrameVm.PlayheadWidth);

        // Move the playhead at a constant PixelsPerSecond rate.
        // For clamped cells (shorter than natural proportional width) the playhead parks
        // at the right edge until the frame advances rather than speeding up.
        // FrameElapsed is forward time, so under Reverse/PingPong the playhead runs back across the cell (#1538).
        double offset = Math.Min(elapsed * _timelineEffectivePps, travelWidth);
        _timelineFrames[idx].ScrubberOffset = offset;
    }

    // ── Tree view ─────────────────────────────────────────────────────────────

    // One animation tree per open tab (kept on TabEntry.CachedTreeState), only the active tab's
    // visible. Building a tree's rows is the expensive part of a tab switch, so switching back to a
    // tab shows its tree again instead of clearing and rebuilding a single shared one.
    private sealed class TabTree
    {
        public TabTree(TreeView view) => View = view;

        public TreeView View { get; }
        public ObservableCollection<TreeNodeVm> Roots { get; } = new();

        /// <summary>Set when something the tree shows changed while it was hidden; it is rebuilt on the next switch.</summary>
        public bool Stale { get; set; }
    }

    private readonly HashSet<TabTree> _allTabTrees = new();
    // Shown when no tab is active (a blank document, or no file open).
    private TabTree _noTabTree = null!;
    // The tree currently visible, which every tree helper below operates on.
    private TabTree _activeTree = null!;

    private ObservableCollection<TreeNodeVm> _treeRoots => _activeTree.Roots;
    /// <summary>The visible tab's tree. Tests read it here: the trees come from a template, so none is named in XAML.</summary>
    internal TreeView AnimTree => _activeTree.View;

    private readonly ObservableCollection<TimelineFrameVm> _timelineFrames = new();
    private double _timelineEffectivePps = TimelineBuilder.PixelsPerSecond;
    private int _currentTimelineFrameIndex = -1;
    // Structure of the strip the cells were last built from; compared on each refresh so a
    // pure selection change (scrub) skips the clear-and-rebuild (#452).
    private TimelineStripSignature? _timelineSignature;

    // ── Multi-select group preview timeline (#576) ──────────────────────────────
    // One row per selected chain, rebuilt whenever PreviewCtrl.GroupTracksChanged fires
    // (chain added/removed from the group) — never on every render or unrelated selection change.
    private readonly ObservableCollection<ChainTimelineTrackVm> _groupTimelineTracks = new();
    private bool _isGroupTimelineScrubbing;
    private ChainTimelineTrackVm? _groupScrubTrack;
    private ItemsControl? _groupScrubFramesList;

    private void WireTreeView()
    {
        // "Add Animation" button under the tree
        AddChainBtn.Click += (_, _) => AddAnimationChainAndBeginInlineRename();

        // Expand/Collapse toolbar buttons
        ExpandAllBtn.Click  += (_, _) => SetAllExpanded(true);
        CollapseAllBtn.Click += (_, _) => SetAllExpanded(false);
    }

    // ── Per-tab trees ─────────────────────────────────────────────────────────

    /// <summary>
    /// Creates the tree shown while no tab is active. Called once from the constructor, before
    /// anything touches <see cref="AnimTree"/> or <see cref="_treeRoots"/>.
    /// </summary>
    private void InitializeTabTrees()
    {
        _noTabTree = CreateTabTree();
        _noTabTree.View.IsVisible = true;
        _activeTree = _noTabTree;
        AnimSearchBox.KeepOpenWhenFocusMovesInto = _noTabTree.View;
    }

    private TabTree CreateTabTree()
    {
        var template = (Avalonia.Controls.Templates.IDataTemplate)Resources["AnimTreeViewTemplate"]!;
        var tree = new TabTree((TreeView)template.Build(null)!);
        tree.View.IsVisible = false;
        WireTabTree(tree);
        AnimTreeHost.Children.Add(tree.View);
        _allTabTrees.Add(tree);
        return tree;
    }

    /// <summary>The tab's own tree, created on first use.</summary>
    private TabTree TreeForTab(TabEntry tab)
    {
        if (tab.CachedTreeState is not TabTree tree)
        {
            tree = CreateTabTree();
            tab.CachedTreeState = tree;
        }
        return tree;
    }

    /// <summary>Makes <paramref name="tree"/> the visible tree. The others stay alive, hidden.</summary>
    private void ShowTree(TabTree tree)
    {
        if (ReferenceEquals(tree, _activeTree))
            return;

        var previous = _activeTree;
        // A hidden control keeps focus, so key presses would still be routed through the old tree.
        if (TopLevel.GetTopLevel(this)?.FocusManager is { } focus
            && focus.GetFocusedElement() is Avalonia.Visual focused
            && previous.View.IsVisualAncestorOf(focused))
        {
            Focus();
        }

        previous.View.IsVisible = false;
        tree.View.IsVisible = true;
        _activeTree = tree;
        // The shift-range anchor belongs to the tree it was set in.
        _treeSelectionAnchor = null;
        // Focus moving into the tree keeps the filter box open.
        AnimSearchBox.KeepOpenWhenFocusMovesInto = tree.View;
        PruneTabTrees();
    }

    /// <summary>
    /// Drops the trees of closed tabs. The visible tree is kept even when its tab is gone (closing
    /// the active tab hands over to another tab's tree a moment later; removing it first would flash
    /// an empty tree).
    /// </summary>
    private void PruneTabTrees()
    {
        if (_activeTree is null) return;
        var inUse = _tabManager.Tabs.Select(tab => tab.CachedTreeState).OfType<TabTree>().ToHashSet();
        foreach (var tree in _allTabTrees.ToList())
        {
            if (ReferenceEquals(tree, _noTabTree) || ReferenceEquals(tree, _activeTree) || inUse.Contains(tree))
                continue;
            AnimTreeHost.Children.Remove(tree.View);
            tree.View.ItemsSource = null;
            _allTabTrees.Remove(tree);
        }
    }

    /// <summary>Flags every hidden tree so it is rebuilt, not shown, the next time its tab is activated.</summary>
    private void MarkHiddenTreesStale()
    {
        foreach (var tree in _allTabTrees)
            if (!ReferenceEquals(tree, _activeTree))
                tree.Stale = true;
    }

    // Wires one tab tree's TreeView. The handlers read AnimTree (the visible tree) when they run,
    // which is the tree the event came from, since only the visible one receives input.
    private void WireTabTree(TabTree tree)
    {
        var tv = tree.View;
        tv.ItemsSource = tree.Roots;
        DragDrop.SetAllowDrop(tv, true);

        // Selection changes in the tree → SelectedState
        tv.SelectionChanged += OnTreeSelectionChanged;
        DragDrop.AddDragOverHandler(tv, OnTreeDragOver);
        DragDrop.AddDropHandler(tv, OnTreeDrop);

        // Context menu
        var cm = new ContextMenu();
        cm.Opening += OnTreeContextMenuOpening;
        tv.ContextMenu = cm;

        // Tunnel-phase PointerPressed: select the right-clicked node BEFORE the context menu opens,
        // so OnTreeContextMenuOpening always sees the item under the pointer, not the previous selection.
        tv.AddHandler(
            InputElement.PointerPressedEvent,
            OnTreePointerPressed,
            RoutingStrategies.Tunnel);

        // Frame drag-and-drop reorder: a press on a frame row arms a drag candidate, a
        // pointer move past the threshold starts the Avalonia drag (issue #500).
        tv.AddHandler(
            InputElement.PointerMovedEvent,
            OnTreeFrameDragPointerMoved,
            RoutingStrategies.Bubble);
        tv.AddHandler(
            InputElement.PointerReleasedEvent,
            OnTreeFrameDragPointerReleased,
            RoutingStrategies.Bubble);

        // Chain drag-and-drop reorder: a press on a chain row arms a chain-drag candidate, a
        // pointer move past the threshold starts the Avalonia drag (parallel to the frame path).
        tv.AddHandler(
            InputElement.PointerMovedEvent,
            OnTreeChainDragPointerMoved,
            RoutingStrategies.Bubble);
        tv.AddHandler(
            InputElement.PointerReleasedEvent,
            OnTreeChainDragPointerReleased,
            RoutingStrategies.Bubble);

        // Shape drag-and-drop reorder within a frame (#1285).
        tv.AddHandler(
            InputElement.PointerMovedEvent,
            OnTreeShapeDragPointerMoved,
            RoutingStrategies.Bubble);
        tv.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, _) => ClearShapeDragCandidate(),
            RoutingStrategies.Bubble);

        // Hovering a chain/frame row highlights it on the wireframe (#1216); a shape row, in the preview.
        TreeHoverTracker.Attach(tv, data =>
        {
            WireframeCtrl.SetTreeHover(data);
            PreviewCtrl.SetTreeHoverShape(data); // shape rows outline in the preview (#1297)
        });

        // Double-tap on blank row space for non-chain nodes (frame/rect/circle centering).
        // Chain focus (#716) is handled earlier, in OnTreePointerPressed's Tunnel-phase
        // ClickCount==2 branch — see that method's comment for why DoubleTappedEvent alone
        // is unreliable for chain rows (TreeViewItem's native expand toggle races it).
        tv.DoubleTapped += OnAnimTreeDoubleTapped;

        // Tunnel-phase KeyDown from the inline TextBox (Enter=commit, Escape=cancel).
        // Must be Tunnel (not Bubble) so we intercept Enter/Escape BEFORE the event
        // reaches TreeViewItem.OnKeyDown, which in Avalonia 12.x handles Key.Enter by
        // toggling IsExpanded — collapsing the chain mid-rename if we arrive too late.
        tv.AddHandler(
            InputElement.KeyDownEvent,
            OnInlineRenameKeyDown,
            RoutingStrategies.Tunnel);

        // Tunnel-phase Shift+Up/Down (#1023): intercept before TreeViewItem's own arrow-key
        // handling, which otherwise just moves the single selection to the next/previous row
        // and discards the rest. Registered after OnInlineRenameKeyDown so a rename in progress
        // (which already swallows Up/Down via e.Handled) takes precedence.
        tv.AddHandler(
            InputElement.KeyDownEvent,
            OnAnimTreeShiftArrowKeyDown,
            RoutingStrategies.Tunnel);

        // Tunnel-phase Home/End: Avalonia's TreeView has no first/last-row navigation of its own,
        // so a keyboard-only user at the bottom of a long tree could only hold Up. Registered
        // after OnInlineRenameKeyDown for the same reason as the Shift+arrow handler.
        tv.AddHandler(
            InputElement.KeyDownEvent,
            OnAnimTreeHomeEndKeyDown,
            RoutingStrategies.Tunnel);

        // Bubble-phase LostFocus from the inline TextBox: commit
        tv.AddHandler(
            InputElement.LostFocusEvent,
            OnInlineRenameLostFocus,
            RoutingStrategies.Bubble);

        WireTreeRootsCompanionSave(tree.Roots);
    }

    private void SetAllExpanded(bool expanded)
    {
        foreach (var node in _treeRoots)
            TreeNodeVm.SetExpandedRecursive(node, expanded);
    }

    // Current ANIMATIONS tree filter text. Empty/whitespace = no filter (full tree).
    // The filter is *sticky*: it survives selection and model edits. Two triggers apply
    // it differently — ApplyQueryFilter (typing) may hide rows; the model-change paths
    // (RefreshTreeView/RefreshChainNode) are grow-only and never hide a visible row.
    private string _treeFilterQuery = string.Empty;

    // Query-change path: the only place allowed to HIDE a chain (typing/refining shrinks
    // the set); an empty query shows all. The selected row stays visible via its IsVisible
    // binding. Logic lives in the pure, unit-tested TreeBuilder.ApplyQueryFilter.
    private void OnAnimSearchQueryChanged(object? sender, string query)
    {
        _treeFilterQuery = query;
        TreeBuilder.ApplyQueryFilter(_treeRoots, _treeFilterQuery);
    }

    private void AddAnimationChainAndBeginInlineRename()
    {
        if (_projectManager.AnimationChainListSave is null)
            _projectManager.AnimationChainListSave = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };

        var chain = _appCommands.AddNewAnimationChain();
        if (chain is null) return;

        Dispatcher.UIThread.Post(() =>
        {
            SyncTreeSelection();
            BeginInlineRenameSelected(chain);
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// Click handler for the inline "Add Frame" button shown on each chain node in the tree.
    /// Adds a new frame to the animation chain that owns the clicked button.
    /// </summary>
    private void OnAddFrameBtnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.DataContext is not TreeNodeVm vm) return;
        if (vm.Data is not AnimationChainSave chain) return;
        _appCommands.AddFrame(chain);
        e.Handled = true;
    }

    // DoubleTapped on the + button must not reach OnAnimTreeDoubleTapped.
    // Marking handled here mirrors how the header TextBlock suppresses the fallback handler.
    private void OnAddFrameBtnDoubleTapped(object? _, TappedEventArgs e) => e.Handled = true;

    private void OnLockBtnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.DataContext is not TreeNodeVm vm) return;
        if (vm.Data is not AnimationChainSave chain) return;
        _appCommands.SetChainLocked(chain, !chain.IsLocked);
        e.Handled = true;
    }

    private void OnTreeDragOver(object? sender, DragEventArgs e)
    {
        // Internal frame reorder drag — distinct from the external .png file drag below.
        if (e.DataTransfer.Contains(FrameDragDataFormat) && _pendingFrameDrag is { IsValid: true } drag)
        {
            var target = ResolveFrameDrop(e, drag);
            if (target.IsValid)
            {
                // A refused frame stays droppable so the drop can explain why.
                e.DragEffects = DragDropEffects.Move;
                if (TsxEdit.CheckFrameDrag(_projectManager, drag.SourceChain!, target.Chain!, drag.Frames, target.InsertIndex) is null) ShowFrameDropIndicator(e);
                else RemoveFrameDropIndicators();
            }
            else
            {
                e.DragEffects = DragDropEffects.None;
                RemoveFrameDropIndicators();
            }
            e.Handled = true;
            return;
        }

        // Internal shape reorder drag: only a same-type landing shows a line; a different type
        // stays droppable so the drop can explain why it is refused.
        if (e.DataTransfer.Contains(ShapeDragDataFormat) && _pendingShapeDrag is { } shapeDrag)
        {
            var target = ResolveShapeDrop(e, shapeDrag);
            e.DragEffects = target.Outcome == ShapeDropOutcome.None ? DragDropEffects.None : DragDropEffects.Move;
            if (target.IsValid) ShowShapeDropIndicator(e);
            else RemoveFrameDropIndicators();
            e.Handled = true;
            return;
        }

        // Internal chain reorder drag.
        if (e.DataTransfer.Contains(ChainDragDataFormat) && _pendingChainDrag is { IsValid: true } chainDrag)
        {
            var target = ResolveChainDrop(e, chainDrag.Chains);
            if (target.IsValid)
            {
                e.DragEffects = DragDropEffects.Move;
                ShowChainDropIndicator(target);
            }
            else
            {
                e.DragEffects = DragDropEffects.None;
                RemoveFrameDropIndicators();
            }
            e.Handled = true;
            return;
        }

        string? firstFile = DragDropFileResolver.GetFirstDroppedFilePath(e);

        if (string.IsNullOrEmpty(firstFile) ||
            !string.Equals(Path.GetExtension(firstFile), ".png", StringComparison.OrdinalIgnoreCase))
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var (targetChain, targetFrame) = ResolveTreePngDropTarget(e);
        e.DragEffects = PngDropTargetsRow(e, targetChain, targetFrame, firstFile) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnTreeDrop(object? sender, DragEventArgs e)
    {
        // Internal frame reorder drop — perform the move and let the external .png path below
        // stay untouched (external file drags never carry the frame marker format).
        if (e.DataTransfer.Contains(FrameDragDataFormat) && _pendingFrameDrag is { IsValid: true } drag)
        {
            RemoveFrameDropIndicators();
            var target = ResolveFrameDrop(e, drag);
            if (target is { IsValid: true, Chain: not null } && drag.SourceChain is not null)
            {
                if (TsxEdit.CheckFrameDrag(_projectManager, drag.SourceChain, target.Chain, drag.Frames, target.InsertIndex) is { } refused)
                    ShowProblem($"⚠ {refused.Errors[0]}");
                else
                    _appCommands.MoveFrames(drag.Frames, drag.SourceChain, target.Chain, target.InsertIndex);
            }
            e.Handled = true;
            return;
        }

        // Internal shape reorder drop.
        if (e.DataTransfer.Contains(ShapeDragDataFormat) && _pendingShapeDrag is { } shapeDrag)
        {
            RemoveFrameDropIndicators();
            var target = ResolveShapeDrop(e, shapeDrag);
            if (target.IsValid)
                _appCommands.MoveShapeToIndex(shapeDrag.Shape, shapeDrag.Frame, target.InsertIndex);
            else if (target.Outcome == ShapeDropOutcome.CrossType)
                ShowProblem(ShapeReorderNotice.Message(_projectManager.FileName));
            e.Handled = true;
            return;
        }

        // Internal chain reorder drop.
        if (e.DataTransfer.Contains(ChainDragDataFormat) && _pendingChainDrag is { IsValid: true } chainDrag)
        {
            RemoveFrameDropIndicators();
            var target = ResolveChainDrop(e, chainDrag.Chains);
            if (target.IsValid)
                _appCommands.MoveChainsToIndex(chainDrag.Chains, target.InsertIndex);
            e.Handled = true;
            return;
        }

        var firstFile = DragDropFileResolver.GetFirstDroppedFilePath(e);
        AppLog.Task(LogCategories.DragDrop, $"OnTreeDrop: firstFile={firstFile ?? "(null)"}, FileName={_projectManager.FileName ?? "(null)"}");

        if (string.IsNullOrEmpty(firstFile))
        {
            AppLog.Task(LogCategories.DragDrop, "Aborted: no file found in drop data");
            return;
        }

        var (targetChain, targetFrame) = ResolveTreePngDropTarget(e);

        AppLog.Task(LogCategories.DragDrop, $"targetChain={targetChain?.Name ?? "(null)"}, targetFrame={targetFrame?.TextureName ?? "(null)"}, ctrl={e.KeyModifiers.HasFlag(KeyModifiers.Control)}");

        if (!PngDropTargetsRow(e, targetChain, targetFrame, firstFile)) return;

        // Set before the await: the event goes on to the window, which would open an animation file dropped along
        // with the image under the copy question.
        e.Handled = true;

        await HandlePngDropAsync(targetChain, targetFrame, firstFile, e.KeyModifiers.HasFlag(KeyModifiers.Control));
    }

    private bool PngDropTargetsRow(DragEventArgs e, AnimationChainSave? targetChain, AnimationFrameSave? targetFrame, string file) =>
        TextureDropProcessor.ComputePngDrop(
            targetChain, targetFrame, file, _projectManager.FileName, e.KeyModifiers.HasFlag(KeyModifiers.Control)).Result
        != TextureDropResult.NotApplied;

    /// <summary>
    /// Single apply path for every PNG-drop entry point (ANIMATIONS tree — including PNGs
    /// dragged in from the Files panel, which already ride the same OS drag/drop payload —
    /// and the wireframe canvas, see issue #560). Prompts to copy the file alongside the .achx
    /// when it lives outside the achx/project folder (<see cref="TextureCopyDecider"/>), computes
    /// the drop via <see cref="TextureDropProcessor.ComputePngDrop"/>, and applies + refreshes.
    /// Returns <see langword="true"/> when the drop actually changed something.
    /// </summary>
    private async Task<bool> HandlePngDropAsync(
        AnimationChainSave? targetChain, AnimationFrameSave? targetFrame,
        string droppedFilePath, bool createFrameOnCtrl)
    {
        bool applied = false;
        await RunGuardedAsync(async () =>
            applied = await HandlePngDropCoreAsync(targetChain, targetFrame, droppedFilePath, createFrameOnCtrl), "Image drop");
        return applied;
    }

    private async Task<bool> HandlePngDropCoreAsync(
        AnimationChainSave? targetChain, AnimationFrameSave? targetFrame,
        string droppedFilePath, bool createFrameOnCtrl)
    {
        if (!string.Equals(Path.GetExtension(droppedFilePath).TrimStart('.'), "png", StringComparison.OrdinalIgnoreCase))
            return false;

        var target = TextureTargetOf(targetFrame is null ? targetChain : null, targetFrame is null ? [] : [targetFrame]);
        // Before the copy question, whose copy would be left behind.
        if (LockedChainOf(target) is { } locked)
        {
            ShowLocked(locked);
            return false;
        }

        string? resolvedFilePath = await ResolveTextureForProjectAsync(droppedFilePath, target,
            retried => ApplyResolvedPngDrop(targetChain, targetFrame, retried, createFrameOnCtrl));
        return resolvedFilePath is not null
            && ApplyResolvedPngDrop(targetChain, targetFrame, resolvedFilePath, createFrameOnCtrl);
    }

    private void ShowLocked(AnimationChainSave chain) =>
        ShowProblem($"⚠ '{chain.Name}' is locked. Unlock the animation to edit.");

    private bool ApplyResolvedPngDrop(
        AnimationChainSave? targetChain, AnimationFrameSave? targetFrame,
        string resolvedFilePath, bool createFrameOnCtrl)
    {
        var (result, relPath) = TextureDropProcessor.ComputePngDrop(
            targetChain, targetFrame, resolvedFilePath, _projectManager.FileName, createFrameOnCtrl);

        AppLog.Task(LogCategories.DragDrop, $"Result={result}");

        var refused = result switch
        {
            TextureDropResult.CreatedFrame => FrameTextureEdit.CheckTexture(_projectManager, _appCommands, resolvedFilePath, _fileProbe),
            TextureDropResult.UpdatedFrame => FrameTextureEdit.CheckTexture(_projectManager, _appCommands, resolvedFilePath, _fileProbe, [targetFrame!]),
            TextureDropResult.UpdatedChainFrames => FrameTextureEdit.CheckTexture(_projectManager, _appCommands, resolvedFilePath, _fileProbe, targetChain!.Frames),
            _ => null,
        };
        if (refused is not null)
        {
            ReportTextureResult(refused);
            return false;
        }

        bool applied = TextureDropApplier.Apply(_appCommands, _selectedState, targetChain, targetFrame, result, relPath);
        if (!applied)
        {
            AppLog.Task(LogCategories.DragDrop, "NotApplied — no chain or frame targeted, or non-PNG dropped");
            return false;
        }

        RefreshTextureCombo();
        _appCommands.RefreshWireframe();
        _events.RaiseAnimationChainsChanged();
        _appCommands.SyncHotReloadWatcher();  // watch the newly-referenced PNG directory
        return true;
    }

    private TreeNodeVm? GetTreeNodeAtDropPosition(DragEventArgs e)
    {
        var position = e.GetPosition(AnimTree);
        var hit = AnimTree.InputHitTest(position);
        if (hit is not Control src)
            return null;

        var tvi = src.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        return tvi?.DataContext as TreeNodeVm;
    }

    private (AnimationChainSave? Chain, AnimationFrameSave? Frame) ResolveTreePngDropTarget(DragEventArgs e)
    {
        var targetNode = GetTreeNodeAtDropPosition(e);
        return TreePngDropTarget.FromNodeData(
            targetNode?.Data,
            frame => _objectFinder.GetAnimationChainContaining(frame));
    }

    // ── Internal frame drag-and-drop reorder (issue #500) ──────────────────────

    private void ClearFrameDragCandidate()
    {
        _frameDragCandidate = null;
        _frameDragPressPoint = null;
        _frameDragPressArgs = null;
        _frameDragSelectionSnapshot = null;
        _pendingSingleSelectFrame = null;
    }

    private void SelectSingleFrame(AnimationFrameSave frame)
    {
        var vm = TreeBuilder.FindNodeForData(_treeRoots, frame);
        if (vm is null) return;

        // The tree still visually holds the whole multi-selection (the select-on-press was
        // suppressed), and SyncTreeSelection won't collapse it because the clicked frame is
        // already among SelectedItems. Drive the tree directly: clear the others silently,
        // then set the single item so the normal selection cascade updates SelectedState.
        bool prior = _suppressTreeSelectionHandling;
        _suppressTreeSelectionHandling = true;
        try { AnimTree.SelectedItems?.Clear(); }
        finally { _suppressTreeSelectionHandling = prior; }
        AnimTree.SelectedItem = vm;
    }

    private async void OnTreeFrameDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_frameDragInProgress || _frameDragCandidate is null ||
            _frameDragPressPoint is null || _frameDragPressArgs is null)
            return;

        if (!e.GetCurrentPoint(AnimTree).Properties.IsLeftButtonPressed)
        {
            ClearFrameDragCandidate();
            return;
        }

        var pos = e.GetPosition(AnimTree);
        if (Math.Abs(pos.X - _frameDragPressPoint.Value.X) <= 4 &&
            Math.Abs(pos.Y - _frameDragPressPoint.Value.Y) <= 4)
            return;

        if (!TryBuildFrameDragSource(out var dragSource))
        {
            ClearFrameDragCandidate();
            return;
        }

        // A drag is happening, so the deferred single-select must not fire on release.
        _pendingSingleSelectFrame = null;
        e.Pointer.Capture(null); // release our press-capture so the drag system can take over
        _pendingFrameDrag = dragSource;
        _frameDragInProgress = true;

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(FrameDragDataFormat, FrameDragToken));
        try
        {
            // DoDragDropAsync needs the originating press args; the move past the threshold
            // is what gates when we begin, so the platform drag never starts on a plain click.
            await DragDrop.DoDragDropAsync(_frameDragPressArgs, data, DragDropEffects.Move);
        }
        finally
        {
            _pendingFrameDrag = null;
            _frameDragInProgress = false;
            RemoveFrameDropIndicators();
            ClearFrameDragCandidate();
        }
    }

    private void OnTreeFrameDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_frameDragInProgress) return;

        // A press on an already-multi-selected frame that did not turn into a drag collapses
        // the selection to that single frame now (the select-on-press was suppressed so the
        // multi-selection could survive a potential drag).
        if (_pendingSingleSelectFrame is { } frame)
        {
            e.Pointer.Capture(null);
            SelectSingleFrame(frame);
        }
        ClearFrameDragCandidate();
    }

    /// <summary>
    /// Decides which frames a drag moves. Dragging a frame that is part of a valid frame
    /// multi-selection moves the whole set; a mixed or multi-chain selection that includes
    /// the dragged frame is rejected with a toast; otherwise just the dragged frame moves.
    /// </summary>
    private bool TryBuildFrameDragSource(out FrameDragSource dragSource)
    {
        dragSource = default;
        var candidate = _frameDragCandidate;
        if (candidate is null) return false;

        var snapshot = _frameDragSelectionSnapshot ?? new List<object>();
        bool candidateInSnapshot = snapshot.Any(n => ReferenceEquals(n, candidate));
        var classified = FrameDropResolver.ClassifySelection(
            snapshot, f => _objectFinder.GetAnimationChainContaining(f));

        if (candidateInSnapshot)
        {
            if (classified.IsValid)
            {
                dragSource = classified;
                return true;
            }
            if (classified.Validity is FrameDragValidity.MixedTypes
                or FrameDragValidity.MultipleSourceChains)
            {
                ShowFrameDragRejectedToast(classified.Validity);
                return false;
            }
        }

        // Drag just the single pressed frame.
        var chain = _objectFinder.GetAnimationChainContaining(candidate);
        if (chain is null) return false;
        dragSource = new FrameDragSource(new[] { candidate }, chain, FrameDragValidity.Valid);
        return true;
    }

    private void ShowFrameDragRejectedToast(FrameDragValidity validity)
    {
        string message = validity == FrameDragValidity.MultipleSourceChains
            ? "Can't drag frames from multiple animations yet — select frames from one animation."
            : "Can't reorder a mixed selection — select only frames.";
        ShowProblem(message);
    }

    private FrameDropTarget ResolveFrameDrop(DragEventArgs e, FrameDragSource drag)
    {
        if (drag.SourceChain is null) return FrameDropTarget.None;
        var (nodeData, half, _) = HitTestFrameRow(e.GetPosition(AnimTree));
        return FrameDropResolver.Resolve(
            nodeData, half, drag.Frames, drag.SourceChain,
            f => _objectFinder.GetAnimationChainContaining(f));
    }

    /// <summary>
    /// Maps a pointer position over the tree to the node under it, which half of that row
    /// the pointer is in, and the realized container (used to place the drop indicator).
    /// </summary>
    private (object? NodeData, FrameRowHalf Half, TreeViewItem? Item) HitTestFrameRow(Avalonia.Point posInTree)
    {
        if (AnimTree.InputHitTest(posInTree) is not Control hit)
            return (null, FrameRowHalf.Upper, null);

        var tvi = hit.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        if (tvi?.DataContext is not TreeNodeVm vm)
            return (null, FrameRowHalf.Upper, null);

        // An expanded item's container also spans its child rows; the halves are those of its own row.
        var topLeft = Avalonia.VisualExtensions.TranslatePoint(tvi, new Avalonia.Point(0, 0), AnimTree) ?? posInTree;
        Control row = tvi.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "PART_LayoutRoot") ?? tvi;
        double rowHeight = row.Bounds.Height;
        var half = (posInTree.Y - topLeft.Y) < rowHeight / 2 ? FrameRowHalf.Upper : FrameRowHalf.Lower;
        return (vm.Data, half, tvi);
    }

    private void ShowFrameDropIndicator(DragEventArgs e)
    {
        var (nodeData, half, tvi) = HitTestFrameRow(e.GetPosition(AnimTree));
        if (tvi is null)
        {
            RemoveFrameDropIndicators();
            return;
        }

        var topLeft = Avalonia.VisualExtensions.TranslatePoint(tvi, new Avalonia.Point(0, 0), DragOverlayCanvas);
        var treeOrigin = Avalonia.VisualExtensions.TranslatePoint(AnimTree, new Avalonia.Point(0, 0), DragOverlayCanvas);
        if (topLeft is null || treeOrigin is null)
        {
            RemoveFrameDropIndicators();
            return;
        }

        double treeRight = treeOrigin.Value.X + AnimTree.Bounds.Width;

        if (nodeData is AnimationChainSave)
        {
            // Appending into an animation: outline the whole animation row/subtree so it reads as
            // "drop inside this animation" — a box conveys containment in a way a line can't,
            // which matters most for a collapsed chain where a line would look top-level.
            RemoveDropLine();
            ShowDropBox(topLeft.Value.X, topLeft.Value.Y, treeRight, tvi.Bounds.Height);
            return;
        }

        // Reordering at a specific frame: a thin line at the precise insert position, indented to
        // the frame content so it clearly belongs inside the animation rather than at the top level.
        RemoveDropBox();
        double y = topLeft.Value.Y + (half == FrameRowHalf.Upper ? 0 : tvi.Bounds.Height);
        double left = HeaderContentLeft(tvi);
        ShowDropLine(left, treeRight, y);
    }

    private void ShowDropLine(double left, double treeRight, double y)
    {
        _frameDropLine ??= new Border
        {
            Height = 2,
            Background = new SolidColorBrush(EditorColors.DropIndicator),
            IsHitTestVisible = false,
        };
        if (!DragOverlayCanvas.Children.Contains(_frameDropLine))
            DragOverlayCanvas.Children.Add(_frameDropLine);

        _frameDropLine.Width = Math.Max(0, treeRight - left);
        Canvas.SetLeft(_frameDropLine, left);
        Canvas.SetTop(_frameDropLine, y - 1);
    }

    private void ShowDropBox(double left, double top, double treeRight, double height)
    {
        _frameDropBox ??= new Border
        {
            BorderBrush = new SolidColorBrush(EditorColors.DropIndicator),
            BorderThickness = new Avalonia.Thickness(2),
            CornerRadius = new Avalonia.CornerRadius(3),
            Background = new SolidColorBrush(EditorColors.DropTargetFill),
            IsHitTestVisible = false,
        };
        if (!DragOverlayCanvas.Children.Contains(_frameDropBox))
            DragOverlayCanvas.Children.Add(_frameDropBox);

        _frameDropBox.Width = Math.Max(0, treeRight - left - 2);
        _frameDropBox.Height = Math.Max(0, height);
        Canvas.SetLeft(_frameDropBox, left);
        Canvas.SetTop(_frameDropBox, top);
    }

    /// <summary>X of a tree row's header content (after the indent + chevron) in canvas coords.</summary>
    private double HeaderContentLeft(TreeViewItem tvi)
    {
        Control anchor = tvi.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => c.Name == "PART_HeaderPresenter") ?? tvi;
        return Avalonia.VisualExtensions.TranslatePoint(anchor, new Avalonia.Point(0, 0), DragOverlayCanvas)?.X ?? 0;
    }

    private void RemoveDropLine()
    {
        if (_frameDropLine is not null)
            DragOverlayCanvas.Children.Remove(_frameDropLine);
    }

    private void RemoveDropBox()
    {
        if (_frameDropBox is not null)
            DragOverlayCanvas.Children.Remove(_frameDropBox);
    }

    private void RemoveFrameDropIndicators()
    {
        RemoveDropLine();
        RemoveDropBox();
    }

    // ── Shape drag attempt (issue #1285) ───────────────────────────────────────

    private void ClearShapeDragCandidate()
    {
        _shapeDragCandidate = null;
        _shapeDragPressPoint = null;
        _shapeDragPressArgs = null;
    }

    private async void OnTreeShapeDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_shapeDragInProgress || _shapeDragCandidate is not { } shape ||
            _shapeDragPressPoint is not { } pressPoint || _shapeDragPressArgs is null)
            return;

        if (!e.GetCurrentPoint(AnimTree).Properties.IsLeftButtonPressed)
        {
            ClearShapeDragCandidate();
            return;
        }

        var pos = e.GetPosition(AnimTree);
        if (Math.Abs(pos.X - pressPoint.X) <= 4 && Math.Abs(pos.Y - pressPoint.Y) <= 4)
            return;

        var frame = shape is ShapeSave shapeSave ? _objectFinder.GetAnimationFrameContaining(shapeSave) : null;
        if (frame is null)
        {
            ClearShapeDragCandidate();
            return;
        }

        e.Pointer.Capture(null); // release press-capture so the drag system can take over
        _pendingShapeDrag = (shape, frame);
        _shapeDragInProgress = true;

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(ShapeDragDataFormat, ShapeDragToken));
        try
        {
            await DragDrop.DoDragDropAsync(_shapeDragPressArgs, data, DragDropEffects.Move);
        }
        finally
        {
            _pendingShapeDrag = null;
            _shapeDragInProgress = false;
            RemoveFrameDropIndicators();
            ClearShapeDragCandidate();
        }
    }

    private ShapeDropTarget ResolveShapeDrop(DragEventArgs e, (object Shape, AnimationFrameSave Frame) drag)
    {
        if (drag.Frame.ShapesSave is not { } shapes) return ShapeDropTarget.None;
        var (nodeData, half, _) = HitTestFrameRow(e.GetPosition(AnimTree));
        return ShapeDropResolver.Resolve(nodeData, half, drag.Shape, shapes);
    }

    /// <summary>Draws the insert line at the hovered same-type shape row's upper or lower edge.</summary>
    private void ShowShapeDropIndicator(DragEventArgs e)
    {
        var (_, half, tvi) = HitTestFrameRow(e.GetPosition(AnimTree));
        var topLeft = tvi is null ? null : Avalonia.VisualExtensions.TranslatePoint(tvi, new Avalonia.Point(0, 0), DragOverlayCanvas);
        var treeOrigin = Avalonia.VisualExtensions.TranslatePoint(AnimTree, new Avalonia.Point(0, 0), DragOverlayCanvas);
        if (tvi is null || topLeft is null || treeOrigin is null)
        {
            RemoveFrameDropIndicators();
            return;
        }

        double treeRight = treeOrigin.Value.X + AnimTree.Bounds.Width;
        double y = topLeft.Value.Y + (half == FrameRowHalf.Upper ? 0 : tvi.Bounds.Height);
        RemoveDropBox();
        ShowDropLine(HeaderContentLeft(tvi), treeRight, y);
    }

    // ── Internal chain drag-and-drop reorder ───────────────────────────────────

    private void ClearChainDragCandidate()
    {
        _chainDragCandidate = null;
        _chainDragPressPoint = null;
        _chainDragPressArgs = null;
        _chainDragSelectionSnapshot = null;
        _pendingSingleSelectChain = null;
    }

    private void SelectSingleChain(AnimationChainSave chain)
    {
        var vm = TreeBuilder.FindNodeForData(_treeRoots, chain);
        if (vm is null) return;

        bool prior = _suppressTreeSelectionHandling;
        _suppressTreeSelectionHandling = true;
        try { AnimTree.SelectedItems?.Clear(); }
        finally { _suppressTreeSelectionHandling = prior; }
        AnimTree.SelectedItem = vm;
    }

    private async void OnTreeChainDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_chainDragInProgress || _chainDragCandidate is null ||
            _chainDragPressPoint is null || _chainDragPressArgs is null)
            return;

        if (!e.GetCurrentPoint(AnimTree).Properties.IsLeftButtonPressed)
        {
            ClearChainDragCandidate();
            return;
        }

        var pos = e.GetPosition(AnimTree);
        if (Math.Abs(pos.X - _chainDragPressPoint.Value.X) <= 4 &&
            Math.Abs(pos.Y - _chainDragPressPoint.Value.Y) <= 4)
            return;

        if (!TryBuildChainDragSource(out var dragSource))
        {
            ClearChainDragCandidate();
            return;
        }

        // A drag is happening, so the deferred single-select must not fire on release.
        _pendingSingleSelectChain = null;
        e.Pointer.Capture(null); // release press-capture so the drag system can take over
        _pendingChainDrag = dragSource;
        _chainDragInProgress = true;

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(ChainDragDataFormat, ChainDragToken));
        try
        {
            await DragDrop.DoDragDropAsync(_chainDragPressArgs, data, DragDropEffects.Move);
        }
        finally
        {
            _pendingChainDrag = null;
            _chainDragInProgress = false;
            RemoveFrameDropIndicators();
            ClearChainDragCandidate();
        }
    }

    private void OnTreeChainDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_chainDragInProgress) return;

        // A press on an already-multi-selected chain that did not turn into a drag collapses
        // the selection to that single chain now (the select-on-press was suppressed so the
        // multi-selection could survive a potential drag).
        if (_pendingSingleSelectChain is { } chain)
        {
            e.Pointer.Capture(null);
            SelectSingleChain(chain);
        }
        ClearChainDragCandidate();
    }

    /// <summary>
    /// Decides which chains a drag moves. Dragging a chain that is part of a valid chain
    /// multi-selection moves the whole set; a mixed selection that includes the dragged chain
    /// is rejected with a toast; otherwise just the dragged chain moves. Mirrors
    /// <see cref="TryBuildFrameDragSource"/>.
    /// </summary>
    private bool TryBuildChainDragSource(out ChainDragSource dragSource)
    {
        dragSource = default;
        var candidate = _chainDragCandidate;
        if (candidate is null) return false;

        var snapshot = _chainDragSelectionSnapshot ?? new List<object>();
        bool candidateInSnapshot = snapshot.Any(n => ReferenceEquals(n, candidate));
        var classified = ChainDropResolver.ClassifySelection(snapshot);

        if (candidateInSnapshot)
        {
            if (classified.IsValid)
            {
                dragSource = classified;
                return true;
            }
            if (classified.Validity is ChainDragValidity.MixedTypes)
            {
                ShowProblem(
                    "Can't reorder a mixed selection — select only animations.");
                return false;
            }
        }

        // Drag just the single pressed chain.
        dragSource = new ChainDragSource(new[] { candidate }, ChainDragValidity.Valid);
        return true;
    }

    private ChainDropTarget ResolveChainDrop(DragEventArgs e, IReadOnlyList<AnimationChainSave> draggedChains)
    {
        var chains = _projectManager.AnimationChainListSave?.AnimationChains;
        if (chains is null) return ChainDropTarget.None;
        var (nodeData, half, _) = HitTestFrameRow(e.GetPosition(AnimTree));
        return ChainDropResolver.Resolve(
            nodeData, half, draggedChains, chains,
            f => _objectFinder.GetAnimationChainContaining(f));
    }

    /// <summary>
    /// Draws a thin insert line at the resolved chain boundary. Chains are root nodes, so the
    /// line spans the full tree width (no box — a box reads as "drop inside", which is the
    /// frame-into-chain affordance, not a sibling reorder). Positioned from the resolved
    /// target, not the hovered row, so it never lands between a chain and its frames.
    /// </summary>
    private void ShowChainDropIndicator(ChainDropTarget target)
    {
        var chains = _projectManager.AnimationChainListSave?.AnimationChains;
        var anchor = chains is null ? null : ChainDropResolver.GetIndicatorAnchor(target, chains);
        var vm = anchor is null ? null : TreeBuilder.FindNodeForData(_treeRoots, anchor.Value.Chain);
        // A chain's container spans its header plus any expanded frames, so its bottom edge
        // is below the last frame.
        if (vm is null || AnimTree.ContainerFromItem(vm) is not TreeViewItem tvi)
        {
            RemoveFrameDropIndicators();
            return;
        }

        var topLeft = Avalonia.VisualExtensions.TranslatePoint(tvi, new Avalonia.Point(0, 0), DragOverlayCanvas);
        var treeOrigin = Avalonia.VisualExtensions.TranslatePoint(AnimTree, new Avalonia.Point(0, 0), DragOverlayCanvas);
        if (topLeft is null || treeOrigin is null)
        {
            RemoveFrameDropIndicators();
            return;
        }

        double treeRight = treeOrigin.Value.X + AnimTree.Bounds.Width;
        double y = topLeft.Value.Y + (anchor!.Value.Edge == ChainIndicatorEdge.Top ? 0 : tvi.Bounds.Height);
        RemoveDropBox();
        ShowDropLine(treeOrigin.Value.X, treeRight, y);
    }

    // ── Window-level OS file drop: open dropped .achx files as tabs ────────────
    //
    // Registered on the whole window (handledEventsToo) so an .achx dropped anywhere —
    // tab strip, editor canvas, or even over the tree — opens as a tab, matching
    // File > Open. These handlers act ONLY when the payload contains at least one
    // .achx; for any other payload they stay passive, leaving the tree's PNG-texture
    // drop (OnTreeDragOver / OnTreeDrop) untouched. handledEventsToo lets the DragOver
    // override the tree's "no drop" affordance when an .achx is dragged over the tree.

    private void WireWindowFileDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnWindowDragOver, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(DragDrop.DropEvent, OnWindowDrop, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private static IEnumerable<string?>? DroppedFilePaths(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles()?.Select(f => f.Path.LocalPath);

    private void OnWindowDragOver(object? sender, DragEventArgs e)
    {
        if (AchxDropProcessor.ContainsAchx(DroppedFilePaths(e)))
        {
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnWindowDrop(object? sender, DragEventArgs e)
    {
        // Includes native-tsx (#1140) paths alongside achx/achj (#1147) -- LoadAnimationFileAsync
        // dispatches either kind to the correct workflow via OpenProjectWorkflowAsync.
        // A drop target that took the files (a sequence's library) handled it; don't also open them.
        if (e.Handled) return;
        var projectFiles = AchxDropProcessor.SelectAchxFiles(DroppedFilePaths(e));
        if (projectFiles.Count == 0) return;  // not ours — leave the tree's PNG drop to run

        e.Handled = true;
        // LoadAnimationFileAsync de-dupes against already-open tabs (focuses instead of
        // duplicating); awaiting in sequence opens each file and leaves the last active.
        _ = RunGuardedAsync(async () =>
        {
            foreach (var path in projectFiles)
                await LoadAnimationFileAsync(path);
        }, "Open");
    }

    private static void LogSelectionPerf(string message) => AppLog.Task(LogCategories.SelectionPerf, message);

    private static void TimeSelectionPerf(string label, Action action)
    {
        if (!LogCategories.SelectionPerf.IsEnabled)
        {
            action();
            return;
        }
        var sw = Stopwatch.StartNew();
        action();
        sw.Stop();
        LogSelectionPerf($"  {label}: {sw.ElapsedMilliseconds}ms");
    }

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressTreeSelectionHandling) return;
        if (AnimTree.SelectedItem is not TreeNodeVm vm) return;

        // Any selection change that isn't our own Shift+Arrow range mutation re-anchors
        // range-select at the row Avalonia now reports as SelectedItem (matches Explorer:
        // a plain click, Ctrl+click, or native arrow-key move all become the new anchor).
        if (!_isApplyingShiftRangeSelection)
            _treeSelectionAnchor = vm;

        if (!_treeSelectionBurstActive)
        {
            // Leading edge: the first event in a (possible) burst is handled immediately and
            // synchronously, exactly like before this fix -- this is what every existing single-
            // selection-change caller (including code that changes selection again synchronously
            // right after, e.g. adding a shape right after a tree click) already depends on.
            _treeSelectionBurstActive = true;
            Dispatcher.UIThread.Post(EndTreeSelectionBurst);
            SyncTreeSelectionFromAnimTree(vm);
            return;
        }

        // A rapid multi-row gesture (Shift/Ctrl+Click range, our own Shift+Arrow extension) can
        // fire this event once PER ROW rather than once for the whole gesture -- syncing
        // ISelectedState (which cascades into the timeline strip, property panel, preview, and
        // status bar) on every one of those turns an O(1) selection into O(N) redundant rebuilds
        // (measured: a 40-chain select fired this 80 times, ~8s of UI-thread work). Once the
        // leading-edge event above has synced, every further event in the same burst is
        // coalesced into one trailing catch-up sync instead of reacting to every intermediate
        // step.
        LogSelectionPerf($"---- OnTreeSelectionChanged burst event: {AnimTree.SelectedItems.Count} tree items currently selected ----");
        _pendingTreeSelectionVm = vm;
    }

    private void EndTreeSelectionBurst()
    {
        _treeSelectionBurstActive = false;
        var vm = _pendingTreeSelectionVm;
        _pendingTreeSelectionVm = null;
        // No further event arrived after the leading-edge sync -- nothing to catch up on. This
        // is the common case (an ordinary single selection change), and skipping the trailing
        // sync here is what keeps it from replaying a now-stale selection over something else
        // that may have changed ISelectedState synchronously since (e.g. a command adding a
        // shape and selecting it).
        if (vm is null) return;

        LogSelectionPerf($"==== EndTreeSelectionBurst trailing sync: {AnimTree.SelectedItems.Count} tree items selected ====");
        SyncTreeSelectionFromAnimTree(vm);
    }

    /// <summary>
    /// Resolves a still-in-flight tree-selection burst immediately instead of waiting for its
    /// posted trailing sync. A rapid multi-row Ctrl+click fires <see cref="OnTreeSelectionChanged"/>
    /// once per row; only the first row is synced into <see cref="ISelectedState"/> right away, and
    /// the rest are buffered for a <c>Dispatcher.UIThread.Post</c> callback. Call this before any
    /// command consumes <c>SelectedNodes</c>/<c>SelectedChains</c>/<c>SelectedFrames</c> to delete
    /// or otherwise act on the current selection -- without it, the command could act on a stale,
    /// partial selection, and the still-pending callback would then run afterward and resync
    /// <c>SelectedNodes</c> from the tree's full (unchanged) selection, resurrecting rows the
    /// command may have just deleted. See issue #1172 (<see cref="HandleDelete"/>).
    /// </summary>
    private void FlushPendingTreeSelectionBurst()
    {
        if (_treeSelectionBurstActive)
            EndTreeSelectionBurst();
    }

    /// <summary>False for a chain, frame or shape that a command has removed from the project.</summary>
    private bool IsStillInModel(object data)
    {
        var acls = _projectManager.AnimationChainListSave;
        if (acls is null) return true;
        return data switch
        {
            AnimationChainSave chain => acls.AnimationChains.Contains(chain),
            AnimationFrameSave frame => _objectFinder.GetAnimationChainContaining(frame) is not null,
            ShapeSave shape => _objectFinder.GetAnimationFrameContaining(shape) is not null,
            _ => true,
        };
    }

    private void SyncTreeSelectionFromAnimTree(TreeNodeVm vm)
    {
        LogSelectionPerf($"==== SyncTreeSelectionFromAnimTree: {AnimTree.SelectedItems.Count} tree items selected ====");
        var overallSw = Stopwatch.StartNew();

        // The tree can still hold rows for items a command just deleted (the TreeView drops them
        // from its selection lazily). Syncing those back would resurrect deleted shapes, frames
        // or animations in the selection (#1824), so only rows still in the model are synced.
        // Nor the old row of an item that moved to another one.
        var liveData = AnimTree.SelectedItems
            .OfType<TreeNodeVm>()
            .Where(IsInTree)
            .Select(n => n.Data)
            .OfType<object>()
            .Where(IsStillInModel)
            .ToList();
        if (liveData.Count == 0) return;
        object primary = vm.Data is { } d && liveData.Contains(d) ? d : liveData[0];

        // Sync multi-select into SelectedState
        TimeSelectionPerf("SelectedNodes assignment (1st SelectionChanged dispatch)", () =>
            _selectedState.SelectedNodes = liveData);

        TimeSelectionPerf("RouteNodeSelection (2nd SelectionChanged dispatch)", () =>
            TreeBuilder.RouteNodeSelection(primary, _selectedState, _projectManager.AnimationChainListSave));

        LogSelectionPerf($"==== SyncTreeSelectionFromAnimTree done: {overallSw.ElapsedMilliseconds}ms ====");
    }

    // ── Files panel ───────────────────────────────────────────────────────────

    // Both trees' collapsed folders persist per tree root (#1207, #1209). The settings copy is
    // kept current on every toggle, so re-loading it before each rebuild is always safe.
    private static IEnumerable<string>? GetCollapsedFolders(Dictionary<string, List<string>> store, string? root) =>
        root is not null && store.TryGetValue(new FilePath(root).Standardized, out var keys) ? keys : null;

    private void StoreCollapsedFolders(Dictionary<string, List<string>> store, string? root, CollapsedFolderSet set)
    {
        if (root is null) return;

        var key = new FilePath(root).Standardized;
        if (set.Keys.Count == 0) store.Remove(key);
        else store[key] = set.Keys.ToList();
        SaveSettingsFile();
    }

    private void RefreshFilesPanel()
    {
        // ProjectFolderPath (#875) is the explicit "open project folder" -- it wins over the
        // achx-inferred ResolveFilesPanelRoot() fallback, and works with zero .achx tabs open.
        string? filesRoot = _projectManager.ProjectFolderPath ?? _projectManager.ResolveFilesPanelRoot();
        var referenced = TextureListBuilder.GetAvailableTextures(_projectManager.AnimationChainListSave);
        string? achxFolder = string.IsNullOrEmpty(_projectManager.FileName)
            ? null
            : new FilePath(_projectManager.FileName).GetDirectoryContainingThis().FullPath;
        _filesPanelRoot = filesRoot;
        FilesPanel.CollapsedFolders.Load(GetCollapsedFolders(_appSettings.CollapsedImageFolders, filesRoot));
        FilesPanel.Refresh(filesRoot, referenced, achxFolder);
        _pngFolderWatcher.Watch(filesRoot);
        ActiveFolderLabel.Text = TitleBarHelper.BuildActiveFolderDisplay(
            _projectManager.ProjectFolderPath, _projectManager.ResolveFilesPanelRoot());
    }

    // ── Tree refresh ──────────────────────────────────────────────────────────

    private void RefreshTreeView()
    {
        _suppressTreeSelectionHandling = true;
        try
        {
            var acls = _projectManager.AnimationChainListSave;
            if (acls is null) { _treeRoots.Clear(); RefreshFilesPanel(); return; }

            // Capture filter state BEFORE the diff mutates the tree: which chains are
            // currently visible, and which existing chains have nodes. Used for the
            // grow-only visibility recompute below.
            // NOTE: this reads PinnedVisible only — a chain visible *solely* via the
            // IsSelected half of the row's `PinnedVisible || IsSelected` binding is not
            // captured here. That's benign: SyncTreeSelection re-applies the selection
            // after the diff, so the selected row is re-shown regardless of PinnedVisible.
            var chains = acls.AnimationChains;
            var previouslyVisible = _treeRoots
                .Where(n => n.Data is AnimationChainSave && n.PinnedVisible)
                .Select(n => (AnimationChainSave)n.Data!)
                .ToList();
            var existingChains = new HashSet<AnimationChainSave>(
                _treeRoots.Where(n => n.Data is AnimationChainSave).Select(n => (AnimationChainSave)n.Data!),
                ReferenceEqualityComparer.Instance);
            var brandNew = chains.Where(c => !existingChains.Contains(c)).ToList();

            // Diff-update the root nodes instead of clearing and rebuilding, so each
            // chain's collapse state (and selection) survives copy/paste and reorder.
            TreeBuilder.SyncChainsInto(_treeRoots, chains, CurrentFrameLengthUnit);
            ApplyPendingPastedChainExpand();

            // Grow-only: never hide a chain that was visible; add newly-relevant ones.
            var visible = TreeBuilder.ComputeVisibleAfterModelChange(
                previouslyVisible, chains, _treeFilterQuery, brandNew);
            foreach (var node in _treeRoots)
                if (node.Data is AnimationChainSave c)
                    node.PinnedVisible = visible.Contains(c);

            RefreshTreeThumbnails();
            SyncTsxDecorationsIntoTree();

            // Re-select to keep visual state
            SyncTreeSelection();
        }
        finally
        {
            _suppressTreeSelectionHandling = false;
        }
    }

    /// <summary>
    /// Refreshes the tsx-only chain decorations: the exclamation icon from <see
    /// cref="IProjectManager.GetChainNamesWithTsxIssues"/> (issue #1140), the empty-animation
    /// warning (issue #1367) and the auto-name header style from <see
    /// cref="IProjectManager.IsChainNameAuto"/>. A no-op for an achx/achj project.
    /// </summary>
    private void SyncTsxDecorationsIntoTree()
    {
        TreeBuilder.ApplyValidationIssues(_treeRoots, _projectManager.GetChainNamesWithTsxIssues());
        TreeBuilder.ApplyEmptyAnimationWarnings(_treeRoots, _projectManager.IsNativeTsxProject);
        TreeBuilder.ApplyAutoNames(_treeRoots, _projectManager.IsChainNameAuto);
    }

    /// <summary>
    /// Fully rebuilds the tree from scratch, expanding only the chains named in
    /// <paramref name="expandedChainNames"/> (empty for a fresh, never-before-seen file,
    /// so it presents a scannable, collapsed overview). Used on .achx load (File &gt; Open,
    /// recent files, drag-drop, startup reopen, tab switch). Building the correct expand
    /// state up front — rather than collapsing here and correcting it once companion-file
    /// settings load — avoids a collapse-then-expand flicker on tab switch, since those two
    /// steps land in separate dispatcher jobs. Contrast with <see cref="RefreshTreeView"/>,
    /// which diff-updates and preserves each chain's collapse state across edits.
    /// </summary>
    private void RebuildTreeView(IReadOnlyList<string> expandedChainNames)
    {
        // Each tab has its own tree. Show the active tab's, and when it is still exactly the tree
        // this document would build (the usual tab switch back), keep it rather than clearing and
        // rebuilding it: realizing every row's controls was most of the cost of a tab switch.
        var acls = _projectManager.AnimationChainListSave;
        var tree = _tabManager.ActiveTab is { Kind: TabKind.Achx } activeTab ? TreeForTab(activeTab) : _noTabTree;
        ShowTree(tree);
        bool reuse = acls is not null && !tree.Stale && TreeBuilder.RootsMatchModel(tree.Roots, acls);
        tree.Stale = false;

        _suppressTreeSelectionHandling = true;
        try
        {
            if (reuse)
            {
                // The query may have changed since this tree was last shown.
                TreeBuilder.ApplyQueryFilter(_treeRoots, _treeFilterQuery);
                RefreshFilesPanel();
                RefreshTreeThumbnails();
                SyncTsxDecorationsIntoTree();
                // A cut can have been cancelled, or completed elsewhere, while this tree was hidden.
                SyncPendingCutHighlights();
                SyncTreeSelection();
                return;
            }

            _treeRoots.Clear();

            if (acls is null)
            {
                RefreshFilesPanel();
                return;
            }

            // All nodes are added (membership always mirrors the model); an active filter
            // is applied as per-node visibility so it persists across a full rebuild
            // without dropping nodes from the tree.
            foreach (var node in TreeBuilder.BuildTree(acls, expandedChainNames))
            {
                node.PinnedVisible = TreeBuilder.MatchesFilter(node.Header, _treeFilterQuery);
                _treeRoots.Add(node);
            }

            // #687: a full rebuild always creates fresh VMs, so expandedChainNames (the
            // companion file's saved *chain*-level state) is all that survives by default --
            // frame nodes with shape children collapse every time. Restore whatever richer,
            // in-session expand state (including those frame nodes) was captured for the tab
            // that is now active when it was last left (see the CaptureExpandState call sites
            // alongside every CaptureTabEditorState call).
            if (_tabManager.ActiveTab?.CachedTreeExpandState is { } expandState)
                TreeBuilder.ApplyExpandState(_treeRoots, expandState);

            RefreshFilesPanel();

            RefreshTreeThumbnails();
            SyncTsxDecorationsIntoTree();
            SyncTreeSelection();
        }
        finally
        {
            _suppressTreeSelectionHandling = false;
        }
    }

    private void RefreshChainNode(AnimationChainSave chain)
    {
        _suppressTreeSelectionHandling = true;
        try
        {
            var node = FindChainNode(chain);
            if (node is null)
            {
                // Brand-new node defaults to visible (never hide something just created).
                _treeRoots.Add(TreeBuilder.BuildChainNode(chain, CurrentFrameLengthUnit));
            }
            else
            {
                node.Header = chain.Name;
                node.Meta   = TreeBuilder.BuildChainMeta(chain, CurrentFrameLengthUnit);
                node.IsLocked = chain.IsLocked;
                node.IsAutoName = _projectManager.IsChainNameAuto(chain);
                TreeBuilder.SyncFramesInto(node, chain.Frames, CurrentFrameLengthUnit);
                // Grow-only: keep it visible if it already was, or if it now matches.
                node.PinnedVisible = node.PinnedVisible
                    || TreeBuilder.MatchesFilter(chain.Name, _treeFilterQuery);
            }
            // Striping is positional and cascades — recompute after a chain add/frame sync.
            TreeBuilder.RestripeRoots(_treeRoots);
            RefreshTreeThumbnails();
            SyncTreeSelection();
        }
        finally
        {
            _suppressTreeSelectionHandling = false;
        }
    }

    private void RefreshFrameNode(AnimationFrameSave frame)
    {
        var chain    = _objectFinder.GetAnimationChainContaining(frame);
        var chainNode = chain is null ? null : FindChainNode(chain);
        if (chainNode is null) return;
        var frameIndex = chain!.Frames.IndexOf(frame);

        var frameNode = chainNode.Children
            .FirstOrDefault(n => n.Data is AnimationFrameSave f && f == frame);

        var rebuiltFrameNode = TreeBuilder.BuildFrameNode(frame, CurrentFrameLengthUnit, frameIndex);

        // As in RefreshChainNode: a selected shape row that goes away is not a click, and the model's selection stays.
        bool prior = _suppressTreeSelectionHandling;
        _suppressTreeSelectionHandling = true;
        try
        {
            if (frameNode is null)
            {
                chainNode.Children.Add(rebuiltFrameNode);
            }
            else
            {
                frameNode.Header     = rebuiltFrameNode.Header;
                frameNode.Kind       = rebuiltFrameNode.Kind;
                frameNode.IsFrameNode = rebuiltFrameNode.IsFrameNode;
                frameNode.Meta       = rebuiltFrameNode.Meta;
                TreeBuilder.SyncShapesInto(frameNode, frame.ShapesSave);
            }
            // A row the user collapsed over the selection stays collapsed.
            SyncTreeSelection(expandAncestors: false);
        }
        finally { _suppressTreeSelectionHandling = prior; }
        // The chain node's Meta carries the total play time (#623), which a frame-length edit
        // changes — keep it in sync whenever a frame under it is refreshed.
        chainNode.Meta = TreeBuilder.BuildChainMeta(chain, CurrentFrameLengthUnit);
        // A new frame/shape node must inherit its chain group's zebra parity.
        TreeBuilder.RestripeRoots(_treeRoots);
        RefreshTreeThumbnails();
    }

    private TreeNodeVm? FindChainNode(AnimationChainSave chain) =>
        _treeRoots.FirstOrDefault(n => n.Data is AnimationChainSave c && c == chain);

    // ── Hot reload ────────────────────────────────────────────────────────────

    private void OnPngChangedOnDisk(string absolutePath)
    {
        _thumbnailService.InvalidatePath(absolutePath);
        // The loop below refreshes the visible tree's chain icons; the other tabs' trees would keep
        // the old ones, so they are rebuilt when their tab is next shown.
        MarkHiddenTreesStale();

        // Force-reload the wireframe texture if it matches the changed PNG, also when the last load of it failed
        if (string.Equals(WireframeCtrl.RequestedTexturePath,
            new FilePath(absolutePath).StandardizedCaseSensitive,
            StringComparison.OrdinalIgnoreCase))
        {
            WireframeCtrl.ForceReloadTexture();
        }

        // Invalidate all cached thumbnails for this path and rebuild tree icons
        foreach (var node in _treeRoots)
        {
            if (node.Data is AnimationChainSave chain &&
                chain.Frames.Count > 0 &&
                !string.IsNullOrEmpty(chain.Frames[0].TextureName))
            {
                // Force thumbnail regeneration regardless of source equality. The cached bitmap
                // was already dropped by InvalidatePath above; clearing the node fields makes the
                // change-detection in RefreshTreeThumbnails re-render from the reloaded sheet.
                node.Thumbnail = null;
                node.ThumbnailSource = null;
            }
        }
        RefreshTreeThumbnails();
        // A PNG changing on disk alters the thumbnail content without changing any frame field, so
        // the strip signature is unchanged. Force the next refresh to rebuild so stale crops are
        // regenerated from the invalidated cache (mirrors the tree-thumbnail reset above).
        _timelineSignature = null;
        RefreshTimelineStrip();
        _appCommands.RefreshAnimationFrameDisplay();
        RefreshFilesPanel();
        ShowInfo($"Reloaded {System.IO.Path.GetFileName(absolutePath)}");
    }

    /// <summary>
    /// Pixel size the chain first-frame thumbnail bitmap is baked at. Kept at twice the
    /// displayed icon size (the <c>TreeNodeIconSize</c> resource in MainWindow.axaml, 28px)
    /// so the <c>Image</c> control downsamples — which is crisp — instead of upscaling a
    /// too-small bitmap, which looks blurry. The 2× headroom also covers high-DPI displays.
    /// </summary>
    private const int TreeChainThumbnailPixelSize = 56;

    /// <summary>
    /// Regenerates each chain node's first-frame icon when its <see cref="ThumbnailSource"/>
    /// has changed — a frame reorder, first-frame texture swap, first-frame region edit, or
    /// first-frame delete. Chains with no frames fall back to the generic chain icon.
    /// Change-detected, so calling it from every tree-refresh path is cheap when nothing
    /// about a chain's first frame actually changed.
    /// </summary>
    private void RefreshTreeThumbnails()
    {
        foreach (var node in _treeRoots)
        {
            if (node.Data is not AnimationChainSave chain)
                continue;

            var source = ThumbnailSource.FromChain(chain, CurrentFrameLengthUnit);
            // Regenerate when the first-frame visual changed, or when we have a source
            // but no thumbnail yet (e.g. the texture was unresolvable on a prior pass).
            bool needsRegen = !Equals(source, node.ThumbnailSource)
                           || (source is not null && node.Thumbnail is null);
            if (!needsRegen)
                continue;

            // The previous bitmap (if any) is cache-owned — drop the reference, don't dispose it.
            // Tint by frame 0's effective color (nothing precedes it, so this is just its own set
            // channels) so the tree icon renders the frame the same way the preview/timeline does.
            node.Thumbnail = source is null
                ? null
                : _thumbnailService.GetFrameThumbnail(
                    chain.Frames[0], EffectiveFrameColor.Resolve(chain.Frames, 0), source.Value.Scale,
                    TreeChainThumbnailPixelSize, TreeChainThumbnailPixelSize);
            node.ThumbnailSource = source;
        }
    }

    private void SyncTreeSelection(bool expandAncestors = true)
    {
        if (_selectedState.SelectedNodes.Count > 1)
        {
            SyncTreeMultiSelection(_selectedState.SelectedNodes, expandAncestors);
            return;
        }

        // Shapes are more specific than frames — prefer them so clicking a circle or
        // rect in the tree (or preview panel) keeps the shape node highlighted.
        object? sel = _selectedState.SelectedShape
                   ?? _selectedState.SelectedFrame
                   ?? (object?)_selectedState.SelectedChain;

        var target = sel is not null ? TreeBuilder.FindNodeForData(_treeRoots, sel) : null;

        // Expand the selected node's ancestors so its row is visible even if its chain (or, for a
        // shape, its frame) was collapsed — e.g. a frame selected by scrubbing the timeline.
        // Avalonia does not auto-expand parents.
        if (sel is not null && expandAncestors)
            TreeBuilder.ExpandAncestorsOf(_treeRoots, sel);

        // Exact-match check (not just Contains): a stale multi-selection can already contain
        // target alongside other nodes, in which case Contains(target) alone would wrongly
        // treat the tree as already synced and leave the other nodes selected (#727).
        bool alreadySynced = target is not null
            && AnimTree.SelectedItems?.Count == 1
            && ReferenceEquals(AnimTree.SelectedItems[0], target);

        if (target is not null && !alreadySynced)
        {
            // This is a one-way push of model selection into the tree. Suppress OnTreeSelectionChanged
            // so the assignment doesn't loop back through SelectedNodes/RouteNodeSelection and re-fire
            // the whole SelectionChanged cascade (a second timeline + inspector rebuild) — and so it
            // can't clobber SelectedChain when selecting a frame under a collapsed chain (#452).
            // Save/restore rather than bare reset so nesting under another suppressed refresh is safe.
            bool prior = _suppressTreeSelectionHandling;
            _suppressTreeSelectionHandling = true;
            try
            {
                // Clear + Add (rather than just SelectedItem = target) so any other stale
                // selected nodes are actually dropped, mirroring SyncTreeMultiSelection.
                WithPreservedAnimTreeScroll(() =>
                {
                    AnimTree.SelectedItems!.Clear();
                    AnimTree.SelectedItems.Add(target);
                });
            }
            finally { _suppressTreeSelectionHandling = prior; }
        }
    }

    // The single-row timeline's fixed height (14px ruler + one ~38px frame-cell row).
    private const double SingleTimelineAreaHeight = 52;
    // Group-preview timeline area (#576): 14px ruler + 2.25 track rows (each row is 40px, see the
    // ChainTimelineTrackVm DataTemplate). 2 covers the common case fully; the partial 3rd row peeks
    // enough to make scrolling to further chains discoverable without growing past ~2.5 rows worth
    // of space. More chains scroll within GroupTimelineScrubHost's ScrollViewer.
    private const double GroupTimelineAreaHeight = 14 + 2.25 * 40;

    private void OnTimelineResizePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(TimelineResizeHandle).Properties.IsLeftButtonPressed) return;
        _timelineDragging = true;
        _timelineDragStartY = e.GetPosition(this).Y;
        _timelineDragStartHeight = TimelineDockGrid.Height;
        e.Pointer.Capture(TimelineResizeHandle);
        e.Handled = true;
    }

    private void OnTimelineResizeMoved(object? sender, PointerEventArgs e)
    {
        if (!_timelineDragging) return;
        double wanted = _timelineDragStartHeight + (_timelineDragStartY - e.GetPosition(this).Y);
        _userTimelineHeight = TimelineDockHeight.ClampDrag(wanted, PreviewCtrl.Bounds.Height);
        ApplyTimelineDockHeight(_timelineDefaultHeight, _timelineNeededHeight);
    }

    private void RefreshTimelineStrip()
    {
        // Multi-select group preview (#576): 2+ whole chains selected swaps the single-row strip
        // for a per-chain track stack. TimelineScrubSurface/GroupTimelineScrubHost occupy the same
        // grid cell, so only one is ever visible. TimelineDockGrid is also grown so the extra
        // track rows aren't clipped to the single-row strip's original fixed height — it's sized
        // directly (not via a RowDefinition) because it overlays the preview canvas instead of
        // sharing a row with it, so growing it never resizes/shifts the canvas (reported: selecting
        // a 2nd animation visibly shifted the centered preview). PreviewVScroll/PreviewHScroll's
        // Margin is kept in sync so their trough ends above the dock instead of running under it.
        bool groupActive = _selectedState.PreviewChains.Count >= 2;
        PlayPauseBtn.IsVisible = !groupActive; // group rows carry their own play/pause buttons
        TimelineScrubSurface.IsVisible = !groupActive;
        GroupTimelineScrubHost.IsVisible = groupActive;
        if (groupActive)
        {
            // The group timeline shows no keyframe lanes (#1478).
            ApplyTimelineDockHeight(
                GroupTimelineAreaHeight, 14 + _selectedState.PreviewChains.Count * GroupTimelineRowHeight);
            SetKeyframeLanes(TimelineLanePlan.None, groupActive: true);
            // Multiple chains have no single duration — keep the plain label (#623).
            TimelineHeaderLabel.Text = "TIMELINE";
            RefreshGroupTimelineTracks();
            return;
        }

        var chain = TimelineChainResolver.GetChain(_selectedState, _objectFinder);

        // Show the active chain's total play time next to the ruler label so the duration is
        // visible without adding up per-frame times (#623).
        TimelineHeaderLabel.Text = chain is { Frames.Count: > 0 }
            ? $"TIMELINE · {TimelineBuilder.FormatTotal(chain, CurrentFrameLengthUnit)}"
            : "TIMELINE";

        // Only clear-and-rebuild the cells when the frame structure (chain identity, count,
        // durations, or any thumbnail-affecting field) actually changed. A scrub that crosses a
        // frame boundary changes only the selection, so the signature stays equal and we keep the
        // existing cell VMs alive — skipping the per-frame Skia thumbnail regeneration and the
        // playhead-VM teardown that caused the visible pop/fall-behind (#452). The highlight and
        // playhead offset below run on every call regardless.
        var signature = TimelineStripSignature.From(chain, CurrentFrameLengthUnit);
        if (!signature.Equals(_timelineSignature))
        {
            RebuildTimelineStripCells(chain);
            _timelineSignature = signature;
        }

        // Keyframe flags and curves are not part of the signature, so the lanes are recomputed on every
        // refresh (an O(frames) pass) from the live cell widths.
        var cellWidths = _timelineFrames.Select(f => f.Width).ToList();
        SetKeyframeLanes(TimelineLanePlanner.Build(chain, _selectedState.SelectedShapes, cellWidths), groupActive: false);

        int preferred = TimelineChainResolver.GetPreferredFrameIndex(
            _selectedState, _objectFinder, chain, PreviewCtrl.Playback.CurrentFrameIndex);
        UpdateTimelineScrubber(preferred);
        // Drive the playhead from the live playback position so a paused/scrubbed frame keeps its
        // sub-frame offset instead of snapping to the cell's left edge (#432).
        ApplyScrubberOffsetFromPlayback(preferred);
    }

    // Each group track row's height, see the ChainTimelineTrackVm DataTemplate.
    private const double GroupTimelineRowHeight = 40;

    // Height the user dragged the dock to (#1575); null until the first drag.
    private double? _userTimelineHeight;
    private double _timelineDefaultHeight = SingleTimelineAreaHeight;
    private double _timelineNeededHeight = SingleTimelineAreaHeight;
    private double _timelineDragStartY;
    private double _timelineDragStartHeight;
    private bool _timelineDragging;

    private void ApplyTimelineDockHeight(double defaultHeight, double? neededHeight = null)
    {
        _timelineDefaultHeight = defaultHeight;
        _timelineNeededHeight = neededHeight ?? defaultHeight;
        double dockHeight = TimelineDockHeight.Resolve(_timelineDefaultHeight, _timelineNeededHeight, _userTimelineHeight);
        TimelineDockGrid.Height = dockHeight;
        PreviewVScroll.Margin = new Avalonia.Thickness(0, 0, 0, dockHeight);
        PreviewHScroll.Margin = new Avalonia.Thickness(0, 0, 0, dockHeight);
    }

    /// <summary>
    /// Shows the keyframe lanes of <paramref name="plan"/>, one row per keyframe group (a null lane hides its row): the
    /// Sprite's groups, or a selected shape's (#1489). The rows are rebuilt only when the plan's keys change, so a
    /// lane control survives refreshes of the same selection kind; an empty plan hides the rows it has. For the
    /// single-chain strip it sizes the dock to the cells plus the visible lanes, so a chain with no keyframes keeps the
    /// original strip height (#1478). The group timeline passes <paramref name="groupActive"/> and keeps its own height.
    /// </summary>
    private void SetKeyframeLanes(TimelineLanePlan plan, bool groupActive)
    {
        var keys = plan.Rows.Select(r => r.Key).ToList();
        if (keys.Count > 0 && !keys.SequenceEqual(_keyframeLaneKeys))
        {
            KeyframeLaneLabels.Children.Clear();
            KeyframeLanes.Children.Clear();
            foreach (string key in keys)
            {
                // MaxWidth is the transport row's width: this column is Auto-sized, so a long shape name (#1489)
                // must trim rather than push the strip right.
                var label = new TextBlock
                {
                    Name = key + "LaneLabel", Height = KeyframeLaneBuilder.LaneHeight, MaxWidth = 168,
                    FontSize = 9, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                };
                label.Bind(TextBlock.ForegroundProperty, label.GetResourceObservable("InkDim"));
                KeyframeLaneLabels.Children.Add(label);
                KeyframeLanes.Children.Add(new KeyframeLaneControl { Name = key + "Lane", ScrollOffset = TimelineScroll.Offset.X });
            }
            _keyframeLaneKeys = keys;
        }

        for (int i = 0; i < KeyframeLanes.Children.Count; i++)
        {
            var lane = (KeyframeLaneControl)KeyframeLanes.Children[i];
            var label = (TextBlock)KeyframeLaneLabels.Children[i];
            var row = i < plan.Rows.Count ? plan.Rows[i] : null;
            lane.Lane = row?.Lane;
            lane.IsVisible = label.IsVisible = row?.Lane is not null;
            label.Text = row?.Label ?? "";
            ToolTip.SetTip(label, label.Text);
        }
        if (groupActive) return;
        ApplyTimelineDockHeight(SingleTimelineAreaHeight + plan.VisibleCount * KeyframeLaneBuilder.LaneHeight);
    }

    // The keys of the lane rows now built, see SetKeyframeLanes.
    private List<string> _keyframeLaneKeys = new();

    private void RebuildTimelineStripCells(AnimationChainSave? chain)
    {
        // Timeline thumbnails are cache-owned by the ThumbnailService, so just drop the cells —
        // no per-cell dispose (that would invalidate a bitmap a later cache hit returns).
        _timelineFrames.Clear();

        foreach (var item in TimelineBuilder.BuildFrameItems(chain, CurrentFrameLengthUnit))
            _timelineFrames.Add(item);
        _timelineEffectivePps = TimelineBuilder.ComputeEffectivePixelsPerSecond(chain, CurrentFrameLengthUnit);

        // Populate frame thumbnails (texture crop tinted by the frame's effective color, no shapes).
        // Resolve all effective colors in one O(n) pass here — on data change, never in the playback
        // loop. Cells whose effective color is unchanged hit the ThumbnailService cache and skip re-render.
        if (chain is not null)
        {
            var colors = EffectiveFrameColor.ResolveAll(chain.Frames);
            var scales = KeyframeSampler.FrameStartScales(chain, CurrentFrameLengthUnit);
            for (int i = 0; i < chain.Frames.Count && i < _timelineFrames.Count; i++)
                _timelineFrames[i].Thumbnail = _thumbnailService.GetFrameThumbnail(chain.Frames[i], colors[i], scales[i], 22, 18);
        }

        // Cells were just recreated, so no frame is current until UpdateTimelineScrubber runs.
        _currentTimelineFrameIndex = -1;
    }

    private void ApplyScrubberOffsetFromPlayback(int frameIndex)
    {
        if (frameIndex < 0 || frameIndex >= _timelineFrames.Count) return;
        double elapsed = PreviewCtrl.Playback.FrameElapsed;
        double travelWidth = Math.Max(0, _timelineFrames[frameIndex].Width - TimelineFrameVm.PlayheadWidth);
        _timelineFrames[frameIndex].ScrubberOffset = Math.Min(elapsed * _timelineEffectivePps, travelWidth);
    }

    // ── Multi-select group preview timeline (#576) ──────────────────────────────

    /// <summary>
    /// Rebuilds the per-chain track rows from <see cref="PreviewControl.GroupTracks"/>. Fired by
    /// <see cref="PreviewControl.GroupTracksChanged"/> — only when the group's chain membership
    /// actually changes, not on every render or unrelated selection change.
    /// </summary>
    // Tracks what the group timeline's rows were last built from -- one TimelineStripSignature per
    // row, same per-chain content signature the single-chain strip already uses (#452). This
    // method's own doc comment says it should only run "when the group's chain membership actually
    // changes," but RefreshTimelineStrip calls it on every refresh regardless (any selection
    // change, not just a group-membership change) -- without this guard, selecting anything while
    // a large group is active re-rebuilds every row's frame VMs and thumbnails for nothing
    // (measured: 40 chains, ~20-35ms per redundant rebuild, several of these back to back after a
    // large multi-select settles).
    private IReadOnlyList<TimelineStripSignature>? _groupTimelineSignature;

    private void RefreshGroupTimelineTracks()
    {
        var overallSw = Stopwatch.StartNew();
        var groupTracks = PreviewCtrl.GroupTracks;

        var newSignature = groupTracks.Select(t => TimelineStripSignature.From(t.Chain, CurrentFrameLengthUnit)).ToList();
        if (_groupTimelineSignature != null && newSignature.SequenceEqual(_groupTimelineSignature))
        {
            RefreshGroupTimelineScrubbers();
            LogSelectionPerf($"    RefreshGroupTimelineTracks: SKIPPED (signature unchanged), {overallSw.ElapsedMilliseconds}ms");
            return;
        }
        _groupTimelineSignature = newSignature;

        _groupTimelineTracks.Clear();

        // Shared across every row (#1056) so a frame of equal duration renders at equal width in
        // every chain's row, instead of each chain scaling independently to its own shortest frame.
        double sharedPps = TimelineBuilder.ComputeSharedEffectivePixelsPerSecond(
            PreviewCtrl.GroupTracks.Select(t => t.Chain), CurrentFrameLengthUnit);

        LogSelectionPerf($"    RefreshGroupTimelineTracks: {groupTracks.Count} tracks, sharedPps computed at {overallSw.ElapsedMilliseconds}ms");

        long buildMs = 0, colorMs = 0, thumbMs = 0;
        int frameCount = 0, thumbCount = 0;
        var stepSw = new Stopwatch();
        foreach (var (chain, _) in groupTracks)
        {
            stepSw.Restart();
            var track = new ChainTimelineTrackVm(chain, TimelineBuilder.BuildFrameItems(chain, sharedPps, CurrentFrameLengthUnit));
            buildMs += stepSw.ElapsedMilliseconds;
            frameCount += track.Frames.Count;

            if (chain.Frames.Count > 0)
            {
                stepSw.Restart();
                var colors = EffectiveFrameColor.ResolveAll(chain.Frames);
                var scales = KeyframeSampler.FrameStartScales(chain, CurrentFrameLengthUnit);
                colorMs += stepSw.ElapsedMilliseconds;

                for (int i = 0; i < chain.Frames.Count && i < track.Frames.Count; i++)
                {
                    stepSw.Restart();
                    track.Frames[i].Thumbnail = _thumbnailService.GetFrameThumbnail(chain.Frames[i], colors[i], scales[i], 22, 18);
                    thumbMs += stepSw.ElapsedMilliseconds;
                    thumbCount++;
                }
            }
            _groupTimelineTracks.Add(track);
        }
        LogSelectionPerf($"    RefreshGroupTimelineTracks loop: {frameCount} total frames, BuildFrameItems={buildMs}ms, ResolveAll(colors)={colorMs}ms, GetFrameThumbnail={thumbMs}ms across {thumbCount} calls");

        stepSw.Restart();
        RefreshGroupTimelineScrubbers();
        LogSelectionPerf($"    RefreshGroupTimelineTracks: RefreshGroupTimelineScrubbers={stepSw.ElapsedMilliseconds}ms, TOTAL={overallSw.ElapsedMilliseconds}ms");
    }

    /// <summary>
    /// Updates every track's current-frame highlight and sub-frame playhead offset from its own
    /// PlaybackController. Fired by <see cref="PreviewControl.GroupPlaybackTicked"/> on every
    /// group-mode timer tick and after a per-track scrub.
    /// </summary>
    private void RefreshGroupTimelineScrubbers()
    {
        // Must match the shared pps RefreshGroupTimelineTracks built the frame widths with (#1056) —
        // recomputing per-chain here would desync the sub-frame playhead offset from those widths.
        double sharedPps = TimelineBuilder.ComputeSharedEffectivePixelsPerSecond(
            PreviewCtrl.GroupTracks.Select(t => t.Chain), CurrentFrameLengthUnit);

        foreach (var (chain, playback) in PreviewCtrl.GroupTracks)
        {
            var track = _groupTimelineTracks.FirstOrDefault(t => ReferenceEquals(t.Chain, chain));
            if (track is null || track.Frames.Count == 0) continue;

            track.IsPlaying = PreviewCtrl.IsTrackPlaying(chain);
            int idx = Math.Clamp(playback.CurrentFrameIndex, 0, track.Frames.Count - 1);
            for (int i = 0; i < track.Frames.Count; i++)
                track.Frames[i].IsCurrent = i == idx;

            double travelWidth = Math.Max(0, track.Frames[idx].Width - TimelineFrameVm.PlayheadWidth);
            track.Frames[idx].ScrubberOffset = Math.Min(playback.FrameElapsed * sharedPps, travelWidth);
        }
    }


    private void OnGroupTrackPlayPauseClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ChainTimelineTrackVm track })
            PreviewCtrl.ToggleTrackPlayPause(track.Chain);
    }
    private (ChainTimelineTrackVm Track, ItemsControl FramesList)? FindGroupTrackAndFramesList(PointerEventArgs e)
    {
        if (e.Source is not Avalonia.Visual source) return null;
        var self = new[] { source }.Concat(source.GetVisualAncestors());
        var framesList = self.OfType<ItemsControl>().FirstOrDefault(ic => ic.Name == "TrackFramesList");
        return framesList?.DataContext is ChainTimelineTrackVm track ? (track, framesList) : null;
    }

    private void OnGroupTimelinePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(GroupTimelineTracks).Properties.IsLeftButtonPressed) return;
        var hit = FindGroupTrackAndFramesList(e);
        if (hit is null) return;

        _isGroupTimelineScrubbing = true;
        _groupScrubTrack = hit.Value.Track;
        _groupScrubFramesList = hit.Value.FramesList;
        e.Pointer.Capture(GroupTimelineTracks);
        ScrubGroupTimelineToPointer(e);
    }

    private void OnGroupTimelinePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_isGroupTimelineScrubbing) ScrubGroupTimelineToPointer(e);
    }

    private void OnGroupTimelinePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isGroupTimelineScrubbing) return;
        _isGroupTimelineScrubbing = false;
        _groupScrubTrack = null;
        _groupScrubFramesList = null;
        e.Pointer.Capture(null);
    }

    /// <summary>
    /// Scrubs the track captured at press time to the pointer's position within its own frames
    /// list. Position is resolved against the captured <see cref="_groupScrubFramesList"/>, not
    /// <c>e.Source</c>, since pointer capture keeps routing move/release events to
    /// <c>GroupTimelineTracks</c> regardless of which row is physically under the cursor.
    /// </summary>
    private void ScrubGroupTimelineToPointer(PointerEventArgs e)
    {
        var track = _groupScrubTrack;
        var framesList = _groupScrubFramesList;
        if (track is null || framesList is null || track.Frames.Count == 0) return;

        double contentX = e.GetPosition(framesList).X;
        var widths = new double[track.Frames.Count];
        for (int i = 0; i < widths.Length; i++) widths[i] = track.Frames[i].Width;

        var result = TimelineScrubMapper.Resolve(contentX, widths);
        // Fires GroupPlaybackTicked synchronously, which refreshes every track's playhead.
        PreviewCtrl.ScrubGroupTrack(track.Chain, result.FrameIndex, result.Fraction);
    }

    private void UpdateTimelineScrubber(int frameIndex)
    {
        if (_timelineFrames.Count == 0)
        {
            _currentTimelineFrameIndex = -1;
            return;
        }

        var clampedIndex = Math.Clamp(frameIndex, 0, _timelineFrames.Count - 1);
        if (_currentTimelineFrameIndex == clampedIndex)
            return;

        if (_currentTimelineFrameIndex >= 0 &&
            _currentTimelineFrameIndex < _timelineFrames.Count)
        {
            _timelineFrames[_currentTimelineFrameIndex].IsCurrent = false;
        }

        _timelineFrames[clampedIndex].IsCurrent = true;
        _currentTimelineFrameIndex = clampedIndex;
    }

    // ── Context menu ──────────────────────────────────────────────────────────

    /// <summary>
    /// Tunnel-phase PointerPressed: selects the tree node under the pointer on right-click so the
    /// context menu always acts on the item the user actually right-clicked, not the previous selection.
    /// On left-button double-click over a frame node, centres the wireframe on that frame.
    /// We do NOT set e.Handled so normal selection and context-menu logic continues afterward.
    /// </summary>
    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(AnimTree).Properties;

        if (props.IsRightButtonPressed)
        {
            // e.Source is the innermost visual under the pointer (e.g. the TextBlock in the DataTemplate).
            // Walk up the visual tree to find the containing TreeViewItem.
            if (e.Source is not Control src) return;
            var tvi = src.FindAncestorOfType<TreeViewItem>(includeSelf: true);
            // Right-clicking a node that's already part of the current multi-selection must
            // leave the whole selection intact (Explorer-style) so the context menu acts on the
            // whole group. Only collapse to just this node when it isn't already selected.
            if (tvi?.DataContext is TreeNodeVm vm && !AnimTree.SelectedItems.Contains(vm))
                AnimTree.SelectedItem = vm;
        }
        else if (props.IsLeftButtonPressed)
        {
            ReplayRevealIfReclick(e);
        }

        if (props.IsLeftButtonPressed && e.ClickCount == 1)
        {
            // A press on a button embedded in the row template (lock-btn, add-frame-btn) is that
            // button's own click, not a press on the row -- let it flow through untouched.
            // Otherwise this handler treats it as a row press: when the row is already part of a
            // multi-selection, the branches below capture the pointer and mark the event Handled
            // to defer to a single-select-on-release, which both suppresses the button's Click
            // and collapses the multi-selection down to just this row on release (#1042).
            if (e.Source is Control btnSrc && btnSrc.FindAncestorOfType<Button>(includeSelf: true) is not null)
                return;

            ClearShapeDragCandidate();

            // Arm a frame-drag candidate. Snapshot the selection BEFORE the TreeView mutates
            // it on press, so dragging a frame that is part of a multi-selection can move the
            // whole set. Tunnel phase runs ahead of the TreeView's own selection handling.
            if (e.Source is Control src &&
                src.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext
                    is TreeNodeVm { Data: AnimationFrameSave frame })
            {
                ClearChainDragCandidate();
                _frameDragCandidate = frame;
                _frameDragPressPoint = e.GetPosition(AnimTree);
                _frameDragPressArgs = e;
                _frameDragSelectionSnapshot = new List<object>(_selectedState.SelectedNodes);

                // Pressing a frame that's part of a frame multi-selection (no modifiers) must
                // not collapse the selection — otherwise a drag would only move one frame. Mark
                // the press handled to suppress the TreeView's select-on-press, capture so the
                // move/release still arrive here, and defer the single-select to release if no
                // drag happens. Ctrl/Shift presses fall through to normal selection editing.
                bool noModifiers = !_commandModifier.IsHeld(e.KeyModifiers) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                if (noModifiers &&
                    FrameDropResolver.IsFrameMultiSelectionContaining(_frameDragSelectionSnapshot, frame))
                {
                    _pendingSingleSelectFrame = frame;
                    e.Pointer.Capture(AnimTree);
                    e.Handled = true;
                }
                else
                {
                    _pendingSingleSelectFrame = null;
                }
            }
            else if (e.Source is Control chainSrc &&
                chainSrc.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext
                    is TreeNodeVm { Data: AnimationChainSave chain })
            {
                // Arm a chain-drag candidate. Snapshot the selection BEFORE the TreeView mutates
                // it on press, so dragging a chain that is part of a multi-selection can move
                // the whole set. Tunnel phase runs ahead of the TreeView's own selection handling.
                ClearFrameDragCandidate();
                _chainDragCandidate = chain;
                _chainDragPressPoint = e.GetPosition(AnimTree);
                _chainDragPressArgs = e;
                _chainDragSelectionSnapshot = new List<object>(_selectedState.SelectedNodes);

                // Pressing a chain that's part of a chain multi-selection (no modifiers) must
                // not collapse the selection — otherwise a drag would only move one chain. Mark
                // the press handled to suppress the TreeView's select-on-press, capture so the
                // move/release still arrive here, and defer the single-select to release if no
                // drag happens. Ctrl/Shift presses fall through to normal selection editing.
                bool noModifiers = !_commandModifier.IsHeld(e.KeyModifiers) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                if (noModifiers &&
                    ChainDropResolver.IsChainMultiSelectionContaining(_chainDragSelectionSnapshot, chain))
                {
                    _pendingSingleSelectChain = chain;
                    e.Pointer.Capture(AnimTree);
                    e.Handled = true;
                }
                else
                {
                    _pendingSingleSelectChain = null;
                }
            }
            else if (e.Source is Control shapeSrc &&
                shapeSrc.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext
                    is TreeNodeVm { Data: AARectSave or CircleSave or PolygonSave } shapeVm)
            {
                ClearFrameDragCandidate();
                ClearChainDragCandidate();
                _shapeDragCandidate = shapeVm.Data;
                _shapeDragPressPoint = e.GetPosition(AnimTree);
                _shapeDragPressArgs = e;
            }
            else
            {
                ClearFrameDragCandidate();
                ClearChainDragCandidate();
                ClearShapeDragCandidate();
            }
        }
        else if (props.IsLeftButtonPressed && e.ClickCount == 2)
        {
            if (e.Source is not Control src) return;
            var tvi = src.FindAncestorOfType<TreeViewItem>(includeSelf: true);
            if (tvi?.DataContext is TreeNodeVm { Data: AnimationFrameSave } frameVm)
            {
                // Post at Background priority so we run after the higher-priority
                // SelectionChanged → RefreshAll dispatch has completed.  This prevents
                // a same-texture RefreshAll from overwriting our queued scroll.
                // The shared handler centers both panels; the DoubleTapped route never
                // reaches a frame row's press (#1925), so this is the only path that fires.
                Dispatcher.UIThread.Post(
                    () => HandleAnimTreeNodeDoubleTap(frameVm),
                    DispatcherPriority.Background);
            }
            else if (tvi?.DataContext is TreeNodeVm chainVm && chainVm.Data is AnimationChainSave chain
                && src is not TextBlock { Name: "RowHeaderLabel" }
                && src.FindAncestorOfType<Button>(includeSelf: true) is null)
            {
                // Double-click on blank chain-row space (not the label, not the Add-Frame
                // button) → focus its frames (#716). Must intercept here, at Tunnel-phase
                // PointerPressed — same reason the frame-centering branch above lives here
                // rather than on DoubleTappedEvent: Avalonia's TreeViewItem toggles IsExpanded
                // from its own ClickCount==2 pointer handling before a Bubble-registered
                // DoubleTappedEvent handler on an ancestor like AnimTree ever sees the event,
                // so OnAnimTreeDoubleTapped's chain case was effectively unreachable in practice.
                HandleAnimTreeNodeDoubleTap(chainVm, isLabelDoubleTap: false);
                e.Handled = true;
            }
        }
    }

    /// <summary>
    /// Replays the selection reveal when a left press on a tree row reproduces the highlighted
    /// set it found (#716). WireframeControl's per-frame diffing (#1027) only starts a frame's
    /// reveal the first time it becomes highlighted, so re-clicking the selected frame, the lone
    /// frame of a selected single-frame chain, or the selected chain would otherwise no-op. Runs
    /// for every ClickCount: the 2nd, 3rd, ... press of a rapid burst is still a click.
    /// Only fires when the *pre-click* highlight already matches: this runs synchronously at
    /// Tunnel-phase, before AnimTree's selection update and the async SelectionChanged→RefreshFrames
    /// catch-up, so replaying on a switch to a *different* node would flash the previous node's
    /// rects growing before the highlight moves.
    /// </summary>
    private void ReplayRevealIfReclick(PointerPressedEventArgs e)
    {
        // A press on a button embedded in the row template is that button's click, not a row click.
        if (e.Source is not Control src || src.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;

        switch (src.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext)
        {
            case TreeNodeVm { Data: AnimationFrameSave frame } when WireframeCtrl.IsSoleHighlightedFrame(frame):
                WireframeCtrl.ReplaySelectionReveal();
                break;
            // SelectedFrame must be null too: with a frame of this chain selected, clicking the
            // chain is a real set change (one frame to all), which the async catch-up handles.
            case TreeNodeVm { Data: AnimationChainSave chain }
                when ReferenceEquals(_selectedState.SelectedChain, chain) && _selectedState.SelectedFrame is null:
                WireframeCtrl.ReplaySelectionReveal();
                break;
        }
    }

    /// <summary>Puts <paramref name="text"/> on the system clipboard; shared by every Copy Qualified Name and Copy Full Path menu item.</summary>
    internal void CopyTextToClipboard(string text) =>
        _ = RunGuardedAsync(() => TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask, "Copy");

    private void OnTreeContextMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (AnimTree.ContextMenu is null) return;
        AnimTree.ContextMenu.Items.Clear();

        var vm = AnimTree.SelectedItem as TreeNodeVm;
        var data = vm?.Data;

        // Rename and the chain-duplicate flip variants need the tree's visual nodes / a
        // captured node reference, so they stay host callbacks rather than moving into the
        // shared plan.
        Action? rename = data switch
        {
            AARectSave rect          => () => BeginInlineRename(vm!, rect.Name),
            ShapeSave shape          => () => BeginInlineRename(vm!, shape.Name),
            AnimationChainSave chain => () => BeginInlineRenameSelected(chain),
            _                        => null
        };
        Action<ChainFlip>? duplicateChainFlip = data is AnimationChainSave flipChain
            ? flip => HandleDuplicateChainsFlip(flipChain, flip)
            : null;

        var actions = new TreeMenuActions(
            Copy: () => _ = HandleCopyAsync(),
            Cut: () => _ = HandleCutAsync(),
            Paste: () => _ = HandlePasteAsync(),
            Duplicate: HandleDuplicate,
            Delete: HandleDelete,
            Rename: rename,
            AddAnimation: AddAnimationChainAndBeginInlineRename,
            DuplicateChainFlip: duplicateChainFlip,
            CopyText: CopyTextToClipboard);

        var plan = TreeMenuPlanBuilder.Build(data, _appCommands, _selectedState, _objectFinder, _projectManager, actions);
        // Host slots get the real dialog/filesystem menu item (see TreeMenuHostSlot — these
        // four stay desktop-only until issue #756).
        TreeMenuRenderer.Render(plan, AnimTree.ContextMenu!.Items, slot => AddHostSlotItem(slot, data));
    }

    private void AddHostSlotItem(TreeMenuHostSlot slot, object? nodeData)
    {
        switch (slot)
        {
            case TreeMenuHostSlot.AdjustFrameTime when nodeData is AnimationChainSave chain:
                AddMenuItem("Adjust Frame Time…", TreeMenuIcon.FrameTime, () => AskAdjustFrameTime(chain));
                break;
            case TreeMenuHostSlot.AddMultipleFrames when nodeData is AnimationChainSave chain:
                AddMenuItem("Add Multiple Frames…", TreeMenuIcon.Frame, () => _ = RunGuardedAsync(() => AskAddMultipleFramesAsync(chain), "Add Multiple Frames"));
                break;
            case TreeMenuHostSlot.AdjustOffsets when nodeData is AnimationChainSave chain:
                AddMenuItem("Adjust Offsets…", TreeMenuIcon.Offsets, () => _ = RunGuardedAsync(() => AskAdjustOffsetsAsync(chain), "Adjust Offsets"));
                break;
            case TreeMenuHostSlot.ViewTextureInExplorer when nodeData is AnimationFrameSave frame:
                AddMenuItem("Reveal Texture in File Manager", TreeMenuIcon.RevealFile, () => ViewTextureInExplorer(frame));
                break;
        }
    }

    private void AddMenuItem(string header, TreeMenuIcon icon, Action onClick) =>
        AnimTree.ContextMenu!.Items.Add(TreeMenuRenderer.CreateMenuItem(header, onClick, icon));

    private void AskAdjustFrameTime(AnimationChainSave chain)
    {
        _ = RunGuardedAsync(() => EditorDialogs.ShowAdjustFrameTimeAsync(_dialogHost, _appCommands, chain, CurrentFrameLengthUnit), "Adjust Frame Time");
    }

    // ── Frame events (#1121) ──────────────────────────────────────────────────

    private void WireFrameEventsSection()
    {
        PropFrameEvents.AddRequested += () =>
        {
            if (_selectedState.SelectedFrame is { } frame) _appCommands.AddFrameEvent(frame, "Event");
        };
        PropFrameEvents.EditCommitted += (index, name, data) =>
        {
            if (_selectedState.SelectedFrame is not { } frame) return;
            var current = frame.Events[index];
            if (RefuseUnstorable(name, current.Name) || RefuseUnstorable(data, current.Data)) return;
            _appCommands.SetFrameEvent(frame, index, name, data);
        };
        _commitTyped.Add(PropFrameEvents, PropFrameEvents.CommitTypedText);
        PropFrameEvents.RemoveRequested += index =>
        {
            if (_selectedState.SelectedFrame is { } frame) _appCommands.RemoveFrameEvent(frame, index);
        };
    }

    // Events are per frame, so a multi-frame selection shows a hint instead of one frame's list.
    // Hidden for a native tsx project, which can't store events (see AppCommands.IsAchxOnlyEditBlocked).
    private void RefreshFrameEventsSection(AnimationFrameSave? frame)
    {
        PropEventsSection.IsVisible = !_projectManager.IsNativeTsxProject;
        PropFrameEvents.ShowEvents(frame is not null && _selectedState.SelectedFrames.Count <= 1 ? frame.Events : null);
    }

    // ── Property panel wiring ─────────────────────────────────────────────────

    private void WirePropertyPanel()
    {
        CommitNameOnLeave(PropChainName);
        PropChainLocked.IsCheckedChanged += (_, _) => ApplyChainLocked();
        PropChainLoop.IsCheckedChanged += (_, _) => ApplyChainLoop();
        PropChainPingPong.IsCheckedChanged += (_, _) => ApplyChainPlaybackMode(PropChainPingPong, _appCommands.SetChainsPingPong);
        PropChainReverse.IsCheckedChanged += (_, _) => ApplyChainPlaybackMode(PropChainReverse, _appCommands.SetChainsReverse);
        PropChainPlacedTile.ValueChanged += (_, _) => ApplyChainTsxOwnerTileId();
        PropChainTsxOwnerSyncButton.Click += (_, _) => SyncChainTsxOwnerTileIdToFirstFrame();
        PropFrameFlipH.IsCheckedChanged += (_, _) => ApplyFrameFlip();
        PropFrameFlipV.IsCheckedChanged += (_, _) => ApplyFrameFlip();
        PropFrameFlipD.IsCheckedChanged += (_, _) => ApplyFrameFlip();
        CommitLive(ApplyFrameLen, PropFrameLen);
        CommitLive(ApplyFrameOffset, PropFrameOffsetX, PropFrameOffsetY);
        PropFrameOffsetKeyframe.KeyframeToggled += isKeyframe => ApplyKeyframeToggled(KeyframeGroup.Offset, isKeyframe);
        PropFrameOffsetKeyframe.CurveChosen     += curve => ApplyKeyframeCurve(KeyframeGroup.Offset, curve);
        CommitLive(ApplyFrameScale, PropFrameScaleX, PropFrameScaleY);
        PropFrameScaleKeyframe.KeyframeToggled += isKeyframe => ApplyKeyframeToggled(KeyframeGroup.Scale, isKeyframe);
        PropFrameScaleKeyframe.CurveChosen     += curve => ApplyKeyframeCurve(KeyframeGroup.Scale, curve);
        PropFrameColorKeyframe.KeyframeToggled     += isKeyframe => ApplyKeyframeToggled(KeyframeGroup.Color, isKeyframe);
        PropFrameColorKeyframe.CurveChosen         += curve => ApplyKeyframeCurve(KeyframeGroup.Color, curve);
        WireShapeKeyframe(PropRectOffsetKeyframe, ShapeKeyframeGroup.Offset, () => InspectorShapes(_selectedState.SelectedRectangles));
        WireShapeKeyframe(PropRectSizeKeyframe, ShapeKeyframeGroup.Size, () => InspectorShapes(_selectedState.SelectedRectangles));
        WireShapeKeyframe(PropCircleOffsetKeyframe, ShapeKeyframeGroup.Offset, () => InspectorShapes(_selectedState.SelectedCircles));
        WireShapeKeyframe(PropCircleSizeKeyframe, ShapeKeyframeGroup.Size, () => InspectorShapes(_selectedState.SelectedCircles));
        WireShapeKeyframe(PropPolygonOffsetKeyframe, ShapeKeyframeGroup.Offset, () => InspectorShapes(_selectedState.SelectedPolygons));
        WireShapeKeyframe(PropPolygonPointsKeyframe, ShapeKeyframeGroup.Points, () => InspectorShapes(_selectedState.SelectedPolygons));
        // Color/alpha channels commit one undo entry on edit completion (focus loss / Enter), not
        // per keystroke — NumericUpDown raises ValueChanged on every keypress while typing (#445).
        CommitOnLeave(ApplyFrameColor, PropFrameColorR, PropFrameColorG, PropFrameColorB);
        CommitOnLeave(ApplyFrameAlpha, PropFrameColorA);
        PropFrameColorMode.SelectionChanged += (_, _) => ApplyFrameColorOperation();
        // Delete/Backspace clears the mode back to inherited, as deleting a color channel's text does.
        PropFrameColorMode.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Delete or Key.Back)) return;
            ApplyFrameColorOperation(null);
            e.Handled = true;
        };
        CommitLive(ApplyFramePixelCoords, PropFramePositionX, PropFramePositionY, PropFrameSizeW, PropFrameSizeH);
        CommitNameOnLeave(PropRectName);
        CommitLive(ApplyRectProps, PropRectOffsetX, PropRectOffsetY, PropRectSizeX, PropRectSizeY);
        CommitNameOnLeave(PropCircleName);
        CommitLive(ApplyCircleProps, PropCircleOffsetX, PropCircleOffsetY, PropCircleRadius);
        CommitNameOnLeave(PropShapesName);
        CommitLive(ApplyMixedShapeProps, PropShapesOffsetX, PropShapesOffsetY);
        WireShapeKeyframe(PropShapesOffsetKeyframe, ShapeKeyframeGroup.Offset, () => InspectorMixedShapes());
        CommitNameOnLeave(PropPolygonName);
        CommitLive(ApplyPolygonProps, PropPolygonOffsetX, PropPolygonOffsetY);
        PropPolygonAddVertex.Click += (_, _) => AddPolygonVertexFromInspector();

        CommitNameOnLeave(PropTextureName);
        PropTextureBrowseBtn.Click += (_, _) => _ = RunGuardedAsync(BrowseForFrameTexture, "Select Texture");

        // #897: every field above commits on ValueChanged so the wireframe/preview updates live as
        // the user types or scrolls the wheel; each commit coalesces with the previous one for the
        // same field group into a single undo entry (see IUndoableCommand.CoalesceGroup), until LostFocus
        // or Enter ends that entry so the next edit, even to the same field, starts a fresh one.
        InspectorUndoSteps.Wire(AchxInspector, _appCommands.SealPendingEdits);
        WireTokenFields();
    }

    // The field whose edit is being committed, with the relative edit when it is one. The Apply methods read the fields
    // through EditOf and NameOf, so a commit never sends a value that another field of the group merely shows.
    private (Control Field, NumericEdit? Relative)? _committing;

    private void CommitField(Control field, Action apply, NumericEdit? relative = null)
    {
        var outer = _committing;
        _committing = (field, relative);
        try { apply(); }
        finally { _committing = outer; }
    }

    // Per wired Inspector field, what Enter in it commits, for the ways of leaving the document that take no focus off it.
    private readonly ConditionalWeakTable<Control, Action> _commitTyped = new();

    // Commits as the value changes, so the canvas follows the typing.
    private void CommitLive(Action apply, params Control[] fields)
    {
        foreach (var field in fields)
        {
            if (field is FlankerNumericField flanker)
            {
                flanker.ValueChanged += (_, _) => CommitField(field, apply);
                _commitTyped.Add(flanker, () => flanker.CommitText(flanker.TypedText));
            }
            else if (field is NumericUpDown box)
            {
                _commitTyped.Add(box, () => NumericExpressionInput.Commit(box));
                box.ValueChanged += (_, _) => CommitField(field, apply);
                // A cleared box commits nothing, so leaving it shows the value again.
                box.LostFocus += (_, _) => { if (box.Value is null) RefreshPropertyPanel(); };
                box.AddHandler(KeyDownEvent, (_, e) => { if (e.Key == Key.Enter && box.Value is null) RefreshPropertyPanel(); },
                    RoutingStrategies.Bubble, handledEventsToo: true);
            }
        }
        CommitRelativeEdits(apply, fields);
    }

    private void CommitOnLeave(Action apply, params NumericUpDown[] fields)
    {
        foreach (var field in fields)
        {
            field.LostFocus += (_, _) => CommitChannel(field, apply);
            field.KeyDown   += (_, e) => { if (e.Key == Key.Enter) CommitChannel(field, apply); };
            _commitTyped.Add(field, () =>
            {
                NumericExpressionInput.Commit(field);
                CommitChannel(field, apply);
            });
        }
        CommitRelativeEdits(apply, fields);
    }

    // A field still holding the value it was given commits nothing: one that is blank for "(mixed)" must not clear the
    // channel (#1330), also after a relative edit that made the frames equal, nor one out of the channel's range clamp it.
    private void CommitChannel(NumericUpDown field, Action apply)
    {
        if (Equals(field.Value, field.Tag)) return;
        field.Tag = field.Value;
        CommitField(field, apply);
    }

    private static void ShowChannel(NumericUpDown field, int? value)
    {
        field.Value = value;
        field.Tag = field.Value;
    }

    // #1325: "+ 4" typed over a "(mixed)" field edits each selected item's own value.
    private void CommitRelativeEdits(Action apply, params Control[] fields)
    {
        foreach (var field in fields)
        {
            field.AddHandler(NumericExpressionInput.RelativeEditCommittedEvent, (_, e) =>
            {
                e.Handled = true;
                CommitField(field, apply, e.Edit);
                _appCommands.SealPendingEdits();
            });
        }
    }

    private void CommitNameOnLeave(TextBox box)
    {
        box.LostFocus += (_, _) => CommitName(box);
        box.KeyDown   += (_, e) => { if (e.Key == Key.Enter) CommitName(box); };
        _commitTyped.Add(box, () => CommitName(box));
    }

    // A box still holding the text it was given commits nothing.
    private void CommitName(TextBox box)
    {
        if (Equals(box.Text, box.Tag)) return;
        CommitField(box,
            ReferenceEquals(box, PropChainName) ? ApplyChainName
            : ReferenceEquals(box, PropRectName) ? ApplyRectProps
            : ReferenceEquals(box, PropCircleName) ? ApplyCircleProps
            : ReferenceEquals(box, PropPolygonName) ? ApplyPolygonProps
            : ReferenceEquals(box, PropShapesName) ? ApplyMixedShapeProps
            : ApplyTextureName);
    }

    private static void ShowName(TextBox box, string? text) => box.Tag = box.Text = text;

    /// <summary>The edit being committed to <paramref name="field"/>, or null when it is another field's, or the field
    /// is blank: leave each item alone. A relative edit carries the field's limits, which each item then gets as a single
    /// selected one does: a NumericUpDown refuses a value out of range, a FlankerNumericField clamps it.</summary>
    private NumericEdit? EditOf(NumericUpDown field) =>
        EditOf(field, field.Value, relative => relative.Within(field.Minimum, field.Maximum, clamps: false));

    private NumericEdit? EditOf(FlankerNumericField field) =>
        EditOf(field, field.Value, relative => relative.Within(field.Minimum, field.Maximum, clamps: true));

    private NumericEdit? EditOf(Control field, decimal? value, Func<NumericEdit, NumericEdit> limit) =>
        _committing is not { } commit || !ReferenceEquals(commit.Field, field) ? null
        : commit.Relative is { } relative ? limit(relative)
        : value is { } v ? v
        : null;

    /// <summary>The name being committed in <paramref name="box"/>, or null when the edit is another field's.</summary>
    private string? NameOf(TextBox box) => _committing is { } commit && ReferenceEquals(commit.Field, box) ? box.Text : null;

    private void ApplyTextureName()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0) return;

        // Clearing blanks the wireframe too: SetFrameTextureName doesn't refresh it on its own.
        bool clearing = string.IsNullOrWhiteSpace(PropTextureName.Text);
        bool hadTexture = frames.Any(f => !string.IsNullOrEmpty(f.TextureName));

        var result = FrameTextureEdit.SetFromText(_projectManager, _appCommands, frames, PropTextureName.Text, _textureProbe);
        if (clearing)
        {
            if (hadTexture)
            {
                WireframeCtrl.RefreshAll();
                RefreshPropertyPanel();
            }
            return;
        }
        ReportTextureResult(result);
    }

    /// <summary>Probes by loading into the wireframe, which also displays the texture on success.</summary>
    private sealed class WireframeTextureProbe(Func<string, bool> load) : ITextureProbe
    {
        public bool CanDecode(string absolutePath) => load(absolutePath);
    }

    private ITextureProbe _textureProbe => new WireframeTextureProbe(path => WireframeCtrl.LoadTexture(path));

    /// <summary>
    /// Refuses only a file known not to be an image, leaving the wireframe alone: a drop's target need not be what it
    /// shows. One in use is left to the copy's own message and Retry, and one too large to the message about its size.
    /// </summary>
    private sealed class FileTextureProbe : ITextureProbe
    {
        public bool CanDecode(string absolutePath) => !SkiaFileDecoder.IsNotAnImage(absolutePath);
    }

    private static readonly ITextureProbe _fileProbe = new FileTextureProbe();

    /// <summary>
    /// A rejected image (corrupt/undecodable/missing, issue #479) leaves every frame's name untouched, so no
    /// broken reference reaches the undo stack or the saved .achx; the wireframe is restored to the current
    /// texture and a problem is shown. Success refreshes the inspector.
    /// </summary>
    private void ReportTextureResult(EditResult result)
    {
        if (result.Success)
        {
            if (result.ChangedItems.Count > 0) RefreshPropertyPanel();
            return;
        }
        if (result.HasError(EditErrorCode.Cancelled)) return;

        ShowProblem($"⚠ {result.Errors[0]}");
        WireframeCtrl.RefreshAll();   // restore the display to the frame's current texture
    }

    private async Task BrowseForFrameTexture()
    {
        var pickedPath = await _appCommands.FileDialogService.PickOpenFileAsync("Select Texture", OpenFileFilters.Textures);
        if (string.IsNullOrEmpty(pickedPath)) return;

        await ApplyPickedTextureAsync(pickedPath);
    }

    /// <summary>
    /// Dialog-free core of <see cref="BrowseForFrameTexture"/>: applies <paramref name="pickedPath"/>
    /// as the texture for every currently selected frame.
    /// </summary>
    internal async Task ApplyPickedTextureAsync(string pickedPath)
    {
        var frames = InspectorFrames();
        if (frames.Count == 0) return;

        string? resolvedAbsPath = await ResolveTextureForProjectAsync(pickedPath, TextureTargetOf(null, frames),
            retried => CommitPickedTexture(frames, retried));
        if (resolvedAbsPath is not null)
            CommitPickedTexture(frames, resolvedAbsPath);
    }

    private void CommitPickedTexture(IReadOnlyList<AnimationFrameSave> frames, string absolutePath) =>
        ReportTextureResult(FrameTextureEdit.SetResolved(_projectManager, _appCommands, frames, absolutePath, _textureProbe));

    /// <summary>False when a .png or .seqj tab is in front.</summary>
    private bool IsDocumentTabInFront() => _tabManager.ActiveTab?.Kind is null or TabKind.Achx;

    /// <summary>
    /// What a texture was dropped on or picked for: the document open at the time, and the animation or the frames in it.
    /// Not its tab, which Save As replaces for the same document.
    /// </summary>
    private sealed record TextureTarget(
        AnimationChainListSave? Document, string DocumentName, AnimationChainSave? Chain, IReadOnlyList<AnimationFrameSave> Frames);

    private TextureTarget TextureTargetOf(AnimationChainSave? chain, IReadOnlyList<AnimationFrameSave> frames) =>
        new(_projectManager.AnimationChainListSave, Path.GetFileName(_projectManager.FileName) ?? string.Empty, chain, frames);

    private AnimationChainSave? LockedChainOf(TextureTarget target) =>
        target.Frames.Select(_objectFinder.GetAnimationChainContaining).Append(target.Chain).FirstOrDefault(c => c is { IsLocked: true });

    /// <summary>
    /// Says why <paramref name="texturePath"/> can no longer go to <paramref name="target"/> (#2177): another document is in
    /// front, it was reloaded, the frame or animation is gone, or the animation is locked. False when nothing changed.
    /// </summary>
    private bool RefuseChangedTarget(TextureTarget target, string texturePath)
    {
        string? reason =
            !IsDocumentTabInFront() || target.Document != _projectManager.AnimationChainListSave
                ? $"{target.DocumentName} was left or reloaded."
            : target.Frames.Any(f => _objectFinder.GetAnimationChainContaining(f) is null)
                ? "its frame is gone."
            : target.Chain is { } chain && target.Document?.AnimationChains.Contains(chain) != true
                ? "its animation is gone."
            : null;
        if (reason is not null)
        {
            ShowProblem($"⚠ {Path.GetFileName(texturePath)} was not used: {reason}");
            return true;
        }
        if (LockedChainOf(target) is not { } locked) return false;
        ShowLocked(locked);
        return true;
    }

    /// <summary>
    /// The one "bring a user's texture into the project" step shared by Browse… and every PNG drop.
    /// Asks the copy prompt through <see cref="FrameTextureEdit.ResolveForProjectAsync"/> and returns the
    /// absolute path to reference, or null when cancelled or the copy failed; a failed copy shows a banner whose
    /// Retry re-runs the same choice (or asks, when it failed before asking) and hands the result to
    /// <paramref name="applyAfterRetry"/>. When <paramref name="target"/> changed before the answer or the Retry, nothing is
    /// copied and the reason is shown (<see cref="RefuseChangedTarget"/>).
    /// </summary>
    private async Task<string?> ResolveTextureForProjectAsync(string texturePath, TextureTarget target, Action<string> applyAfterRetry)
    {
        TextureCopyChoice? choice = null;
        var resolved = await FrameTextureEdit.ResolveForProjectAsync(_projectManager, texturePath,
            async plan =>
            {
                // Before asking, so a file that would be refused afterwards is not copied into the project first.
                if (FrameTextureEdit.CheckImage(plan.SourcePath, _fileProbe) is { } notAnImage)
                {
                    ReportTextureResult(notAnImage);
                    return TextureCopyChoice.Cancel;
                }
                var answer = await EditorDialogs.ChooseTextureCopyAsync(_dialogHost, plan);
                // The document can be reloaded under the question.
                if (answer is not TextureCopyChoice.Cancel && RefuseChangedTarget(target, texturePath)) return TextureCopyChoice.Cancel;
                choice = answer;
                return answer;
            });
        if (resolved.AbsolutePath is not null) return resolved.AbsolutePath;
        if (resolved.Result.HasError(EditErrorCode.Cancelled)) return null;

        ShowProblem(resolved.Result.Errors[0], retry: () =>
        {
            if (RefuseChangedTarget(target, texturePath)) return;
            if (choice is not { } chosen)
            {
                _ = RunGuardedAsync(async () =>
                {
                    if (await ResolveTextureForProjectAsync(texturePath, target, applyAfterRetry) is { } asked) applyAfterRetry(asked);
                }, "Add texture");
                return;
            }
            var retried = FrameTextureEdit.ResolveForProject(_projectManager, texturePath, chosen);
            if (retried.AbsolutePath is { } path) applyAfterRetry(path);
            else ShowProblem($"Retry failed: {retried.Result.Errors[0]}");
        });
        return null;
    }

    /// <summary>
    /// Shows <paramref name="values"/>'s shared value in <paramref name="control"/>, or blanks it
    /// with a "(mixed)" placeholder when the selected frames disagree on that property.
    /// </summary>
    private static void SetValueOrMixed(NumericUpDown control, IReadOnlyList<decimal> values)
    {
        if (values.Distinct().Count() == 1)
        {
            control.Value = values[0];
            control.PlaceholderText = string.Empty;
        }
        else
        {
            control.Value = null;
            control.PlaceholderText = "(mixed)";
        }
    }

    /// <summary>Overload of <see cref="SetValueOrMixed(NumericUpDown, IReadOnlyList{decimal})"/> for
    /// <see cref="FlankerNumericField"/>-based inspector fields (e.g. PropFrameLen).</summary>
    private static void SetValueOrMixed(FlankerNumericField control, IReadOnlyList<decimal> values)
    {
        if (values.Distinct().Count() == 1)
        {
            control.Value = values[0];
            control.PlaceholderText = string.Empty;
        }
        else
        {
            control.Value = null;
            control.PlaceholderText = "(mixed)";
        }
    }

    /// <summary>
    /// Shows <paramref name="names"/>'s shared value in <paramref name="control"/>, or blanks it with
    /// a "(mixed)" placeholder when the selection disagrees on Name — same convention as
    /// <see cref="SetValueOrMixed"/>. When <paramref name="disableForCollision"/> is true (two or more
    /// selected shapes share a frame), the field is disabled instead: applying one literal name to
    /// shapes in the same frame would collide, since shape names only need to be unique per-frame.
    /// </summary>
    private static void SetNameOrMixed(TextBox control, IReadOnlyList<string> names, bool disableForCollision)
    {
        if (disableForCollision)
        {
            control.IsEnabled = false;
            ShowName(control, null);
            control.PlaceholderText = "(multiple — same frame)";
            return;
        }

        control.IsEnabled = true;
        if (names.Distinct().Count() == 1)
        {
            ShowName(control, names[0]);
            control.PlaceholderText = null;
        }
        else
        {
            ShowName(control, null);
            control.PlaceholderText = "(mixed)";
        }
    }

    /// <summary>True when <paramref name="frame"/>'s owning chain is locked (#1032 follow-up).</summary>
    private bool IsFrameLocked(AnimationFrameSave? frame) =>
        frame is not null && _objectFinder.GetAnimationChainContaining(frame)?.IsLocked == true;

    /// <summary>True when the shape's owning frame's chain is locked (#1032 follow-up).</summary>
    private bool IsShapeLocked(object? shape) =>
        shape is ShapeSave s && IsFrameLocked(_objectFinder.GetAnimationFrameContaining(s));

    /// <summary>
    /// The selected frames the inspector shows and edits: those in unlocked chains, so a locked
    /// frame neither forces "(mixed)" nor disables the panel. When every selected frame is locked
    /// they are all returned, so the (disabled) panel still shows their values.
    /// </summary>
    private List<AnimationFrameSave> InspectorFrames()
    {
        var all = _selectedState.SelectedFrames;
        var unlocked = all.Where(f => !IsFrameLocked(f)).ToList();
        return unlocked.Count > 0 ? unlocked : all;
    }

    /// <summary>Shape counterpart of <see cref="InspectorFrames"/>.</summary>
    private List<T> InspectorShapes<T>(List<T> all) where T : ShapeSave
    {
        var unlocked = all.Where(s => !IsShapeLocked(s)).ToList();
        return unlocked.Count > 0 ? unlocked : all;
    }

    /// <summary>The selected shapes the Inspector edits when they are of different types (empty for a single-type selection),
    /// by the same locked-shape rule as <see cref="InspectorShapes{T}"/>.</summary>
    private List<ShapeSave> InspectorMixedShapes()
    {
        var all = _selectedState.SelectedShapes.OfType<ShapeSave>().ToList();
        if (all.Select(s => s.GetType()).Distinct().Count() < 2) return new List<ShapeSave>();
        return InspectorShapes(all);
    }

    /// <summary>Reports a change from <paramref name="current"/> to text XML cannot store and puts the Inspector back; false for any other.</summary>
    private bool RefuseUnstorable(string? text, string? current)
    {
        if (text == current || StorableText.Problem(text) is not { } problem) return false;
        ShowProblem(problem);
        RefreshPropertyPanel();
        return true;
    }

    private void ApplyMixedShapeProps()
    {
        if (_suppressPropRefresh) return;
        var shapes = InspectorMixedShapes();
        if (shapes.Count == 0) return;
        // Same null-means-"not edited" rule as ApplyRectProps.
        NumericEdit? x = EditOf(PropShapesOffsetX);
        NumericEdit? y = EditOf(PropShapesOffsetY);
        string? name = NameOf(PropShapesName);
        if (RefuseUnstorable(name, shapes[0].Name)) return;
        if (name != null) _appCommands.SetShapePropsBulk(shapes, name, null, null);
        if (x != null || y != null)
            _appCommands.SetShapePropsBulk(ShapeKeyframes(shapes, ShapeKeyframeGroup.Offset), null, x, y);
    }

    private void RefreshPropertyPanel()
    {
        // Deliberately does NOT call SealPendingEdits here -- this method also runs after every
        // single commit via HandleAnimationChainsChanged (to resync flip toggles, etc. post-edit),
        // not just on a genuine selection change. See HandleSelectionChanged for the seal (#897).
        _suppressPropRefresh = true;
        try
        {
            var frame = _selectedState.SelectedFrame;
            var rect  = _selectedState.SelectedRectangle;
            var circ  = _selectedState.SelectedCircle;
            var poly  = _selectedState.SelectedPolygon;
            var hasShapeSelection = rect is not null || circ is not null || poly is not null;

            bool noneSelected = frame is null && !hasShapeSelection;
            var selectedChain = _selectedState.SelectedChain;
            // A chain selected with no frame/shape shows PropChainPanel (its own Locked
            // checkbox) instead of PropNoneLabel's generic placeholder (#1032).
            bool chainOnly = noneSelected && selectedChain is not null;
            PropNoneLabel.IsVisible = noneSelected && !chainOnly;
            if (PropNoneLabel.IsVisible)
                PropNoneLabel.Text = "No selection";
            PropChainPanel.IsVisible = chainOnly;
            if (chainOnly)
            {
                // Checked only when every selected chain has the flag; indeterminate when they disagree.
                var bulk = SelectedChainsBulkState(selectedChain!);
                PropChainLocked.IsChecked = bulk.Locked;
                RefreshChainNameBox(selectedChain!, bulk.IsMultiple);
                PropChainLoop.IsChecked = bulk.Loop;
                PropChainPingPong.IsChecked = bulk.PingPong;
                PropChainReverse.IsChecked = bulk.Reverse;
            }
            // Owner tile (#1182): native-tsx projects only -- an achx/achj chain has no Tiled
            // tile to own. Re-reads on every refresh (not just selection change) so an edit made
            // through the field itself picks up the committed value, including a value the
            // ownership-transfer/stale-reuse machinery in ProjectManager might have adjusted.
            PropChainTsxOwnerSection.IsVisible = chainOnly && _projectManager.IsNativeTsxProject;
            // Each animation needs its own owner tile, so the field edits one animation only and is off for several.
            PropChainTsxOwnerSection.IsEnabled = _selectedState.SelectedChains.Count <= 1;
            if (chainOnly && _projectManager.IsNativeTsxProject)
            {
                var ownerTileId = _projectManager.GetTsxOwnerTileId(selectedChain!);
                PropChainPlacedTile.Value = ownerTileId.HasValue && PropChainTsxOwnerSection.IsEnabled ? ownerTileId.Value : null;
                PropChainTsxOwnerError.IsVisible = false;

                // Label always names the target tile, so it's visible whether or not the button
                // is enabled; disabled means "already synced" -- there's nothing this click would
                // change (see IProjectManager.IsTsxOwnerTileIdAlreadySet).
                var frame0TileId = selectedChain!.Frames.Count > 0
                    ? _projectManager.ComputeFrameTileId(selectedChain.Frames[0])
                    : null;
                if (frame0TileId is { } targetTileId)
                {
                    PropChainTsxOwnerSyncButton.Content = $"Sync to First Frame (Tile {targetTileId})";
                    PropChainTsxOwnerSyncButton.IsEnabled =
                        !_projectManager.IsTsxOwnerTileIdAlreadySet(selectedChain, targetTileId);
                }
                else
                {
                    PropChainTsxOwnerSyncButton.Content = "Sync to First Frame";
                    PropChainTsxOwnerSyncButton.IsEnabled = false;
                }
            }
            // LoopToggle mirrors the selected chain's Loop regardless of whether a frame/shape
            // within it is also selected (#1120) -- it reflects "the chain currently playing",
            // not just the chain-only inspector view PropChainLoop above is scoped to.
            if (selectedChain is not null)
            {
                var toggles = SelectedChainsBulkState(selectedChain);
                LoopToggle.IsChecked = toggles.Loop;
                PingPongToggle.IsChecked = toggles.PingPong;
                ReverseToggle.IsChecked = toggles.Reverse;
            }
            PropFramePanel.IsVisible  = frame is not null && !hasShapeSelection;
            PropRectPanel.IsVisible   = rect  is not null && !_projectManager.IsNativeTsxProject;
            PropCirclePanel.IsVisible = circ  is not null && !_projectManager.IsNativeTsxProject;
            PropPolygonPanel.IsVisible = poly is not null && !_projectManager.IsNativeTsxProject;
            // Shapes of different types share only Name and Offset, so one SHAPES panel replaces the per-type panels.
            var mixedShapes = InspectorMixedShapes();
            bool mixedTypes = mixedShapes.Count > 0;
            PropShapesPanel.IsVisible = mixedTypes && !_projectManager.IsNativeTsxProject;
            if (mixedTypes)
                PropRectPanel.IsVisible = PropCirclePanel.IsVisible = PropPolygonPanel.IsVisible = false;

            // A native tsx project can't express flip/relative-offset/color data (issue #1140) --
            // hide the sections that would let a user set values that get silently dropped on save.
            // These never actually contain data for a tsx-originated frame (the reverse mapper
            // never populates them), so this is about not offering the controls at all, not about
            // clearing anything.
            PropTransformSection.IsVisible = !_projectManager.IsNativeTsxProject;
            PropColorSection.IsVisible     = !_projectManager.IsNativeTsxProject;
            // A Tiled tile animation always loops: Loop (#1120) has no tsx representation.
            PropChainLoop.IsEnabled = !_projectManager.IsNativeTsxProject;
            LoopToggle.IsEnabled    = !_projectManager.IsNativeTsxProject;
            PropChainPingPong.IsEnabled = PropChainReverse.IsEnabled = !_projectManager.IsNativeTsxProject;
            PingPongToggle.IsEnabled = ReverseToggle.IsEnabled = !_projectManager.IsNativeTsxProject;

            // Disable (not just visually leave typeable) whichever panel is showing when its
            // owning chain is locked -- AppCommands already no-ops the edit, so a still-enabled
            // panel would silently discard input with no indication why (#1032 follow-up).
            // PropChainPanel is deliberately never disabled here: its own Locked checkbox is the
            // only way to unlock a chain from the inspector.
            // With a mixed selection the panel stays enabled while any selected item is editable;
            // the locked ones are skipped when showing values and when applying edits.
            var frames = InspectorFrames();
            var panelFrame = frames.FirstOrDefault() ?? frame;
            var rects = InspectorShapes(_selectedState.SelectedRectangles);
            var circles = InspectorShapes(_selectedState.SelectedCircles);
            var polygons = InspectorShapes(_selectedState.SelectedPolygons);
            PropFramePanel.IsEnabled  = !IsFrameLocked(panelFrame);
            RefreshFrameEventsSection(panelFrame);
            PropRectPanel.IsEnabled   = !IsShapeLocked(rects.FirstOrDefault() ?? rect);
            PropCirclePanel.IsEnabled = !IsShapeLocked(circles.FirstOrDefault() ?? circ);
            PropPolygonPanel.IsEnabled = !IsShapeLocked(polygons.FirstOrDefault() ?? poly);
            PropShapesPanel.IsEnabled = !IsShapeLocked(mixedShapes.FirstOrDefault());
            // Vertex rows edit the primary polygon only, so they follow its lock, not the selection's.
            PropLockedNotice.IsVisible = (PropFramePanel.IsVisible && !PropFramePanel.IsEnabled)
                || (PropRectPanel.IsVisible && !PropRectPanel.IsEnabled)
                || (PropCirclePanel.IsVisible && !PropCirclePanel.IsEnabled)
                || (PropPolygonPanel.IsVisible && !PropPolygonPanel.IsEnabled)
                || (PropShapesPanel.IsVisible && !PropShapesPanel.IsEnabled);
            PropPolygonVertices.IsEnabled = !IsShapeLocked(poly);
            PropPolygonAddVertex.IsEnabled = !IsShapeLocked(poly) && PolygonPointsEditable(poly);

            if (frame is not null && !hasShapeSelection)
            {
                var shownFrame = panelFrame!;
                // When multiple frames are selected and disagree on a property, show that field
                // blank with a "(mixed)" placeholder instead of one frame's value (issue #571) —
                // editing it then applies the new value to every selected frame; leaving it blank
                // applies nothing (see the `!PropXxx.Value.HasValue` guards in the Apply* methods).
                bool flipHMixed = frames.Select(f => f.FlipHorizontal).Distinct().Count() > 1;
                bool flipVMixed = frames.Select(f => f.FlipVertical).Distinct().Count() > 1;
                bool flipDMixed = frames.Select(f => f.FlipDiagonal).Distinct().Count() > 1;
                PropFrameFlipH.IsChecked = flipHMixed ? null : shownFrame.FlipHorizontal;
                PropFrameFlipV.IsChecked = flipVMixed ? null : shownFrame.FlipVertical;
                PropFrameFlipD.IsChecked = flipDMixed ? null : shownFrame.FlipDiagonal;

                ApplyFrameLengthUnitToInspector();
                SetValueOrMixed(PropFrameLen, frames.Select(f => NumericEdit.ToDecimal(f.FrameLength)).ToList());
                // Keyframe off: the fields read-only and showing the value in effect at the frame's start.
                var offsetState = KeyframeInspectorState.For(KeyframeGroup.Offset, frames, _objectFinder.GetAnimationChainContaining);
                PropFrameOffsetKeyframe.Show(offsetState);
                var offsets = frames.Select(f => KeyframeInspectorState.DisplayOffset(f, _objectFinder.GetAnimationChainContaining(f), CurrentFrameLengthUnit)).ToList();
                SetValueOrMixed(PropFrameOffsetX, offsets.Select(o => NumericEdit.ToDecimal(o.X)).ToList());
                SetValueOrMixed(PropFrameOffsetY, offsets.Select(o => NumericEdit.ToDecimal(o.Y)).ToList());
                SetComputedLook(offsetState.FieldsEditable, PropFrameOffsetX, PropFrameOffsetY);

                var scaleState = KeyframeInspectorState.For(KeyframeGroup.Scale, frames, _objectFinder.GetAnimationChainContaining);
                PropFrameScaleKeyframe.Show(scaleState);
                var scales = frames.Select(f => KeyframeInspectorState.DisplayScale(f, _objectFinder.GetAnimationChainContaining(f), CurrentFrameLengthUnit)).ToList();
                SetValueOrMixed(PropFrameScaleX, scales.Select(s => NumericEdit.ToDecimal(s.X)).ToList());
                SetValueOrMixed(PropFrameScaleY, scales.Select(s => NumericEdit.ToDecimal(s.Y)).ToList());
                SetComputedLook(scaleState.FieldsEditable, PropFrameScaleX, PropFrameScaleY);

                var colorState = KeyframeInspectorState.For(KeyframeGroup.Color, frames, _objectFinder.GetAnimationChainContaining);
                PropFrameColorKeyframe.Show(colorState);
                var colors = InspectorColors(frames);
                bool redMixed   = colors.Select(c => c.Red).Distinct().Count() > 1;
                bool greenMixed = colors.Select(c => c.Green).Distinct().Count() > 1;
                bool blueMixed  = colors.Select(c => c.Blue).Distinct().Count() > 1;
                bool alphaMixed = colors.Select(c => c.Alpha).Distinct().Count() > 1;
                bool opMixed    = frames.Select(f => f.ColorOperation).Distinct().Count() > 1;

                ShowChannel(PropFrameColorR, redMixed ? null : colors[0].Red);
                ShowChannel(PropFrameColorG, greenMixed ? null : colors[0].Green);
                ShowChannel(PropFrameColorB, blueMixed ? null : colors[0].Blue);
                ShowChannel(PropFrameColorA, alphaMixed ? null : colors[0].Alpha);
                SetComputedLook(colorState.FieldsEditable, PropFrameColorR, PropFrameColorG, PropFrameColorB, PropFrameColorA);

                // Ghost the sticky effective value in each blank field: an omitted channel holds
                // whatever an earlier frame last set (climbing back), or the operation's identity
                // (Add → 0, else 255) when nothing ever set it. This makes a blank field read as the
                // value a runtime actually applies, instead of implying "reset to default". Mixed
                // takes priority — it means the selection disagrees, not that a value is inherited.
                var chain = _objectFinder.GetAnimationChainContaining(shownFrame) ?? _selectedState.SelectedChain;
                int frameIndex = chain?.Frames.IndexOf(shownFrame) ?? -1;
                var effective = frameIndex >= 0
                    ? EffectiveFrameColor.Resolve(chain!.Frames, frameIndex)
                    : default;
                int rgbDefault = EffectiveFrameColor.ChannelDefault(effective.Operation);
                PropFrameColorR.PlaceholderText   = redMixed   ? "(mixed)" : (effective.Red   ?? rgbDefault).ToString();
                PropFrameColorG.PlaceholderText = greenMixed ? "(mixed)" : (effective.Green ?? rgbDefault).ToString();
                PropFrameColorB.PlaceholderText  = blueMixed  ? "(mixed)" : (effective.Blue  ?? rgbDefault).ToString();
                PropFrameColorA.PlaceholderText = alphaMixed ? "(mixed)" : (effective.Alpha ?? 255).ToString();

                if (opMixed)
                {
                    PropFrameColorMode.SelectedIndex = -1;
                    PropFrameColorMode.PlaceholderText = "(mixed)";
                }
                else if (shownFrame.ColorOperation is ColorOperation op)
                {
                    PropFrameColorMode.SelectedIndex = op == ColorOperation.Multiply ? 1 : 2;
                }
                else
                {
                    // Unset: ghost the effective mode as a placeholder, like the channel fields above.
                    // "None" means nothing earlier sets a mode, so no tint applies.
                    PropFrameColorMode.SelectedIndex = -1;
                    PropFrameColorMode.PlaceholderText = effective.Operation?.ToString() ?? "None";
                }
                SetNameOrMixed(PropTextureName,
                    frames.Select(f => TexturePathHelper.ComputeDisplayPath(f.TextureName, _projectManager.FileName)).ToList(),
                    disableForCollision: false);
                // A tileset has one image, so its frames have no other texture to take.
                PropTextureName.IsEnabled = PropTextureBrowseBtn.IsEnabled = !_projectManager.IsNativeTsxProject;

                // Regions are stored in pixels, so they show and edit without the texture.
                SetValueOrMixed(PropFramePositionX, frames.Select(f => (decimal)FrameDisplayValues.GetPixelX(f)).ToList());
                SetValueOrMixed(PropFramePositionY, frames.Select(f => (decimal)FrameDisplayValues.GetPixelY(f)).ToList());
                SetValueOrMixed(PropFrameSizeW, frames.Select(f => (decimal)FrameDisplayValues.GetPixelWidth(f)).ToList());
                SetValueOrMixed(PropFrameSizeH, frames.Select(f => (decimal)FrameDisplayValues.GetPixelHeight(f)).ToList());

                // Read-only tile id readout (#1182), native-tsx projects only -- independent of
                // which tile OWNS the chain's animation (PropChainPlacedTile above). Lets a
                // user visually spot "the owner tile doesn't match any current frame" by eye.
                PropFrameTsxTileText.IsVisible = _projectManager.IsNativeTsxProject;
                if (_projectManager.IsNativeTsxProject)
                {
                    PropFrameTsxTileText.Text = _projectManager.ComputeFrameTileId(shownFrame) is { } tileId
                        ? $"Tile: {tileId}"
                        : "Tile: (doesn't map to a whole tile)";
                }
            }

            if (rect is not null)
            {
                // Multi-selected rects can disagree on a property, same as multi-selected frames
                // (#571) — show that field blank with a "(mixed)" placeholder instead of one rect's
                // value; editing it then applies the new value to every selected rect. Name follows
                // the same pattern: shape names only need to be unique within a frame (not across
                // frames), so batch-renaming is safe unless two selected rects share a frame — see
                // SetNameOrMixed and ApplyRectProps.
                bool rectsCollide = rects.Count > 1 &&
                    _appCommands.HasSameFrameNameCollision(rects.Cast<object>().ToList());
                SetNameOrMixed(PropRectName, rects.Select(r => r.Name ?? "").ToList(), rectsCollide);
                ShowShapeKeyframes(rects, PropRectOffsetKeyframe, PropRectOffsetX, PropRectOffsetY,
                    PropRectSizeKeyframe, PropRectSizeX, PropRectSizeY);
            }

            if (circ is not null)
            {
                bool circlesCollide = circles.Count > 1 &&
                    _appCommands.HasSameFrameNameCollision(circles.Cast<object>().ToList());
                SetNameOrMixed(PropCircleName, circles.Select(c => c.Name ?? "").ToList(), circlesCollide);
                ShowShapeKeyframes(circles, PropCircleOffsetKeyframe, PropCircleOffsetX, PropCircleOffsetY,
                    PropCircleSizeKeyframe, PropCircleRadius, null);
            }

            if (poly is not null)
                RefreshPolygonPanel(poly);

            if (mixedTypes)
            {
                bool shapesCollide = _appCommands.HasSameFrameNameCollision(mixedShapes.Cast<object>().ToList());
                SetNameOrMixed(PropShapesName, mixedShapes.Select(s => s.Name ?? "").ToList(), shapesCollide);
                ShowShapeKeyframes(mixedShapes, PropShapesOffsetKeyframe, PropShapesOffsetX, PropShapesOffsetY, null, null, null);
            }
        }
        finally
        {
            _suppressPropRefresh = false;
            RefreshTokenFields();
        }
    }

    // The polygon panel edits one polygon: name, origin, and its vertex list. The vertex rows are
    // rebuilt only when the polygon or its vertex count changes, so a row being typed into keeps focus.
    private PolygonSave? _polygonRowsFor;
    private readonly List<(NumericUpDown X, NumericUpDown Y)> _polygonVertexRows = new();
    private readonly List<(Border X, Border Y)> _polygonVertexCells = new();
    private int _activeVertexRow = -1;
    private bool _polygonRowsEditable = true;

    private void RefreshPolygonPanel(PolygonSave polygon)
    {
        // Name/X/Y apply to every selected polygon, so they show "(mixed)" when the selection
        // disagrees, exactly like multi-selected rects and circles (see ApplyRectProps).
        var polygons = InspectorShapes(_selectedState.SelectedPolygons);
        bool namesCollide = polygons.Count > 1 &&
            _appCommands.HasSameFrameNameCollision(polygons.Cast<object>().ToList());
        SetNameOrMixed(PropPolygonName, polygons.Select(p => p.Name ?? "").ToList(), namesCollide);
        ShowShapeKeyframes(polygons, PropPolygonOffsetKeyframe, PropPolygonOffsetX, PropPolygonOffsetY, null, null, null);
        PropPolygonWarning.IsVisible = PolygonVertices.IsSelfIntersecting(polygon);

        // The vertex rows edit the primary polygon. While its Points keyframe is off they show the glided vertices
        // in effect at the start of its frame, read-only, so the stored (ignored) points can't be edited by mistake.
        var pointsState = KeyframeInspectorState.ForShapes(ShapeKeyframeGroup.Points, polygons, ChainOfShape);
        PropPolygonPointsKeyframe.Show(pointsState);
        bool editable = PolygonPointsEditable(polygon);
        var shown = KeyframeInspectorState.DisplayShapePoints(polygon, ChainOfShape(polygon), CurrentFrameLengthUnit);
        int count = PolygonVertices.Count(shown);
        if (!ReferenceEquals(_polygonRowsFor, polygon) || _polygonVertexRows.Count != count || _polygonRowsEditable != editable)
            RebuildPolygonVertexRows(polygon, count, editable);
        for (int i = 0; i < count; i++)
        {
            _polygonVertexRows[i].X.Value = NumericEdit.ToDecimal(shown[i].X);
            _polygonVertexRows[i].Y.Value = NumericEdit.ToDecimal(shown[i].Y);
        }
        PropPolygonAddVertex.IsEnabled = !IsShapeLocked(polygon) && editable;
    }

    /// <summary>Whether the primary polygon's vertices take edits: its Points keyframe is on (a skipped one has its own points ignored).</summary>
    private bool PolygonPointsEditable(PolygonSave? polygon) =>
        polygon is null || KeyframeInspectorState.IsEffectivelyKeyframe(ShapeKeyframeGroup.Points, polygon, ChainOfShape(polygon));

    private void RebuildPolygonVertexRows(PolygonSave polygon, int count, bool editable)
    {
        _polygonRowsFor = polygon;
        _polygonRowsEditable = editable;
        _polygonVertexRows.Clear();
        _polygonVertexCells.Clear();
        PreviewCtrl.InspectorVertexIndex = -1;
        PropPolygonVertices.Children.Clear();
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*,4,*,4,24") };
            row.Children.Add(new TextBlock
            {
                Text = (i + 1).ToString(), FontSize = 11, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            });
            var x = NewVertexInput($"PropPolygonVertex{i}X", "X");
            var y = NewVertexInput($"PropPolygonVertex{i}Y", "Y");
            var xCell = NewVertexCell(x);
            var yCell = NewVertexCell(y);
            Grid.SetColumn(xCell, 1);
            Grid.SetColumn(yCell, 3);
            row.Children.Add(xCell);
            row.Children.Add(yCell);
            var remove = new Button
            {
                Name = $"PropPolygonVertex{i}Delete", Content = "✕", FontSize = 10, Padding = new Avalonia.Thickness(4, 0),
                IsEnabled = count > 3 && editable,
            };
            ToolTip.SetTip(remove, !editable ? "Turn on the Points keyframe to edit vertices"
                : count > 3 ? "Delete vertex" : "A polygon needs at least three vertices");
            remove.Click += (_, _) => _appCommands.DeletePolygonVertex(polygon, index);
            Grid.SetColumn(remove, 5);
            row.Children.Add(remove);

            CommitLive(() => ApplyPolygonVertex(index), x, y);
            foreach (var input in new[] { x, y })
            {
                input.GotFocus += (_, _) => PreviewCtrl.InspectorVertexIndex = index;
                // Deferred so tabbing X -> Y in the same row keeps the index instead of
                // clearing and resetting it, which would replay the reveal.
                input.LostFocus += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    if (!x.IsKeyboardFocusWithin && !y.IsKeyboardFocusWithin && PreviewCtrl.InspectorVertexIndex == index)
                        PreviewCtrl.InspectorVertexIndex = -1;
                });
            }
            SetComputedLook(editable, x, y);
            _polygonVertexRows.Add((x, y));
            _polygonVertexCells.Add((xCell, yCell));
            PropPolygonVertices.Children.Add(row);
        }
        ApplyVertexRowHighlight(); // the rows were just rebuilt; keep the highlight on the hovered vertex
    }

    // A vertex box inside a bordered cell. The border stays 2px (transparent when idle) so
    // highlighting a row never shifts the layout.
    private static Border NewVertexCell(NumericUpDown input) => new()
    {
        Child = input, BorderThickness = new Avalonia.Thickness(2), CornerRadius = new Avalonia.CornerRadius(4),
        BorderBrush = Avalonia.Media.Brushes.Transparent,
    };

    /// <summary>Highlights the X/Y boxes of vertex <paramref name="index"/> (-1 clears), as the pointer hovers or drags it in the preview.</summary>
    private void HighlightVertexRow(int index)
    {
        _activeVertexRow = index;
        ApplyVertexRowHighlight();
    }

    private void ApplyVertexRowHighlight()
    {
        var accent = this.TryFindResource("AccentSoft", ActualThemeVariant, out var found) && found is Avalonia.Media.IBrush brush
            ? brush : Avalonia.Media.Brushes.Gold;
        for (int i = 0; i < _polygonVertexCells.Count; i++)
        {
            bool active = i == _activeVertexRow;
            foreach (var cell in new[] { _polygonVertexCells[i].X, _polygonVertexCells[i].Y })
            {
                cell.Classes.Set("vertexActive", active);
                cell.BorderBrush = active ? accent : Avalonia.Media.Brushes.Transparent;
            }
        }
    }

    private static NumericUpDown NewVertexInput(string name, string watermark) => new()
    {
        Name = name, Minimum = -10000, Maximum = 10000, Increment = 1, FormatString = "0.###",
        FontSize = 11, PlaceholderText = watermark,
    };

    private void ApplyPolygonVertex(int index)
    {
        if (_suppressPropRefresh || !_polygonRowsEditable || _polygonRowsFor is not { } polygon) return;
        var (xInput, yInput) = _polygonVertexRows[index];
        NumericEdit? x = EditOf(xInput);
        NumericEdit? y = EditOf(yInput);
        if (x is null && y is null) return;
        var (oldX, oldY) = PolygonVertices.Get(polygon, index);
        _appCommands.MovePolygonVertex(polygon, index, x?.Apply(oldX) ?? oldX, y?.Apply(oldY) ?? oldY);
    }

    private void AddPolygonVertexFromInspector()
    {
        if (_selectedState.SelectedPolygon is not { } polygon) return;
        // Split the edge from the last vertex back to the first, the one a closed outline ends on.
        int count = PolygonVertices.Count(polygon);
        var (ax, ay) = PolygonVertices.Get(polygon, count - 1);
        var (bx, by) = PolygonVertices.Get(polygon, 0);
        _appCommands.InsertPolygonVertex(polygon, count, (ax + bx) / 2f, (ay + by) / 2f);
    }

    private void ApplyPolygonProps()
    {
        if (_suppressPropRefresh || _selectedState.SelectedPolygon is not { } polygon) return;
        var polygons = InspectorShapes(_selectedState.SelectedPolygons);
        // A null component means "not edited" -- see ApplyRectProps.
        NumericEdit? x = EditOf(PropPolygonOffsetX);
        NumericEdit? y = EditOf(PropPolygonOffsetY);
        string? name = NameOf(PropPolygonName);
        if (RefuseUnstorable(name, polygon.Name)) return;
        if (name is not null && string.IsNullOrWhiteSpace(name))
        {
            RefreshPropertyPanel(); // a polygon needs a name: show it again
            return;
        }
        name = name?.Trim();

        if (_selectedState.SelectedPolygons.Count <= 1
            && KeyframeInspectorState.IsEffectivelyKeyframe(ShapeKeyframeGroup.Offset, polygon, ChainOfShape(polygon)))
        {
            if (name is null && x is null && y is null) return;
            _appCommands.SetPolygonProps(_objectFinder.GetAnimationFrameContaining(polygon), polygon, name ?? polygon.Name,
                x?.Apply(polygon.X) ?? polygon.X, y?.Apply(polygon.Y) ?? polygon.Y);
            return;
        }

        // With the Offset keyframe off X/Y show a computed value, so only the name can be edited.
        if (name != null) _appCommands.SetPolygonPropsBulk(polygons, name, null, null);
        if (x != null || y != null)
            _appCommands.SetPolygonPropsBulk(ShapeKeyframes(polygons, ShapeKeyframeGroup.Offset), null, x, y);
    }

    // ── Property apply methods ────────────────────────────────────────────────

    /// <summary>An auto-named tsx chain shows an empty box with its synthetic name as the
    /// placeholder, so clearing the box and seeing the placeholder mean the same thing.</summary>
    private void RefreshChainNameBox(AnimationChainSave chain, bool multiple = false)
    {
        // One name cannot go on several animations (names are unique per file), like the shape panel's "(multiple — same frame)".
        PropChainName.IsEnabled = !multiple;
        if (multiple)
        {
            ShowName(PropChainName, string.Empty);
            PropChainName.PlaceholderText = "(multiple — same file)";
            return;
        }
        var isAuto = _projectManager.IsChainNameAuto(chain);
        ShowName(PropChainName, isAuto ? string.Empty : chain.Name);
        PropChainName.PlaceholderText = _projectManager.GetTsxOwnerTileId(chain) is { } tileId
            ? $"Auto name: ID {tileId}"
            : null;
    }

    /// <summary>Commits <see cref="PropChainName"/>. Empty reverts a tsx chain to its auto name
    /// (see <see cref="RenameEdit.RenameChain"/>); a rejected rename (duplicate, or empty in an
    /// achx project) snaps the box back to the current name.</summary>
    private void ApplyChainName()
    {
        if (_suppressPropRefresh || !PropChainName.IsEnabled) return;
        var chain = _selectedState.SelectedChain;
        if (chain is null) return;

        var result = RenameEdit.RenameChain(_projectManager, _appCommands, chain, PropChainName.Text ?? string.Empty);
        if (!result.Success) ShowProblem(result.Errors[0]);
        RefreshChainNameBox(chain);
    }

    private void ApplyChainLocked()
    {
        if (_suppressPropRefresh) return;
        var chains = _selectedState.SelectedChains;
        if (chains.Count == 0 && _selectedState.SelectedChain is { } single) chains.Add(single);
        if (chains.Count == 0 || PropChainLocked.IsChecked is not { } locked) return;
        _appCommands.SetChainsLocked(chains, locked);
    }

    private void ApplyChainLoop()
    {
        if (_suppressPropRefresh) return;
        var chains = ChainsForChainProperties();
        if (chains.Count == 0 || PropChainLoop.IsChecked is not { } loop) return;
        _appCommands.SetChainsLoop(chains, loop);
    }

    /// <summary>
    /// The animations a chain-level inspector field (Locked, Loop) applies to: every selected
    /// animation, or the primary one when nothing is multi-selected.
    /// </summary>
    // A PingPong/Reverse checkbox or toggle (#1538) sets its flag on every selected chain, as one undo step.
    private void ApplyChainPlaybackMode(ToggleButton source, Action<IReadOnlyList<AnimationChainSave>, bool> set)
    {
        if (_suppressPropRefresh) return;
        var chains = ChainsForChainProperties();
        if (chains.Count == 0 || source.IsChecked is not { } value) return;
        set(chains, value);
    }

    // Checked when every selected chain has the flag, unchecked when none does, indeterminate when they disagree.
    private AnimationBulkState SelectedChainsBulkState(AnimationChainSave selectedChain) =>
        AnimationBulkState.For(_selectedState.SelectedChains.Append(selectedChain).Distinct().ToList());

    private List<AnimationChainSave> ChainsForChainProperties()
    {
        var chains = _selectedState.SelectedChains;
        if (chains.Count == 0 && _selectedState.SelectedChain is { } single) chains.Add(single);
        return chains;
    }

    /// <summary>Commits <see cref="PropChainPlacedTile"/>'s value via <see
    /// cref="IAppCommands.SetChainTsxOwnerTileId"/> (issue #1182), showing the returned validation
    /// error (if any) in <see cref="PropChainTsxOwnerError"/> instead of silently reverting -- the
    /// field is left as the user typed it so they can see and fix what's wrong, rather than having
    /// it snap back with no explanation.</summary>
    private void ApplyChainTsxOwnerTileId()
    {
        if (_suppressPropRefresh) return;
        var chain = _selectedState.SelectedChain;
        if (chain is null || PropChainPlacedTile.Value is not { } value || value < 0) return;

        var error = _appCommands.SetChainTsxOwnerTileId(chain, (uint)value);
        PropChainTsxOwnerError.Text = error;
        PropChainTsxOwnerError.IsVisible = error is not null;
    }

    private void SyncChainTsxOwnerTileIdToFirstFrame()
    {
        var chain = _selectedState.SelectedChain;
        if (chain is null || chain.Frames.Count == 0) return;
        if (_projectManager.ComputeFrameTileId(chain.Frames[0]) is not { } tileId) return;

        var error = _appCommands.SetChainTsxOwnerTileId(chain, tileId);
        PropChainTsxOwnerError.Text = error;
        PropChainTsxOwnerError.IsVisible = error is not null;
        if (error is null)
            PropChainPlacedTile.Value = tileId;
    }

    /// <summary>The selected frames whose <paramref name="group"/> keyframe is on: the only ones an edit to that
    /// group's fields can change, since a skipped frame's own values are ignored (#1478).</summary>
    private List<AnimationFrameSave> InspectorKeyframeFrames(KeyframeGroup group) =>
        InspectorFrames()
            .Where(f => KeyframeInspectorState.IsEffectivelyKeyframe(group, f, _objectFinder.GetAnimationChainContaining(f)))
            .ToList();

    /// <summary>What the color fields display for each of <paramref name="frames"/> (see <see cref="KeyframeInspectorState.DisplayColor"/>).</summary>
    private List<KeyframeColor> InspectorColors(IReadOnlyList<AnimationFrameSave> frames) =>
        frames.Select(f => KeyframeInspectorState.DisplayColor(f, _objectFinder.GetAnimationChainContaining(f), CurrentFrameLengthUnit)).ToList();

    /// <summary>Makes numeric fields read-only and dimmed while they show a computed value.</summary>
    private static void SetComputedLook(bool editable, params NumericUpDown[] fields)
    {
        foreach (var field in fields)
        {
            field.IsReadOnly = !editable;
            field.AllowSpin = editable;
            field.Opacity = editable ? 1.0 : 0.6;
        }
    }

    private AnimationChainSave? ChainOfShape(ShapeSave shape) =>
        _objectFinder.GetAnimationFrameContaining(shape) is { } frame ? _objectFinder.GetAnimationChainContaining(frame) : null;

    /// <summary>The shapes whose <paramref name="group"/> keyframe is on: the only ones an edit to that group's
    /// fields can change, since a skipped shape's own values are ignored (#1478).</summary>
    private List<T> ShapeKeyframes<T>(IReadOnlyList<T> shapes, ShapeKeyframeGroup group) where T : ShapeSave =>
        shapes.Where(s => KeyframeInspectorState.IsEffectivelyKeyframe(group, s, ChainOfShape(s))).ToList();

    private void WireShapeKeyframe(KeyframeControl control, ShapeKeyframeGroup group, Func<IReadOnlyList<ShapeSave>> shapes)
    {
        control.FirstKeyframeNote = "the first frame holding this shape's name is always a keyframe";
        control.KeyframeToggled += isKeyframe =>
        {
            if (_suppressPropRefresh) return;
            if (shapes() is { Count: > 0 } selected) _appCommands.SetShapeKeyframe(selected, group, isKeyframe);
        };
        control.CurveChosen += curve =>
        {
            if (_suppressPropRefresh) return;
            if (shapes() is { Count: > 0 } selected) _appCommands.SetShapeKeyframeCurve(selected, group, curve);
        };
    }

    /// <summary>Shows a shape panel's Offset (and, for rectangles and circles, Size) keyframe controls and fields. A
    /// shape whose keyframe is off shows the value in effect at the start of its frame, read-only and dimmed.</summary>
    private void ShowShapeKeyframes<T>(
        IReadOnlyList<T> shapes, KeyframeControl offsetControl, NumericUpDown x, NumericUpDown y,
        KeyframeControl? sizeControl, NumericUpDown? sizeX, NumericUpDown? sizeY) where T : ShapeSave
    {
        var offsetState = KeyframeInspectorState.ForShapes(ShapeKeyframeGroup.Offset, shapes, ChainOfShape);
        offsetControl.Show(offsetState);
        var offsets = shapes.Select(s => KeyframeInspectorState.DisplayShapeOffset(s, ChainOfShape(s), CurrentFrameLengthUnit)).ToList();
        SetValueOrMixed(x, offsets.Select(o => NumericEdit.ToDecimal(o.X)).ToList());
        SetValueOrMixed(y, offsets.Select(o => NumericEdit.ToDecimal(o.Y)).ToList());
        SetComputedLook(offsetState.FieldsEditable, x, y);

        if (sizeControl is null || sizeX is null) return;
        var sizeState = KeyframeInspectorState.ForShapes(ShapeKeyframeGroup.Size, shapes, ChainOfShape);
        sizeControl.Show(sizeState);
        var sizes = shapes.Select(s => KeyframeInspectorState.DisplayShapeSize(s, ChainOfShape(s), CurrentFrameLengthUnit)).ToList();
        SetValueOrMixed(sizeX, sizes.Select(v => NumericEdit.ToDecimal(v.SizeX)).ToList());
        SetComputedLook(sizeState.FieldsEditable, sizeX);
        if (sizeY is null) return;
        SetValueOrMixed(sizeY, sizes.Select(v => NumericEdit.ToDecimal(v.SizeY)).ToList());
        SetComputedLook(sizeState.FieldsEditable, sizeY);
    }

    private void ApplyKeyframeToggled(KeyframeGroup group, bool isKeyframe)
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0) return;
        _appCommands.SetFrameKeyframe(frames, group, isKeyframe);
    }

    private void ApplyKeyframeCurve(KeyframeGroup group, KeyframeCurveChoice curve)
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0) return;
        _appCommands.SetFrameKeyframeCurve(frames, group, curve);
    }

    private void ApplyFrameFlip()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0) return;
        // ToggleButton.IsChecked is already nullable: null means the checkbox is showing the
        // mixed/indeterminate state (the selection disagrees and the user didn't touch it), so
        // it passes straight through as "leave this axis untouched".
        _appCommands.SetFrameFlip(frames, PropFrameFlipH.IsChecked, PropFrameFlipV.IsChecked, PropFrameFlipD.IsChecked);
    }

    /// <summary>Gives the Length field the open file's unit: suffix, limits and arrow step (#1829).</summary>
    private void ApplyFrameLengthUnitToInspector()
    {
        var unit = CurrentFrameLengthUnit;
        PropFrameLenUnit.Text = unit.Suffix;
        PropFrameLen.Maximum = unit.Maximum;
        PropFrameLen.Minimum = unit.Minimum;
        PropFrameLen.Increment = unit.Step;
    }

    private void ApplyFrameLen()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0 || EditOf(PropFrameLen) is not { } length) return;
        _appCommands.SetFrameLength(frames, length);
    }

    private void ApplyFrameOffset()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorKeyframeFrames(KeyframeGroup.Offset);
        if (frames.Count == 0) return;
        // A null axis is one the user did not edit (see EditOf): SetFrameRelative leaves it alone per-frame.
        NumericEdit? relX = EditOf(PropFrameOffsetX);
        NumericEdit? relY = EditOf(PropFrameOffsetY);
        if (relX is null && relY is null) return;
        _appCommands.SetFrameRelative(frames, relX, relY);
    }

    private void ApplyFrameScale()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorKeyframeFrames(KeyframeGroup.Scale);
        if (frames.Count == 0) return;
        NumericEdit? scaleX = EditOf(PropFrameScaleX);
        NumericEdit? scaleY = EditOf(PropFrameScaleY);
        if (scaleX is null && scaleY is null) return;
        _appCommands.SetFrameScale(frames, scaleX, scaleY);
    }

    private void ApplyFrameColor()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorKeyframeFrames(KeyframeGroup.Color);
        if (frames.Count == 0) return;
        _appCommands.SetFrameColor(frames, ChannelEditOf(PropFrameColorR), ChannelEditOf(PropFrameColorG), ChannelEditOf(PropFrameColorB));
    }

    private void ApplyFrameAlpha()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorKeyframeFrames(KeyframeGroup.Color);
        if (frames.Count == 0) return;
        _appCommands.SetFrameAlpha(frames, ChannelEditOf(PropFrameColorA));
    }

    /// <summary>The channel edit being committed to <paramref name="field"/>. A field the user blanked clears the channel
    /// (omitted from the .achx, so it inherits).</summary>
    private ChannelEdit ChannelEditOf(NumericUpDown field) =>
        _committing is not { } commit || !ReferenceEquals(commit.Field, field) ? ChannelEdit.Keep
        : commit.Relative is { } relative ? ChannelEdit.Edit(relative)
        : field.Value is { } value ? ChannelEdit.Edit(value)
        : ChannelEdit.Clear;

    private void ApplyFrameColorOperation()
    {
        // ComboBox order: 0 = Inherit (null), 1 = Multiply, 2 = Add. -1 is the blank placeholder
        // state RefreshPropertyPanel sets, not a user pick.
        switch (PropFrameColorMode.SelectedIndex)
        {
            case 0: ApplyFrameColorOperation(null); break;
            case 1: ApplyFrameColorOperation(ColorOperation.Multiply); break;
            case 2: ApplyFrameColorOperation(ColorOperation.Add); break;
        }
    }

    private void ApplyFrameColorOperation(ColorOperation? operation)
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0) return;
        if (frames.Any(f => f.ColorOperation != operation))
        {
            _appCommands.SetFrameColorOperation(frames, operation);
        }
        // Inherit is an action, not a value to display: once applied, the combo goes back to blank
        // with the inherited placeholder. Posted because the combo is still mid-SelectionChanged.
        if (operation is null) Dispatcher.UIThread.Post(RefreshPropertyPanel);
    }

    private void ApplyFramePixelCoords()
    {
        if (_suppressPropRefresh) return;
        var frames = InspectorFrames();
        if (frames.Count == 0) return;
        // A null component is one the user did not edit (see EditOf): SetFramePixelRegion leaves it alone per-frame.
        NumericEdit? x = EditOf(PropFramePositionX);
        NumericEdit? y = EditOf(PropFramePositionY);
        NumericEdit? w = EditOf(PropFrameSizeW);
        NumericEdit? h = EditOf(PropFrameSizeH);
        if (x is null && y is null && w is null && h is null) return;
        _appCommands.SetFramePixelRegion(frames, x, y, w, h);
        WireframeCtrl.RefreshFrames();
    }


    private void ApplyRectProps()
    {
        if (_suppressPropRefresh) return;
        var rects = InspectorShapes(_selectedState.SelectedRectangles);
        if (rects.Count == 0) return;

        // A null component means "not the field being committed" (see EditOf and NameOf): leave it alone
        // per-rect. A name applies to every selected rect, which is safe as long as no two share a frame
        // (SetNameOrMixed disables the box for that case).
        NumericEdit? x = EditOf(PropRectOffsetX);
        NumericEdit? y = EditOf(PropRectOffsetY);
        NumericEdit? scaleX = EditOf(PropRectSizeX);
        NumericEdit? scaleY = EditOf(PropRectSizeY);
        string? name = NameOf(PropRectName);
        if (RefuseUnstorable(name, rects[0].Name)) return;

        // Offset and size edits reach only the rectangles whose keyframe for that group is on (#1478): a
        // skipped rectangle shows a computed value that must not be written back as its own.
        if (name != null) _appCommands.SetRectPropsBulk(rects, name, null, null, null, null);
        if (x != null || y != null)
            _appCommands.SetRectPropsBulk(ShapeKeyframes(rects, ShapeKeyframeGroup.Offset), null, x, y, null, null);
        if (scaleX != null || scaleY != null)
            _appCommands.SetRectPropsBulk(ShapeKeyframes(rects, ShapeKeyframeGroup.Size), null, null, null, scaleX, scaleY);
    }

    private void ApplyCircleProps()
    {
        if (_suppressPropRefresh) return;
        var circles = InspectorShapes(_selectedState.SelectedCircles);
        if (circles.Count == 0) return;

        // See ApplyRectProps for the null-means-"don't touch" / same-frame-collision semantics.
        NumericEdit? x = EditOf(PropCircleOffsetX);
        NumericEdit? y = EditOf(PropCircleOffsetY);
        NumericEdit? radius = EditOf(PropCircleRadius);
        string? name = NameOf(PropCircleName);
        if (RefuseUnstorable(name, circles[0].Name)) return;

        // See ApplyRectProps: offset and size edits reach only shapes whose keyframe for that group is on.
        if (name != null) _appCommands.SetCirclePropsBulk(circles, name, null, null, null);
        if (x != null || y != null)
            _appCommands.SetCirclePropsBulk(ShapeKeyframes(circles, ShapeKeyframeGroup.Offset), null, x, y, null);
        if (radius != null)
            _appCommands.SetCirclePropsBulk(ShapeKeyframes(circles, ShapeKeyframeGroup.Size), null, null, null, radius);
    }

    // ── Playback controls wiring ──────────────────────────────────────────────

    private void WirePlaybackControls()
    {
        SpeedInput.Value = 1.0m;
        SpeedInput.ValueChanged += (_, _) =>
            PreviewCtrl.SpeedMultiplier = (double)(SpeedInput.Value ?? 1.0m);
    }

    // ── Timeline transport: Play/Pause button + click-drag scrubbing (#432) ───

    private bool _isTimelineScrubbing;

    private void WireTimelineTransport()
    {
        PlayPauseBtn.Click += (_, _) => PreviewCtrl.TogglePlayPause();
        PreviewCtrl.IsPlayingChanged += UpdatePlayPauseIcon;
        UpdatePlayPauseIcon(PreviewCtrl.IsPlaying);

        // Handle on the scrub surface in both phases (handledEventsToo) so the gesture works
        // even if a child inside the timeline marks the pointer event handled first.
        TimelineScrubSurface.AddHandler(InputElement.PointerPressedEvent, OnTimelinePointerPressed,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        TimelineScrubSurface.AddHandler(InputElement.PointerMovedEvent, OnTimelinePointerMoved,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        TimelineScrubSurface.AddHandler(InputElement.PointerReleasedEvent, OnTimelinePointerReleased,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);

        // Multi-select group preview timeline (#576) — same tunnel+bubble pattern, scoped to
        // whichever track row's frames list is under the pointer at press time.
        GroupTimelineTracks.AddHandler(InputElement.PointerPressedEvent, OnGroupTimelinePointerPressed,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        GroupTimelineTracks.AddHandler(InputElement.PointerMovedEvent, OnGroupTimelinePointerMoved,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        GroupTimelineTracks.AddHandler(InputElement.PointerReleasedEvent, OnGroupTimelinePointerReleased,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void UpdatePlayPauseIcon(bool isPlaying)
    {
        PlayPauseIcon.Path = isPlaying
            ? "avares://AnimationEditor.Views/Assets/icons/svg/IconPause.svg"
            : "avares://AnimationEditor.Views/Assets/icons/svg/IconPlay.svg";
        ToolTip.SetTip(PlayPauseBtn, isPlaying ? "Pause (Space)" : "Play (Space)");
    }

    private void OnTimelinePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(TimelineScrubSurface).Properties.IsLeftButtonPressed) return;
        _isTimelineScrubbing = true;
        e.Pointer.Capture(TimelineScrubSurface);
        ScrubTimelineToPointer(e);
    }

    private void OnTimelinePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_isTimelineScrubbing) ScrubTimelineToPointer(e);
    }

    private void OnTimelinePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isTimelineScrubbing) return;
        _isTimelineScrubbing = false;
        e.Pointer.Capture(null);
    }

    private void ScrubTimelineToPointer(PointerEventArgs e)
    {
        if (_timelineFrames.Count == 0) return;

        // Position relative to the strip's content (the ItemsControl) already accounts for scroll.
        double contentX = e.GetPosition(TimelineStrip).X;
        var widths = new double[_timelineFrames.Count];
        for (int i = 0; i < widths.Length; i++)
            widths[i] = _timelineFrames[i].Width;

        var result = TimelineScrubMapper.Resolve(contentX, widths);
        // A modifier click keeps today's plain frame selection.
        PreviewCtrl.ScrubToFrame(result.FrameIndex, result.Fraction, followShape: e.KeyModifiers == KeyModifiers.None);

        UpdateTimelineScrubber(result.FrameIndex);
        if (result.FrameIndex >= 0 && result.FrameIndex < _timelineFrames.Count)
        {
            double travelWidth = Math.Max(0, _timelineFrames[result.FrameIndex].Width - TimelineFrameVm.PlayheadWidth);
            _timelineFrames[result.FrameIndex].ScrubberOffset = Math.Min(result.LocalX, travelWidth);
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <param name="asPreview">
    /// True for a single click in the Open Project Folder tree (#841): the file opens in the
    /// single reusable preview tab (<see cref="TabManager.OpenPreview"/>) instead of a permanent
    /// one. False (default) for every explicit open — File &gt; Open, recent files, drag-drop,
    /// double-click — which always yields a permanent tab via <see cref="TabManager.OpenOrFocus"/>.
    /// </param>
    private async Task LoadAnimationFileAsync(string fileName, bool asPreview = false)
    {
        // Project panel clicks, File > Open, recent files and drag-drop all land here, so this is the one place
        // that makes opening a file a history entry.
        using var navigation = _navigation.BeginUserAction();
        if (string.IsNullOrEmpty(fileName)) return;
        if (PaneFor(TabEntry.ResolveKind(new FilePath(fileName))) != _achxPane)
        {
            await OpenNonDocumentTabAsync(fileName, asPreview);
            return;
        }

        // Save the leaving tab's state before a different file takes over.
        var leaving = CaptureLeavingActiveTab();
        bool documentInFront = _visiblePane == _achxPane;

        var filePath = new FilePath(fileName);

        // The load below clears/restores undo history as a side effect of loading content, not
        // of the user editing anything -- suppress the StackChanged preview-promote reaction
        // (WireTabBar) for the duration, or every preview-open would immediately self-promote.
        _suppressPreviewPromotion = true;
        try
        {
            var result = asPreview ? _tabManager.OpenPreview(filePath) : _tabManager.OpenOrFocus(filePath);
            var arrivedTab = _tabManager.ActiveTab;

            // Re-opening the file in front leaves its document alone. Behind a .seqj tab the document is still loaded,
            // but the undo stack is the .seqj's. A file changed outside is loaded again: with hot reload off, the next
            // autosave would overwrite the change.
            bool alreadyShown = result == TabOpenResult.Focused && documentInFront
                && (FilePath?)_projectManager.FileName == filePath
                && arrivedTab?.CachedDiskState?.HasChanged(filePath) != true;
            if (alreadyShown)
                FollowActiveTab(arrivedTab!);
            else
                await ShowActiveTabAsync(leaving);
        }
        finally
        {
            _suppressPreviewPromotion = false;
        }
    }

    /// <summary>
    /// Shows (or moves) a thin vertical line in <see cref="DragOverlayCanvas"/> marking where
    /// a dragged tab would land if dropped at <paramref name="xInTabStrip"/> (issue #545) —
    /// otherwise reordering tabs is guesswork until release.
    /// </summary>
    private void ShowTabDropLine(double xInTabStrip)
    {
        double lineX = ComputeTabDropLineX(xInTabStrip);

        _tabDropLine ??= new Border
        {
            Width = 2,
            Background = new SolidColorBrush(EditorColors.DropIndicator),
            IsHitTestVisible = false,
        };
        if (!DragOverlayCanvas.Children.Contains(_tabDropLine))
            DragOverlayCanvas.Children.Add(_tabDropLine);

        var origin = Avalonia.VisualExtensions.TranslatePoint(TabStrip, new Avalonia.Point(0, 0), DragOverlayCanvas) ?? default;
        _tabDropLine.Height = TabStrip.Bounds.Height;
        Canvas.SetLeft(_tabDropLine, origin.X + lineX - 1);
        Canvas.SetTop(_tabDropLine, origin.Y);
    }

    private void RemoveTabDropLine()
    {
        if (_tabDropLine is not null)
            DragOverlayCanvas.Children.Remove(_tabDropLine);
    }

    /// <summary>
    /// Returns the TabStrip-local X coordinate of the drop boundary for <paramref name="xInTabStrip"/>:
    /// the left edge of the first tab whose centre is to the right of it, or the right edge of the
    /// last tab if the pointer is past every tab's centre. Mirrors <see cref="ComputeTabIndexAt"/>'s
    /// traversal but keeps the "past the last tab" case visually distinct (line trails the last tab
    /// instead of sitting on its left edge), which the index alone can't express since both cases
    /// clamp to the same target index.
    /// </summary>
    internal double ComputeTabDropLineX(double xInTabStrip)
    {
        var children = TabStrip.Children;
        if (children.Count == 0) return 0;
        for (int i = 0; i < children.Count; i++)
        {
            var b = children[i].Bounds;
            if (xInTabStrip < b.Left + b.Width / 2.0)
                return b.Left;
        }
        return children[children.Count - 1].Bounds.Right;
    }

    /// <summary>
    /// Returns the tab index that corresponds to the given X coordinate (in the TabStrip
    /// StackPanel's local coordinate space).  Finds the first tab whose centre is to the
    /// right of <paramref name="xInTabStrip"/>; if none, returns the last tab index.
    /// </summary>
    private int ComputeTabIndexAt(double xInTabStrip)
    {
        var children = TabStrip.Children;
        for (int i = 0; i < children.Count; i++)
        {
            var b = children[i].Bounds;
            if (xInTabStrip < b.Left + b.Width / 2.0)
                return i;
        }
        return Math.Max(0, children.Count - 1);
    }

    private static bool IsUntitledTab(TabEntry? tab) =>
        tab != null &&
        (string.IsNullOrEmpty(tab.Path.Original) || TabManager.IsUntitledSentinel(tab.Path.Original));

    /// <summary>
    /// Closes <paramref name="tab"/> in this window and opens it in a brand-new,
    /// fully-independent <see cref="MainWindow"/> instance.
    /// No-op for Untitled (unsaved) tabs — there is no file to move.
    /// </summary>
    private async Task DetachTabAsync(TabEntry tab)
    {
        if (IsUntitledTab(tab)) return;
        var filePath = tab.Path.FullPath;
        // Detaching closes the tab here, so a .seqj whose last save failed asks first, as closing it does.
        if (await PrepareCloseAsync(tab) is not { } toClose) return;
        await CloseTabCoreAsync(toClose);
        var window = DetachedWindowFactory();
        window.Show();
        await window.OpenFileAsTab(filePath);
    }

    /// <summary>Makes the window Detach to New Window opens. Tests replace it so the window uses temp settings.</summary>
    internal Func<MainWindow> DetachedWindowFactory { get; set; } = () => App.CreateDetachedWindow();

    /// <summary>The file the title bar names and its menu acts on, or null for none.</summary>
    private string? TitlePath => ActivePane.TitlePath(_tabManager.ActiveTab);

    private void UpdateTitle()
    {
        var filePath = TitlePath;
        Title = TitleBarHelper.BuildWindowTitle(filePath);

        var hasFile = !string.IsNullOrEmpty(filePath);
        TitleSeparator.IsVisible = hasFile;
        TitleFileName.IsVisible  = hasFile;
        if (hasFile)
        {
            TitleFileName.Text = new FilePath(filePath!).NoPath;
            ToolTip.SetTip(TitleFileName, filePath);
        }
    }

    // ── Theme ─────────────────────────────────────────────────────────────────

    /// <summary>Applies the persisted theme to the application.</summary>
    private void ApplyPersistedTheme()
    {
        if (Avalonia.Application.Current is { } app)
            app.RequestedThemeVariant = ThemeManager.ToVariant(_appSettings.Theme);
    }

    /// <summary>Applies and persists <paramref name="theme"/>; returns the new theme's default canvas colors for the Settings swatches.</summary>
    private (uint Background, uint GuideLine) SetTheme(AppTheme theme)
    {
        _appSettings.Theme = theme;
        ApplyPersistedTheme();
        SaveSettingsFile();
        var palette = CanvasPalette.For(ActualThemeVariant != ThemeVariant.Light);
        return (ToArgb(palette.Background), ToArgb(palette.GuideLine));
    }

    // ── Canvas colors (background + guide line + frame fill) ───────────────────
    // All three live in the Settings → Appearance tab, next to the theme; see SettingsWindowBuilder.

    /// <summary>Pushes the persisted canvas-color overrides onto the canvases affected by each.</summary>
    private void ApplyPersistedCanvasColors()
    {
        WireframeCtrl.CanvasBackgroundOverride = _appSettings.CanvasBackgroundArgb;
        PreviewCtrl.CanvasBackgroundOverride   = _appSettings.CanvasBackgroundArgb;
        SequencePreview.CanvasBackgroundOverride = _appSettings.CanvasBackgroundArgb;
        PreviewCtrl.GuideLineOverride          = _appSettings.GuideLineArgb;
        SequencePreview.GuideLineOverride      = _appSettings.GuideLineArgb;
        WireframeCtrl.FillFrames               = _appSettings.FillFrameRectangles;
    }

    private void SetCanvasBackground(uint? argb)
    {
        _appSettings.CanvasBackgroundArgb = argb;
        WireframeCtrl.CanvasBackgroundOverride = argb;
        PreviewCtrl.CanvasBackgroundOverride   = argb;
        SequencePreview.CanvasBackgroundOverride = argb;
        SaveSettingsFile();
    }

    private void SetGuideLineColor(uint? argb)
    {
        _appSettings.GuideLineArgb = argb;
        PreviewCtrl.GuideLineOverride = argb;
        SequencePreview.GuideLineOverride = argb;
        SaveSettingsFile();
    }

    private void SetFillFrameRectangles(bool value)
    {
        _appSettings.FillFrameRectangles = value;
        WireframeCtrl.FillFrames = value;
        SaveSettingsFile();
    }

    // ── Preview pane height ──────────────────────────────────────────────────
    // The AchxEditorPane's row 3 (bottom preview panel) is resized by dragging the
    // GridSplitter at row 2. See PersistedDimensionValidator for the bounds a stored value
    // is checked against (#904).
    private const double MinPreviewPaneHeight = 80;
    private const double MaxPreviewPaneHeight = 2000;
    private const double DefaultPreviewPaneHeight = 250;

    /// <summary>Applies the persisted (or default, if missing/invalid) preview-pane row height.</summary>
    private void ApplyPersistedPreviewPaneHeight()
    {
        var resolved = PersistedDimensionValidator.Resolve(
            _appSettings.PreviewPaneHeight, MinPreviewPaneHeight, MaxPreviewPaneHeight, DefaultPreviewPaneHeight);
        AchxEditorPane.RowDefinitions[3].Height = new GridLength(resolved, GridUnitType.Pixel);
    }

    /// <summary>
    /// Applies what a <c>.seqj</c> tab's preview remembers across launches: the Shapes, Origin and Bounding Box toggles
    /// (the same <see cref="AppSettingsModel"/> settings the achx toggles use, so a user sees one setting each), and
    /// the preview row height and library column width (siblings of <see cref="AppSettingsModel.PreviewPaneHeight"/>).
    /// </summary>
    private void ApplyPersistedSequenceView()
    {
        SequenceShowShapes.IsChecked = _appSettings.ShowShapes;
        SequenceShowOrigin.IsChecked = _appSettings.ShowOrigin;
        SequenceShowBoundingBox.IsChecked = _appSettings.ShowBoundingBox;
        SequenceEditorPane.RowDefinitions[2].Height = new GridLength(PersistedDimensionValidator.Resolve(
            _appSettings.SequencePreviewPaneHeight, MinPreviewPaneHeight, MaxPreviewPaneHeight, DefaultPreviewPaneHeight), GridUnitType.Pixel);
        SequenceTopGrid.ColumnDefinitions[0].Width = new GridLength(PersistedDimensionValidator.Resolve(
            _appSettings.SequenceLibraryWidth, MinSequenceLibraryWidth, MaxSequenceLibraryWidth, DefaultSequenceLibraryWidth), GridUnitType.Pixel);
        SequenceTimeline.SetColumnWidth(PersistedDimensionValidator.Resolve(
            _appSettings.SequenceTrackColumnWidth, Core.Sequences.TimelineViewport.MinColumnWidth, Core.Sequences.TimelineViewport.MaxColumnWidth, Core.Sequences.TimelineViewport.HeaderWidth));
    }

    private const double MinSequenceLibraryWidth = 100;
    private const double MaxSequenceLibraryWidth = 1200;
    private const double DefaultSequenceLibraryWidth = 220;

    /// <summary>Restores the maximized/restored window state from the last session (#1045).</summary>
    private void ApplyPersistedWindowState()
    {
        if (_appSettings.WindowMaximized)
            WindowState = WindowState.Maximized;
    }

    // ── Sidebar width ─────────────────────────────────────────────────────────
    // The MainContentGrid's column 0 (left sidebar) is resized by dragging the GridSplitter
    // at column 1. See PersistedDimensionValidator for the bounds a stored value is checked
    // against (#1178).
    private const double MinSidebarWidth = 150;
    private const double MaxSidebarWidth = 1200;
    private const double DefaultSidebarWidth = 300;

    /// <summary>Applies the persisted (or default, if missing/invalid) sidebar column width.</summary>
    private void ApplyPersistedSidebarWidth()
    {
        var resolved = PersistedDimensionValidator.Resolve(
            _appSettings.SidebarWidth, MinSidebarWidth, MaxSidebarWidth, DefaultSidebarWidth);
        MainContentGrid.ColumnDefinitions[0].Width = new GridLength(resolved, GridUnitType.Pixel);
    }

    private static uint ToArgb(SKColor color) =>
        (uint)((color.Alpha << 24) | (color.Red << 16) | (color.Green << 8) | color.Blue);

    /// <summary>
    /// Opens a color picker seeded with <paramref name="seed"/> and returns the chosen color
    /// (forced opaque) as a packed <c>0xAARRGGBB</c> value, or <c>null</c> if cancelled.
    /// </summary>
    private async Task<uint?> PickCustomColorAsync(string title, Color seed)
    {
        var colorView = new ColorView { Color = seed };

        var okBtn     = new Button { Content = "OK",     MinWidth = 80 };
        var cancelBtn = new Button { Content = "Cancel", MinWidth = 80 };
        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Avalonia.Thickness(0, 12, 0, 0),
            Children = { okBtn, cancelBtn },
        };

        var root = new DockPanel { Margin = new Avalonia.Thickness(12) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(colorView);

        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Content = root,
        };
        okBtn.Click     += (_, _) => dialog.Close(true);
        cancelBtn.Click += (_, _) => dialog.Close(false);

        if (!await dialog.ShowDialog<bool>(this))
            return null;

        // Force opaque — a translucent canvas fill/guide would composite unpredictably.
        return 0xFF000000u | (colorView.Color.ToUInt32() & 0x00FFFFFFu);
    }

    private Task<uint?> PickCustomCanvasBackgroundAsync()
    {
        var themed = CanvasPalette.For(ActualThemeVariant != ThemeVariant.Light).Background;
        var seed = _appSettings.CanvasBackgroundArgb is uint v
            ? Color.FromUInt32(v)
            : Color.FromArgb(themed.Alpha, themed.Red, themed.Green, themed.Blue);
        return PickCustomColorAsync("Canvas Background", seed);
    }

    private Task<uint?> PickCustomGuideLineColorAsync()
    {
        var themed = CanvasPalette.For(ActualThemeVariant != ThemeVariant.Light).GuideLine;
        var seed = _appSettings.GuideLineArgb is uint v
            ? Color.FromUInt32(v)
            : Color.FromArgb(255, themed.Red, themed.Green, themed.Blue);
        return PickCustomColorAsync("Guide Line Color", seed);
    }

    /// <summary>
    /// Resolves a design-token brush for the application's current theme variant. Used for
    /// C#-built controls that can't bind via DynamicResource in XAML (tab strip, history rows,
    /// dialog builders). All windows inherit the app variant, so this matches their appearance.
    /// </summary>
    private static IBrush ThemedBrush(string key) =>
        Avalonia.Application.Current is { } app
        && app.TryFindResource(key, app.ActualThemeVariant, out var v) && v is IBrush b
            ? b : Brushes.Transparent;

    private void LoadSettingsFile()
    {
        // Program.Main starts the read before Avalonia boots, so by now it is usually done.
        _appSettings = Services.StartupWarmup.TakeSettings(SettingsFilePath)
                       ?? SettingsPreload.Read(SettingsFilePath);
        _appSettings.SeedRecentProjectFolders();
    }

    private void SaveSettingsFile()
    {
        try
        {
            var settingsFile = SettingsFilePath;
            if (IsDetached)
            {
                // The session is the first window's, which may have changed since this window read it.
                var saved = SettingsPreload.Read(settingsFile);
                _appSettings.OpenTabPaths = saved.OpenTabPaths;
                _appSettings.ActiveTabPath = saved.ActiveTabPath;
                _appSettings.LastProjectFolderPath = saved.LastProjectFolderPath;
            }
            // The AnimationEditor subfolder under %APPDATA% won't exist on a fresh install.
            Directory.CreateDirectory(settingsFile.GetDirectoryContainingThis().FullPath);
            File.WriteAllText(settingsFile.FullPath,
                JsonSerializer.Serialize(_appSettings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // File in use or read-only — ignore
        }
    }

    // ── Load-failed error dialog ──────────────────────────────────────────────

    private Task ShowLoadFailedDialogAsync(string filePath, Exception ex)
    {
        var fileName = Path.GetFileName(filePath);
        ShowProblem($"⚠ Could not load '{fileName}': {ex.Message}");
        return Task.CompletedTask;
    }

    private Task<bool> ShowConfirmDialogAsync(string message, string title) =>
        EditorDialogs.ConfirmAsync(_dialogHost, message, title);

    /// <summary>
    /// Test seam for the Save / Don't Save / Cancel prompt shown by
    /// <see cref="CloseTabAsync"/> when closing an untitled tab that has content. Lives here
    /// rather than on the shared <c>IAppCommands</c> delegate surface: that delegate is stubbed
    /// by ~20 tests across unrelated fixtures, and this prompt is UI-layer-only.
    /// </summary>
    internal Func<string, string, Task<SaveDiscardCancelChoice>> ShowSaveDiscardCancelDialogAsync { get; set; } = null!;

    /// <summary>
    /// The prompt for a tab that holds edits its file lacks (an Untitled tab with content, or any file whose last save
    /// failed), so every tab kind words and titles it the same.
    /// </summary>
    internal Task<SaveDiscardCancelChoice> AskSaveBeforeClosingAsync(string tabName) =>
        ShowSaveDiscardCancelDialogAsync($"\"{tabName}\" has unsaved changes. Save before closing?", "Unsaved Changes");

    private Task<SaveDiscardCancelChoice> ShowSaveDiscardCancelDialogAsyncCore(string message, string title) =>
        EditorDialogs.ConfirmSaveDiscardCancelAsync(_dialogHost, message, title);

    /// <summary>
    /// Wires ENTER → <paramref name="onConfirm"/> and ESC → <paramref name="onCancel"/>
    /// on a modal dialog. The handler is attached at the window with
    /// <c>handledEventsToo: true</c> so it still fires when a focused input control
    /// (e.g. <see cref="NumericUpDown"/>) has already marked the key event handled —
    /// which is why <see cref="Button.IsDefault"/>/<see cref="Button.IsCancel"/> alone
    /// are unreliable for dialogs that contain text or numeric inputs.
    /// Also moves focus into the dialog on open: a freshly-shown window has no
    /// focused element, and keyboard input is not routed anywhere until something
    /// is focused, so without this ENTER/ESC do nothing until the user clicks.
    /// </summary>
    internal static void WireDialogKeyboard(Window dialog, Action onConfirm, Action onCancel)
    {
        dialog.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter)       { onConfirm(); e.Handled = true; }
            else if (e.Key == Key.Escape) { onCancel();  e.Handled = true; }
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        dialog.Opened += (_, _) =>
            dialog.GetVisualDescendants()
                  .OfType<InputElement>()
                  .FirstOrDefault(x => x is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
                  ?.Focus();
    }

    // ── String-input dialog helper ────────────────────────────────────────────

    private Task<string?> ShowStringInputDialogAsync(string title, string prompt, string initial = "") =>
        EditorDialogs.PromptStringAsync(_dialogHost, title, prompt, initial);

    // ── Status bar message ────────────────────────────────────────────────────

    private DispatcherTimer? _statusMessageTimer;

    /// <summary>
    /// The ambient status bar label (5 s). Not a pop-up: a failure or refusal calls <see cref="ShowProblem"/> instead.
    /// </summary>
    private void ShowStatusMessage(string text)
    {
        StatusMessage.Text = text;
        StatusMessage.Foreground = ThemedBrush("InkMid");
        StatusMessage.IsVisible = true;

        _statusMessageTimer?.Stop();
        _statusMessageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _statusMessageTimer.Tick += (_, _) =>
        {
            _statusMessageTimer.Stop();
            StatusMessage.IsVisible = false;
            StatusMessage.Text = string.Empty;
        };
        _statusMessageTimer.Start();
    }

    // ── Pop-up notifications ──────────────────────────────────────────────────
    // Two kinds, both drawn by the shared EditorNotificationOverlay hosted as "Notifications".

    /// <summary>
    /// INFO: a confirmation or FYI that needs nothing from the user ("Reloaded x", "Exported x", "'x' was deleted from
    /// disk"). Shows the top-right toast for about 6 s; hovering keeps it. The status bar message is separate.
    /// </summary>
    public void ShowInfo(string message) => Notifications.ShowInfo(message);

    private const string AutoSaveFailedPrefix = "Auto save failed — ";

    /// <summary>
    /// PROBLEM: the user's work is not saved, or an action they asked for failed or was refused ("Auto save failed",
    /// "Could not open x", "Nothing to paste", "Start must be 0 or more"). Shows the top-centre banner for about 8 s,
    /// dismissable, with a Retry button when <paramref name="retry"/> is given; <paramref name="sticky"/> keeps it up until
    /// dismissed. The status bar message is separate.
    /// </summary>
    public void ShowProblem(string message, Action? retry = null, bool sticky = false) => Notifications.ShowProblem(message, retry, sticky);

    // ── Keyboard wiring ───────────────────────────────────────────────────────

    // Single source of truth for global keyboard shortcuts (issue #632). Built once in
    // WireKeyboard and consulted both by the KeyDown dispatch below and by
    // ApplyHotkeyMenuGestureText, so the menu's InputGesture text can never drift from what a
    // keypress actually does.
    private List<HotkeyDefinition> _hotkeys = new();

    /// <summary>Exposes the built registry for tests (e.g. asserting no duplicate gestures).</summary>
    internal IReadOnlyList<HotkeyDefinition> Hotkeys => _hotkeys;

    // Translates Avalonia's native modifier flags into the UI-independent HotkeyModifiers used
    // by AnimationEditor.Core.Hotkeys. Command unifies Control (Windows/Linux) and Meta (macOS).
    private static HotkeyModifiers ToHotkeyModifiers(KeyModifiers modifiers)
    {
        var result = HotkeyModifiers.None;
        if (modifiers.HasFlag(KeyModifiers.Shift)) result |= HotkeyModifiers.Shift;
        if (modifiers.HasFlag(KeyModifiers.Alt)) result |= HotkeyModifiers.Alt;
        if (modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Meta))
            result |= HotkeyModifiers.Command;
        return result;
    }

    private List<HotkeyDefinition> BuildHotkeyDefinitions()
    {
        const HotkeyModifiers Command = HotkeyModifiers.Command;
        const HotkeyModifiers Shift   = HotkeyModifiers.Shift;
        const HotkeyModifiers Alt     = HotkeyModifiers.Alt;

        return new List<HotkeyDefinition>
        {
            new()
            {
                Id = "copy", Description = "Copy", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("C", Command) },
                ShouldSkip = IsTextInputFocused,
                // Each tab kind copies its own selection: a sequence tab copies a sequence, never from the hidden achx.
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.CopySelection(),
            },
            new()
            {
                Id = "cut", Description = "Cut", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("X", Command) },
                ShouldSkip = IsTextInputFocused,
                // Each tab kind cuts its own selection.
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.CutSelection(),
            },
            new()
            {
                Id = "paste", Description = "Paste", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("V", Command) },
                ShouldSkip = IsTextInputFocused,
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.PasteSelection(),
            },
            new()
            {
                Id = "duplicate", Description = "Duplicate", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("D", Command) },
                ShouldSkip = IsTextInputFocused,
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.DuplicateSelection(),
            },
            new()
            {
                Id = "delete", Description = "Delete", Category = "Edit",
                // Mac keyboards have no Delete key; Backspace is what they send. Elsewhere Backspace
                // stays unbound so a stray press never deletes the selection.
                Gestures = _useMacOSChrome
                    ? new[] { new HotkeyGesture("Delete"), new HotkeyGesture("Back") }
                    : new[] { new HotkeyGesture("Delete") },
                // Delete meant for an Inspector field (e.g. clearing the color Mode) never deletes the selection. A sequence tab's
                // Inspector holds only text boxes and checkboxes, so there Delete acts like it does from any other non-text control.
                ShouldSkip = () => IsTextInputFocused() || (IsInspectorFocused() && ActivePane is not SequenceTabPane),
                // Each tab kind deletes its own selection, so a sequence tab never deletes from the hidden achx.
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.DeleteSelection(),
            },
            new()
            {
                Id = "rename", Description = "Rename", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("F2") },
                // Each tab kind renames its own selection in place; a PNG tab refuses it.
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.RenameSelection(),
            },
            new()
            {
                Id = "toggle-diagnostics", Description = "Toggle Render Diagnostics", Category = "View",
                Gestures = new[] { new HotkeyGesture("F3") },
                Scope = HotkeyScope.App,
                Action = ToggleDiagnostics,
            },
            new()
            {
                Id = "undo", Description = "Undo", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("Z", Command, Forbidden: Shift) },
                // An open sequence rename box undoes its own typed text, like any text box.
                ShouldSkip = IsInlineRenameBoxFocused,
                Scope = HotkeyScope.Document,
                Action = Undo,
            },
            new()
            {
                Id = "redo", Description = "Redo", Category = "Edit",
                Gestures = new[]
                {
                    new HotkeyGesture("Y", Command),
                    new HotkeyGesture("Z", Command | Shift, Forbidden: Alt),
                },
                // Mac convention; Ctrl+Y stays first for Windows/Linux. Menus show whichever fits the host.
                MacPreferredGesture = new HotkeyGesture("Z", Command | Shift, Forbidden: Alt),
                ShouldSkip = IsInlineRenameBoxFocused,
                Scope = HotkeyScope.Document,
                Action = Redo,
            },
            new()
            {
                Id = "toggle-play-pause", Description = "Play / Pause Preview", Category = "Playback",
                Gestures = new[] { new HotkeyGesture("Space") },
                // Let a focused button receive Space to activate itself rather than hijacking it.
                ShouldSkip = () => IsTextInputFocused() || IsInspectorFocused() || FocusManager?.GetFocusedElement() is Button,
                // Each tab kind plays its own preview, so a sequence tab never starts the hidden achx preview.
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.TogglePlayback(),
            },
            // The .achx player has no keyboard stepping, so these are the sequence tab's own. All four need the sequence
            // timeline to hold the focus, so the list, the tree, the preview and every text box keep their own keys.
            new()
            {
                Id = "playhead-step-back", Description = "Step Playhead to Previous Frame", Category = "Playback",
                Gestures = new[] { new HotkeyGesture("Left", Forbidden: Command | Shift | Alt) },
                ShouldSkip = () => IsTextInputFocused() || !_sequencePane.PlayheadKeysApply,
                Scope = HotkeyScope.Document,
                Action = () => _sequencePane.StepPlayhead(-1),
            },
            new()
            {
                Id = "playhead-step-forward", Description = "Step Playhead to Next Frame", Category = "Playback",
                Gestures = new[] { new HotkeyGesture("Right", Forbidden: Command | Shift | Alt) },
                ShouldSkip = () => IsTextInputFocused() || !_sequencePane.PlayheadKeysApply,
                Scope = HotkeyScope.Document,
                Action = () => _sequencePane.StepPlayhead(+1),
            },
            new()
            {
                Id = "playhead-start", Description = "Playhead to Start", Category = "Playback",
                Gestures = new[] { new HotkeyGesture("Home", Forbidden: Command | Shift | Alt) },
                ShouldSkip = () => IsTextInputFocused() || !_sequencePane.PlayheadKeysApply,
                Scope = HotkeyScope.Document,
                Action = () => _sequencePane.JumpPlayhead(toEnd: false),
            },
            new()
            {
                Id = "playhead-end", Description = "Playhead to End", Category = "Playback",
                Gestures = new[] { new HotkeyGesture("End", Forbidden: Command | Shift | Alt) },
                ShouldSkip = () => IsTextInputFocused() || !_sequencePane.PlayheadKeysApply,
                Scope = HotkeyScope.Document,
                Action = () => _sequencePane.JumpPlayhead(toEnd: true),
            },
            new()
            {
                Id = "move-up", Description = "Move Selected Up", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("Up", Alt) },
                // Alt+Up/Down opens a focused Inspector combo; don't reorder the selection instead.
                ShouldSkip = () => IsTextInputFocused() || IsInspectorFocused(),
                // Each tab kind moves its own selection (chains and frames, sequences, tracks); a PNG tab refuses it.
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.MoveSelection(-1),
            },
            new()
            {
                Id = "move-down", Description = "Move Selected Down", Category = "Edit",
                Gestures = new[] { new HotkeyGesture("Down", Alt) },
                ShouldSkip = () => IsTextInputFocused() || IsInspectorFocused(),
                Scope = HotkeyScope.Document,
                Action = () => ActivePane.MoveSelection(+1),
            },
            new()
            {
                Id = "nav-back", Description = "Back", Category = "View",
                // Option+Left/Right is word navigation in a Mac text box, and AppKit hands a menu's key equivalent
                // to the menu even there, so on a Mac Back is Cmd+[ (Finder's and browsers' Back) instead.
                Gestures = IsMacOS
                    ? new[] { new HotkeyGesture(Key.OemOpenBrackets.ToString(), Command, Forbidden: Shift | Alt) }
                    : new[] { new HotkeyGesture("Left", Alt) },
                Scope = HotkeyScope.App,
                Action = () => { if (!IsMacOS) _altMenuActivationSuppressor.ArmFromAltArrowReorder(); _ = RunGuardedAsync(() => NavigateHistoryAsync(back: true), "Back"); },
            },
            new()
            {
                Id = "nav-forward", Description = "Forward", Category = "View",
                Gestures = IsMacOS
                    ? new[] { new HotkeyGesture(Key.OemCloseBrackets.ToString(), Command, Forbidden: Shift | Alt) }
                    : new[] { new HotkeyGesture("Right", Alt) },
                Scope = HotkeyScope.App,
                Action = () => { if (!IsMacOS) _altMenuActivationSuppressor.ArmFromAltArrowReorder(); _ = RunGuardedAsync(() => NavigateHistoryAsync(back: false), "Forward"); },
            },
            new()
            {
                Id = "new", Description = "New Animation", Category = "File",
                Gestures = new[] { new HotkeyGesture("N", Command) },
                Scope = HotkeyScope.App,
                Action = () => OnNewClick(null, null!),
            },
            new()
            {
                Id = "load", Description = "Open…", Category = "File",
                Gestures = new[] { new HotkeyGesture("O", Command) },
                Scope = HotkeyScope.App,
                Action = () => _ = RunGuardedAsync(() => LoadAsync(), "Open"),
            },
            new()
            {
                Id = "save", Description = "Save", Category = "File",
                // Shift is forbidden so Ctrl+Shift+S reaches Save As instead of saving in place.
                Gestures = new[] { new HotkeyGesture("S", Command, Forbidden: Shift) },
                Scope = HotkeyScope.Document,
                Action = () => OnSaveClick(null, null!),
            },
            new()
            {
                // Document scope like Save and the Save As menu item: each tab kind that accepts it saves its own document under a new name.
                Id = "save-as", Description = "Save As…", Category = "File",
                Gestures = new[] { new HotkeyGesture("S", Command | Shift) },
                Scope = HotkeyScope.Document,
                Action = () => OnSaveAsClick(null, null!),
            },
            // Ctrl+Plus/Minus zooms whichever panel (wireframe, preview, or the PNG diff pane)
            // currently has keyboard focus — not a fixed pane — because requiring the user to
            // first click away from a panel to reach a different zoom gesture is its own source
            // of confusion. Forbidden:
            // Shift is reserved now, before anything claims it, so that a future app-wide zoom on
            // Ctrl+Shift+Plus/Minus is a pure addition later rather than a retrofit that has to
            // come back and defensively exclude Shift from these two entries after the fact. This
            // is the shape of disambiguation the Gum tool's app-wide vs. per-pane zoom hotkeys
            // never had — they shared one gesture and were split apart only after a double-zoom
            // bug, via a hand-threaded suppression flag at every call site.
            new()
            {
                Id = "panel-zoom-in", Description = "Zoom In (Focused Panel)", Category = "View",
                Gestures = new[] { new HotkeyGesture("OemPlus", Command, Forbidden: Shift) },
                ShouldSkip = () => FocusedPanelZoom() is null,
                Scope = HotkeyScope.App,
                Action = () => FocusedPanelZoom()!.StepUp(),
            },
            new()
            {
                Id = "panel-zoom-out", Description = "Zoom Out (Focused Panel)", Category = "View",
                Gestures = new[] { new HotkeyGesture("OemMinus", Command, Forbidden: Shift) },
                ShouldSkip = () => FocusedPanelZoom() is null,
                Scope = HotkeyScope.App,
                Action = () => FocusedPanelZoom()!.StepDown(),
            },
        };
    }

    // Resolves which pane's ZoomControl the panel-zoom-in/out hotkeys should drive: whichever of
    // WireframeCtrl/PreviewCtrl/PngPane or the sequence preview/timeline currently owns keyboard focus (or is an ancestor of the
    // focused element), else null when none does (e.g. the tree or a text field is focused instead).
    private ZoomControl? FocusedPanelZoom()
    {
        if (FocusManager?.GetFocusedElement() is not Control focused) return null;
        if (focused == WireframeCtrl || WireframeCtrl.IsVisualAncestorOf(focused)) return WireframeZoom;
        if (focused == PreviewCtrl || PreviewCtrl.IsVisualAncestorOf(focused)) return PreviewZoom;
        if (focused == PngPane || PngPane.IsVisualAncestorOf(focused)) return PngZoom;
        if (focused == SequencePreview || SequencePreview.IsVisualAncestorOf(focused)) return SequencePreviewZoom;
        if (focused == SequenceTimeline || SequenceTimeline.IsVisualAncestorOf(focused)) return SequenceTimelineZoom;
        return null;
    }

    // F2: prefer the tree's SelectedItem, fall back to _selectedState when the tree has
    // temporarily lost focus (e.g. immediately after ALT+arrow reorder, where focus shifts
    // before our Background-priority re-focus post runs).
    private void HandleRenameHotkey()
    {
        var vm = AnimTree.SelectedItem as TreeNodeVm
              ?? (_selectedState.SelectedShape is { } ss
                      ? TreeBuilder.FindNodeForData(_treeRoots, ss) : null)
              ?? (_selectedState.SelectedFrame is { } sf
                      ? TreeBuilder.FindNodeForData(_treeRoots, sf) : null)
              ?? (_selectedState.SelectedChain is { } sc
                      ? TreeBuilder.FindNodeForData(_treeRoots, sc) : null);

        if (vm is null) return;

        // Frame nodes are intentionally not renameable: a frame's identity is its index, so its
        // label is the computed positional "Frame N" (see TreeBuilder).
        if (vm.Data is AnimationChainSave chain)
            BeginInlineRename(vm, chain.Name);
        else if (vm.Data is ShapeSave shape)
            BeginInlineRename(vm, shape.Name);
    }

    private void HandleReorderHotkey(int delta)
    {
        _altMenuActivationSuppressor.ArmFromAltArrowReorder();
        _appCommands.HandleReorder(delta);
        // Restore focus to the tree — reorder can cause Avalonia to shift focus away, which
        // would let F2 hit the wrong target for a subsequent rename.
        Dispatcher.UIThread.Post(() => AnimTree.Focus(), DispatcherPriority.Background);
        if (_selectedState.SelectedFrame is not null)
            ShowStatusMessage("Frame labels updated to reflect new positions");
    }

    // Sets each menu item's InputGesture text from the matching registry entry's DisplayText,
    // so the menu can never show a shortcut a keypress doesn't actually trigger (issue #632, #638).
    private void ApplyHotkeyMenuGestureText()
    {
        SetMenuGesture(MenuUndo, "undo");
        SetMenuGesture(MenuRedo, "redo");
        SetMenuGesture(MenuCopy, "copy");
        SetMenuGesture(MenuCut, "cut");
        SetMenuGesture(MenuPaste, "paste");
        SetMenuGesture(MenuDuplicate, "duplicate");
        SetMenuGesture(MenuShowDiagnostics, "toggle-diagnostics");
        SetMenuGesture(MenuNew, "new");
        SetMenuGesture(MenuLoad, "load");
        SetMenuGesture(MenuSave, "save");
        SetMenuGesture(MenuSaveAs, "save-as");
        SetMenuGesture(MenuNavBack, "nav-back");
        SetMenuGesture(MenuNavForward, "nav-forward");
        // Wireframe/Preview Zoom In (and Out) share one gesture — it's contextual to whichever
        // panel has focus — so both menu items truthfully show the same shortcut text.
        SetMenuGesture(MenuWireframeZoomIn, "panel-zoom-in");
        SetMenuGesture(MenuWireframeZoomOut, "panel-zoom-out");
        SetMenuGesture(MenuPreviewZoomIn, "panel-zoom-in");
        SetMenuGesture(MenuPreviewZoomOut, "panel-zoom-out");
        SetMenuGesture(MenuTimelineZoomIn, "panel-zoom-in");
        SetMenuGesture(MenuTimelineZoomOut, "panel-zoom-out");
    }

    private KeyGesture HotkeyMenuGesture(string hotkeyId) =>
        KeyGesture.Parse(_hotkeys.First(h => h.Id == hotkeyId).DisplayTextFor(IsMacOS));

    private void SetMenuGesture(MenuItem item, string hotkeyId) =>
        item.InputGesture = HotkeyMenuGesture(hotkeyId);

    // Sourced from the same registry the KeyDown dispatch and menu gesture text use (#632), so
    // this list can never drift from what a keypress actually does (#634).
    // Lists only what works in the active tab kind: a hotkey whose scope the pane refuses (Save As on a sequence tab) does nothing there.
    private void RefreshShortcutsPanel()
    {
        ShortcutsList.ItemsSource = _hotkeys
            .Where(h => _visiblePane?.Accepts(h.Scope) ?? true)
            .GroupBy(h => h.Category)
            .Select(g => new Models.HotkeyCategoryVm(
                g.Key,
                g.Select(h => new Models.HotkeyEntryVm(h.Description, FormatGestureForDisplay(h))).ToList()))
            .ToList();
    }

    // HotkeyDefinition.DisplayText must keep Avalonia's Key enum names verbatim (e.g. "OemPlus")
    // since SetMenuGesture feeds it to KeyGesture.Parse, which only recognizes real Key names.
    // This panel has no such constraint, so swap in words a user would actually recognize.
    // DisplayText always spells the command modifier "Ctrl"; swap in ⌘ on macOS.
    private string FormatGestureForDisplay(HotkeyDefinition hotkey) =>
        hotkey.DisplayTextFor(IsMacOS).Replace("OemPlus", "Plus").Replace("OemMinus", "Minus")
            .Replace("Ctrl", _commandModifier.DisplayName);

    private void WireKeyboard()
    {
        _hotkeys = BuildHotkeyDefinitions();
        ApplyHotkeyMenuGestureText();
        RefreshShortcutsPanel();

        // Use Tunnel routing so we intercept keys before child controls (e.g. the TreeView,
        // which handles Up/Down for navigation and would mark the event Handled before the
        // default Bubble-phase KeyDown fires).
        AddHandler(KeyDownEvent, (EventHandler<KeyEventArgs>)((_, e) =>
        {
            if (e.Handled) return;

            // Command-modifier hover (Ctrl, or ⌘ on macOS) over the wireframe shows the add-frame
            // cursor; refresh it immediately on press so it doesn't wait for the next pointer move (#882).
            // Windows presses Ctrl itself for a touchpad pinch, which isn't the user holding it.
            if (_commandModifier.IsModifierKey(e.Key) && !WireframeCtrl.WheelSourceDetector.IsPinchInProgress)
                WireframeCtrl.RefreshCursorForCommandModifierChange(isHeld: true);

            var match = HotkeyRegistry.FindMatch(_hotkeys, e.Key.ToString(), ToHotkeyModifiers(e.KeyModifiers));
            if (match is null) return;
            if (!ActivePane.Accepts(match.Scope)) return;
            if (match.ShouldSkip?.Invoke() == true) return;

            e.Handled = true;
            // A command that runs while an in-place rename is open (Ctrl+S, Undo, Back) applies the typed name first, and one
            // that runs during a drag cancels the drag first, so it acts on the document as saved.
            SettlePendingInput();
            match.Action();
        }), RoutingStrategies.Tunnel);

        // Avalonia activates the title-bar menu on Alt KeyUp. Alt+Arrow reorder handles only
        // the arrow KeyDown, so consume the matching Alt release when we armed suppression.
        AddHandler(KeyUpEvent, (EventHandler<KeyEventArgs>)((_, e) =>
        {
            if (e.Handled) return;

            // Mirror image of the KeyDown branch above: drop the add-frame cursor the instant
            // the command modifier is released, without requiring a pointer move (#882).
            if (_commandModifier.IsModifierKey(e.Key))
                WireframeCtrl.RefreshCursorForCommandModifierChange(isHeld: false);

            if (e.Key is Key.LeftAlt or Key.RightAlt &&
                _altMenuActivationSuppressor.TryConsumeIfArmed())
            {
                e.Handled = true;
            }
        }), RoutingStrategies.Tunnel);
    }

    // Returns true when a text-editing control (TextBox) owns keyboard focus.
    // Used to gate frame/shape copy-paste and Delete so those keys still reach
    // the text control instead of being swallowed by the window-level handler.
    private bool IsTextInputFocused()
        => FocusManager?.GetFocusedElement() is TextBox;

    // True while a sequence list row or track header rename box has focus and the user has typed in it. Undo and Redo then
    // belong to the box's own text, not the document; a box nothing was typed in (a fresh Add Sequence) has nothing to
    // undo, so Ctrl+Z still takes the add back. The Edit menu still commits the rename first.
    private bool IsInlineRenameBoxFocused()
        => FocusManager?.GetFocusedElement() is AnimationEditor.Views.Controls.InlineRenameBox { HasTypedText: true };

    // True when keyboard focus is on any control inside the Inspector tab (combos, checkboxes,
    // toggles, buttons, fields). Gates hotkeys whose key the focused field could mean for itself.
    private bool IsInspectorFocused()
        => FocusManager?.GetFocusedElement() is Control focused
           && (focused == InspectorTabContent || InspectorTabContent.IsVisualAncestorOf(focused));

    // ── Copy / Paste ──────────────────────────────────────────────────────────

    // The selected domain object, resolved from the selection model (the source of
    // truth) with the tree node as a fast path. AnimTree.SelectedItem alone is null
    // whenever the selected node isn't realized — e.g. a frame is selected while its
    // chain row is collapsed — even though _selectedState still holds it. Mirrors the
    // shape→frame→chain priority in SyncTreeSelection.
    private object? SelectedData =>
        (AnimTree.SelectedItem as TreeNodeVm)?.Data
        ?? _selectedState.SelectedShape
        ?? _selectedState.SelectedFrame
        ?? (object?)_selectedState.SelectedChain;

    // A command is invoked fire-and-forget (_ = RunGuardedAsync(...)), so an exception inside it would
    // otherwise vanish as an unobserved task exception — which is how a clipboard-serialization failure
    // silently produced "nothing happened". DiscardedTaskGuardTests keeps every discarded task on this guard.
    internal async Task RunGuardedAsync(Func<Task> action, string actionName)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            AppLog.Error($"{actionName} failed.", ex);
            ShowProblem($"⚠ {actionName} failed: {ex.Message}");
        }
    }

    private Task HandleCopyAsync()  => RunGuardedAsync(HandleCopyCoreAsync,  "Copy");
    private Task HandleCutAsync()   => RunGuardedAsync(HandleCutCoreAsync,   "Cut");
    private Task HandlePasteAsync() => RunGuardedAsync(HandlePasteCoreAsync, "Paste");

    /// <summary>
    /// The directory of the currently active <c>.achx</c>, or empty for an unsaved document.
    /// Used to make copied/cut frame texture references self-contained (#1026) so a paste into
    /// a document in a different folder still finds the same physical texture.
    /// </summary>
    private string CurrentAchxFolder =>
        string.IsNullOrEmpty(_projectManager.FileName)
            ? string.Empty
            : new FilePath(_projectManager.FileName).GetDirectoryContainingThis().FullPath;

    private async Task HandleCopyCoreAsync()
    {
        if (IsTextInputFocused()) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;

        if (!SelectionCopyContext.TryGet(
                _selectedState, _objectFinder, _projectManager.AnimationChainListSave,
                out var payload, out var failureMessage))
        {
            if (failureMessage is not null)
            {
                ShowProblem(failureMessage);
                await clipboard.SetTextAsync(string.Empty);
            }
            return;
        }

        await clipboard.SetTextAsync(ClipboardPayload.SerializeFromPayload(payload, CurrentFrameLengthUnit, CurrentAchxFolder, CurrentTokenDocument()));
        _pendingCutState.Clear();
        SyncPendingCutHighlights();
    }

    private async Task HandleCutCoreAsync()
    {
        if (IsTextInputFocused()) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;

        if (!SelectionCopyContext.TryGet(
                _selectedState, _objectFinder, _projectManager.AnimationChainListSave,
                out var payload, out var failureMessage))
        {
            if (failureMessage is not null)
            {
                ShowProblem(failureMessage);
                await clipboard.SetTextAsync(string.Empty);
            }
            return;
        }

        var text = ClipboardPayload.SerializeFromPayload(payload, CurrentFrameLengthUnit, CurrentAchxFolder, CurrentTokenDocument());
        await clipboard.SetTextAsync(text);
        _pendingCutState.Set(payload, _projectManager.AnimationChainListSave!, text);
        SyncPendingCutHighlights();
    }

    private async Task HandlePasteCoreAsync()
    {
        if (IsTextInputFocused()) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;

        var text = await clipboard.TryGetTextAsync();
        if (string.IsNullOrWhiteSpace(text)) return;

        // Something else was copied since the cut, in another window or program: this paste is a plain copy of that.
        if (!_pendingCutState.IsOnClipboard(text))
        {
            _pendingCutState.Clear();
            SyncPendingCutHighlights();
        }

        var acls = _projectManager.AnimationChainListSave;
        if (acls is null) return;

        var selectedData = SelectedData;
        var cutCompletion = _pendingCutState.ResolveCompletion(acls);
        bool completingCut = cutCompletion is CutCompletion.SameDocument or CutCompletion.CrossDocument;
        bool completingCutAcrossDocuments = cutCompletion == CutCompletion.CrossDocument;
        if (cutCompletion == CutCompletion.Stale)
        {
            _pendingCutState.Clear();
            SyncPendingCutHighlights();
        }
        // The cut items may have been edited since: they move as they are now, not as the clipboard has them.
        if (completingCutAcrossDocuments && CutSourceTab() is { } sourceTab)
            text = ClipboardPayload.SerializeFromPayload(_pendingCutState.Payload!, FrameLengthUnit.Of(_pendingCutState.SourceDocument),
                IsUntitledTab(sourceTab) ? null : sourceTab.Path.GetDirectoryContainingThis().FullPath,
                _pendingCutState.SourceDocument is { } cutSource
                    ? new TokenDocument(cutSource, IsUntitledTab(sourceTab) ? null : sourceTab.Path.FullPath)
                    : null);

        bool ok = ClipboardPayload.TryDeserialize(text, CurrentFrameLengthUnit, _projectManager.GetTextureSizeInPixels,
            out var chains, out var frames, out var shapes, out var tokenFiles);
        if (!ok) return;

        if (chains is { Count: > 0 })
        {
            if (cutCompletion == CutCompletion.SameDocument)
                _appCommands.PasteChainsCut(_pendingCutState.Chains);
            else
            {
                QueuePastedChainExpandFromSources(chains, chains);
                _appCommands.PasteChains(chains, tokenFiles: tokenFiles);
                if (completingCutAcrossDocuments)
                    RemoveCutSourcesAndSaveTheirDocument(chains);
            }
        }
        else if (frames is { Count: > 0 })
        {
            var (targetChain, insertIndex) = PastePlacementLogic.ResolveFramePasteTarget(
                acls, selectedData, _objectFinder, _selectedState);
            if (targetChain is null) return;

            EditResult? refused = cutCompletion == CutCompletion.SameDocument
                ? TsxEdit.CheckFrameMove(_projectManager, targetChain, _pendingCutState.Frames, insertIndex ?? targetChain.Frames.Count)
                : TsxEdit.CheckFrameSize(_projectManager, targetChain, frames);
            if (refused is not null)
            {
                ShowProblem($"⚠ {refused.Errors[0]}");
                return;
            }

            if (completingCutAcrossDocuments)
            {
                if (!_appCommands.PasteFrames(targetChain, frames, insertIndex, tokenFiles)) return;
                RemoveCutSourcesAndSaveTheirDocument([targetChain]);
            }
            else if (completingCut)
                _appCommands.PasteFramesCut(targetChain, _pendingCutState.Frames, insertIndex);
            else
                _appCommands.PasteFrames(targetChain, frames, insertIndex, tokenFiles);
            RefreshChainNode(targetChain);
            _appCommands.RefreshWireframe();
            SyncTreeSelection();
        }
        else if (shapes is { Count: > 0 })
        {
            if (_projectManager.IsNativeTsxProject)
            {
                ShowProblem($"⚠ {TsxEdit.ShapesRefusal}");
                return;
            }
            var frame = _selectedState.SelectedFrame;
            if (frame is null) return;
            // Cut/paste (same-document or cross-document) keeps a single-target destination
            // (see #1099 follow-up); a plain paste applies to every selected frame, not just
            // the last-clicked one.
            IReadOnlyList<AnimationFrameSave> targetFrames = completingCut
                ? new[] { frame }
                : _selectedState.SelectedFrames;

            if (completingCutAcrossDocuments)
            {
                if (!_appCommands.PasteShapes(frame, shapes, tokenFiles)) return;
                RemoveCutSourcesAndSaveTheirDocument([]);
            }
            else if (completingCut)
            {
                _appCommands.PasteShapesCut(frame, _pendingCutState.Shapes);
            }
            else
            {
                _appCommands.PasteShapes(targetFrames, shapes, tokenFiles);
            }
            foreach (var targetFrame in targetFrames)
                RefreshFrameNode(targetFrame);
            SyncTreeSelection();
        }

        if (completingCut)
        {
            _pendingCutState.Clear();
            SyncPendingCutHighlights();
        }
    }

    /// <summary>
    /// Completes a cross-document cut: takes the cut items out of the document they came from and
    /// writes that document to its file. The source is a background tab's cached model, which no
    /// auto-save covers; left unsaved, the chain would come back from disk when that tab is closed,
    /// reopened or hot-reloaded, leaving the project with it twice. Keeps the cut items (the paste was a copy)
    /// when the save of the document they were pasted into did not store <paramref name="pastedInto"/> in full.
    /// </summary>
    private void RemoveCutSourcesAndSaveTheirDocument(IReadOnlyList<AnimationChainSave> pastedInto)
    {
        if (!_appCommands.LastSaveStored(pastedInto)) return;
        var source = _pendingCutState.SourceDocument;
        var sourceTab = CutSourceTab();
        if (source is null || sourceTab is null) return;
        var namesBefore = source.AnimationChains.Select(chain => chain.Name).ToList();
        if (!_appCommands.CutFromBackgroundTab(sourceTab, _pendingCutState)) return; // all of them in locked chains

        if (sourceTab.Kind != TabKind.Achx || IsUntitledTab(sourceTab)) return;
        if (!_appCommands.SaveDocument(sourceTab)) return; // the file still has them
        WarnAboutBrokenSequences(sourceTab.Path.FullPath, new RemovedChainNames(source, "Cutting",
            namesBefore.Except(source.AnimationChains.Select(chain => chain.Name)).ToList()));
    }

    /// <summary>The background tab the pending cut was made in, or null when it was closed since.</summary>
    private TabEntry? CutSourceTab() => _pendingCutState.SourceDocument is { } source
        ? _tabManager.Tabs.FirstOrDefault(tab => ReferenceEquals(tab.CachedEditorModel, source))
        : null;

    private void SyncPendingCutHighlights()
    {
        void Walk(TreeNodeVm node)
        {
            node.IsPendingCut = node.Data is not null && _pendingCutState.Contains(node.Data);
            foreach (var child in node.Children)
                Walk(child);
        }
        foreach (var root in _treeRoots)
            Walk(root);
        WireframeCtrl.InvalidateVisual();
        PreviewCtrl.InvalidateVisual();
    }

    private bool IsInTree(TreeNodeVm row) =>
        row.Data is { } data && ReferenceEquals(TreeBuilder.FindNodeForData(_treeRoots, data), row);

    private bool TreeMultiSelectionAlreadySynced(IReadOnlyList<object> dataObjects)
    {
        if (AnimTree.SelectedItems is null) return dataObjects.Count == 0;
        var selected = AnimTree.SelectedItems.OfType<TreeNodeVm>().ToList();
        if (selected.Count != dataObjects.Count) return false;
        var dataSet = new HashSet<object>(dataObjects);
        return selected.All(n => n.Data is not null && dataSet.Contains(n.Data) && IsInTree(n));
    }

    /// <summary>
    /// One-way push of model multi-selection into the tree. Must not write back to
    /// <see cref="ISelectedState.SelectedNodes"/> or call <see cref="TreeBuilder.RouteNodeSelection"/> —
    /// that is <see cref="OnTreeSelectionChanged"/>'s job and causes a SelectionChanged loop.
    /// </summary>
    private void SyncTreeMultiSelection(IReadOnlyList<object> dataObjects, bool expandAncestors)
    {
        if (TreeMultiSelectionAlreadySynced(dataObjects))
            return;

        var nodes = new List<TreeNodeVm>();
        bool chainsOnly = dataObjects.All(d => d is AnimationChainSave);
        foreach (var data in dataObjects)
        {
            if (expandAncestors && !chainsOnly)
                TreeBuilder.ExpandAncestorsOf(_treeRoots, data);
            var node = TreeBuilder.FindNodeForData(_treeRoots, data);
            if (node is not null)
                nodes.Add(node);
        }

        if (nodes.Count == 0 && dataObjects.Count > 0)
            return;

        bool prior = _suppressTreeSelectionHandling;
        _suppressTreeSelectionHandling = true;
        try
        {
            WithPreservedAnimTreeScroll(() =>
            {
                AnimTree.SelectedItems!.Clear();
                foreach (var node in nodes)
                    AnimTree.SelectedItems.Add(node);
            });
        }
        finally
        {
            _suppressTreeSelectionHandling = prior;
        }
    }

    // ── Duplicate ─────────────────────────────────────────────────────────────

    // Mirrors HandleCopyAsync's selection dispatch exactly (chain/frame/rect/circle) so
    // every type that can be copied can also be duplicated. Each duplicate places the copy
    // adjacent to its source and selects it; flip-H/flip-V chain variants stay menu-only.
    private void HandleDuplicate()
    {
        if (IsTextInputFocused()) return;

        if (!SelectionCopyContext.TryGet(
                _selectedState, _objectFinder, _projectManager.AnimationChainListSave,
                out var payload, out var failureMessage))
        {
            if (failureMessage is not null)
                ShowProblem(failureMessage);
            return;
        }

        _appCommands.DuplicateSelection(payload);
        if (payload.Kind == CopySelectionKind.Chain)
        {
            var copies = _selectedState.SelectedChains;
            QueuePastedChainExpandFromSources(payload.Chains, copies);
            RefreshTreeView();
        }
        else if (payload.Kind == CopySelectionKind.Frame && payload.Frames.Count > 0)
        {
            var chain = _objectFinder.GetAnimationChainContaining(payload.Frames[0]);
            if (chain is not null) RefreshChainNode(chain);
            SyncTreeSelection();
        }
        else if (payload.Kind == CopySelectionKind.Shape && payload.Shapes.Count > 0
                 && _selectedState.SelectedFrame is { } shapeFrame)
        {
            RefreshFrameNode(shapeFrame);
            SyncTreeSelection();
        }
    }

    // Flip variants aren't part of the Ctrl+D path (HandleDuplicate has no flip concept),
    // so this mirrors its multi-select dispatch for chains only: duplicate every selected
    // chain (falling back to the right-clicked one when nothing is selected) with the flip
    // flag applied, via the same AppCommands.DuplicateChains batch HandleDuplicate uses.
    private void HandleDuplicateChainsFlip(AnimationChainSave rightClicked, ChainFlip flip)
    {
        var selected = _selectedState.SelectedChains;
        var sources = selected.Count > 0 ? selected : new List<AnimationChainSave> { rightClicked };
        var copies = _appCommands.DuplicateChains(sources, flip);
        QueuePastedChainExpandFromSources(sources, copies);
        RefreshTreeView();
    }

    // ── Delete ────────────────────────────────────────────────────────────────

    private void HandleDelete()
    {
        // A rapid multi-row tree selection (Ctrl+click several chains/frames) can still have its
        // trailing catch-up sync pending (see FlushPendingTreeSelectionBurst's doc comment) when
        // Delete fires. Reading SelectedChains/SelectedFrames below without flushing first would
        // delete only the partial, stale selection the leading-edge sync captured -- and the
        // pending sync would then still run afterward and resync SelectedNodes from the tree's
        // full (unchanged) selection, resurrecting the rows just deleted back into the selection
        // so the wireframe draws their frames again. See issue #1172.
        FlushPendingTreeSelectionBurst();

        // Pointer over a polygon vertex: Delete removes that point, not the shape.
        if (PreviewCtrl.TryDeleteHoveredVertex()) return;

        // Delete every selected item, whatever the mix of animations, frames and shapes, as a
        // single undo step. All kinds are fully undoable, so they delete immediately and surface
        // an undo toast rather than a confirmation dialog.
        var bag = _selectedState.SelectedNodes;
        if (bag.Count > 1 && bag.Select(n => n switch { AnimationChainSave => 0, AnimationFrameSave => 1, ShapeSave => 2, _ => -1 })
                .Where(kind => kind >= 0).Distinct().Count() > 1)
        {
            _appCommands.DeleteSelection(
                bag.OfType<AnimationChainSave>().ToList(),
                bag.OfType<AnimationFrameSave>().ToList(),
                bag.OfType<ShapeSave>().Cast<object>().ToList());
            return;
        }

        switch (SelectedData)
        {
            case AnimationChainSave chainToDel:
            {
                var chains = _selectedState.SelectedChains;
                _appCommands.DeleteAnimationChains(chains.Count > 0 ? chains : new List<AnimationChainSave> { chainToDel });
                break;
            }
            case AnimationFrameSave frameToDel:
            {
                var frames = _selectedState.SelectedFrames;
                _appCommands.DeleteFrames(frames.Count > 0 ? frames : new() { frameToDel });
                break;
            }
            case ShapeSave shapeToDel:
            {
                var shapes = _selectedState.SelectedShapes;
                if (!shapes.Contains(shapeToDel)) shapes.Add(shapeToDel);
                _appCommands.DeleteShapes(shapes);
                break;
            }
        }
    }

    /// <summary>The undo step of the deletion the deleted toast is for.</summary>
    private IUndoableCommand? _toastDeletion;

    private bool IsToastDeletionLast() =>
        _appCommands.IsDocumentTabInFront?.Invoke() != false && _undoManager.UndoHistory.LastOrDefault() == _toastDeletion;

    // Its Undo would undo something else (#2183).
    private void HideStaleDeletedToast()
    {
        if (_toastDeletion is null || IsToastDeletionLast()) return;
        _toastDeletion = null;
        Notifications.HideItemDeleted();
    }

    private void UndoToastDeletion()
    {
        SettlePendingInput(); // a name being typed becomes the last step
        if (IsToastDeletionLast()) Undo();
    }

    private void ShowItemDeleted(string label) => Notifications.ShowItemDeleted(label);

    /// <summary>Test hook — invokes <see cref="HandleDelete"/> as if the Delete key were pressed.</summary>
    internal void HandleDeleteForTest() => HandleDelete();

    // ── Add Multiple Frames ───────────────────────────────────────────────────

    private Task AskAddMultipleFramesAsync(AnimationChainSave chain) =>
        EditorDialogs.ShowAddMultipleFramesAsync(
            _dialogHost, _appCommands, chain, message => ShowStatusMessage(message));

    // ── Adjust Offsets ────────────────────────────────────────────────────────

    private Task AskAdjustOffsetsAsync(AnimationChainSave chain) =>
        EditorDialogs.ShowAdjustOffsetsAsync(_dialogHost, _appCommands, chain);

    // ── Inline rename helpers ─────────────────────────────────────────────────

    /// <summary>
    /// Double-tap on the text label of a tree node. Marks the event handled so it does
    /// not bubble to <see cref="OnAnimTreeDoubleTapped"/>, then routes the gesture
    /// through <see cref="HandleHeaderTextDoubleTap"/>.
    /// </summary>
    private void OnHeaderTextDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Control src) return;
        var tvi = src.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        if (tvi?.DataContext is not TreeNodeVm vm) return;
        // The label TextBlock stretches across the row, so a shape's blank space right of the text lands
        // here too; only the text itself renames, the rest of the row centers (#1925).
        if (vm.Data is ShapeSave && !IsOverLabelText(tvi, e.GetPosition)) return;
        e.Handled = true;
        HandleHeaderTextDoubleTap(vm);
    }

    /// <summary>
    /// True when the pointer is over the row's name text itself. The name TextBlock is stretched across
    /// the row, so its bounds cover the blank space after the text; its desired width is the text's extent.
    /// </summary>
    private static bool IsOverLabelText(TreeViewItem tvi, Func<Avalonia.Visual?, Avalonia.Point> getPosition)
    {
        var label = tvi.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(
            b => b.Name == "RowHeaderLabel" && ReferenceEquals(b.DataContext, tvi.DataContext) && b.IsVisible);
        if (label is null) return false;
        var pos = getPosition(label);
        return pos.X >= 0 && pos.X <= label.DesiredSize.Width && pos.Y >= 0 && pos.Y <= label.Bounds.Height;
    }

    /// <summary>
    /// Routes a double-tap on a tree node's text <em>label</em>. Chains and shapes inline-rename
    /// (their names are meaningful); a frame centers the wireframe on itself instead.
    /// <see cref="AnimationFrameSave.Name"/> is only a tree display label and is not referenced
    /// anywhere else, so the more useful center-on-frame gesture wins the text-label real estate.
    /// </summary>
    internal void HandleHeaderTextDoubleTap(TreeNodeVm vm)
        => HandleAnimTreeNodeDoubleTap(vm, isLabelDoubleTap: true);

    /// <summary>
    /// Double-tap on blank space in a tree row (not the text label, not a Button) → focus the
    /// node instead of renaming it (#716). For a chain this selects all its frames (so they draw
    /// with the shrink-to-rest reveal, #542) and fits them into the wireframe view via
    /// <see cref="WireframeControl.FitChainToView"/>; frame/rect/circle already center themselves
    /// via <see cref="HandleAnimTreeNodeDoubleTap"/>.
    /// </summary>
    private void OnAnimTreeDoubleTapped(object? sender, TappedEventArgs e)
    {
        // If the TextBlock's DoubleTapped handler already handled the event (inline rename),
        // or if the + button's DoubleTapped handler consumed it, skip.
        if (e.Handled) return;
        if (e.Source is not Control src) return;
        // Only the header/rename label is excluded (its own DoubleTapped handler already routes
        // it to rename) — other TextBlocks in the row, like the frame-count "Meta" label, are
        // genuine blank-row space and must still reach the focus gesture below (#716).
        var rowItem = src.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        bool overLabel = rowItem?.DataContext is TreeNodeVm { Data: ShapeSave }
            ? IsOverLabelText(rowItem, e.GetPosition)
            : src is TextBlock { Name: "RowHeaderLabel" };
        if (overLabel)
        {
            // The label's own handler normally took this (e.Handled above); route here when the press
            // source was not the label but the pointer is over the name text.
            if (rowItem?.DataContext is TreeNodeVm { Data: ShapeSave } labelVm
                && HandleAnimTreeNodeDoubleTap(labelVm, isLabelDoubleTap: true))
                e.Handled = true;
            return;
        }
        // Belt-and-suspenders: exclude clicks that originated from inside a Button even if
        // the Button's DoubleTapped handler didn't fire (e.g. focus or routing edge cases).
        // The event source is often a visual child (ContentPresenter, SVG icon, etc.),
        // not the Button itself, so a simple `is Button` check is insufficient.
        if (src.FindAncestorOfType<Button>(includeSelf: true) is not null) return;
        var tvi = src.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        if (tvi?.DataContext is not TreeNodeVm vm) return;
        if (!HandleAnimTreeNodeDoubleTap(vm, isLabelDoubleTap: false)) return;
        e.Handled = true;
    }

    /// <summary>
    /// Routes a double-tap on a tree node to the appropriate action.
    /// <paramref name="isLabelDoubleTap"/> distinguishes the text-label gesture (chain/shape →
    /// inline rename) from every other double-tap on the row (chain → focus/fit its frames, #716;
    /// shape → center the preview on it).
    /// Returns <c>true</c> when a recognised action was performed.
    /// </summary>
    internal bool HandleAnimTreeNodeDoubleTap(TreeNodeVm vm, bool isLabelDoubleTap = false)
    {
        switch (vm.Data)
        {
            case AnimationChainSave chain when isLabelDoubleTap:
                BeginInlineRename(vm, chain.Name);
                return true;
            case AnimationChainSave chain:
                // Selecting the chain (the click that preceded this double-click) already makes
                // every one of its frames draw highlighted with the shrink-to-rest reveal (#542)
                // — see WireframeControl.ComputeHighlightedFrames. Double-click's only remaining
                // job is moving the camera onto them (#716). No-op for an empty chain:
                // FitChainToView already no-ops with nothing to fit.
                FocusChain(chain);
                return true;
            case AnimationFrameSave frame:
                WireframeCtrl.CenterOnFrame(frame);
                // Bring the sprite into view in the preview too — center on the frame's
                // offset, not the entity origin, or a large-offset frame stays off-screen.
                PreviewCtrl.CenterOnRow(frame);
                return true;
            case ShapeSave shape when isLabelDoubleTap:
                BeginInlineRename(vm, shape.Name);
                return true;
            case ShapeSave shape:
                PreviewCtrl.CenterOnRow(shape);
                return true;
            default:
                return false;
        }
    }

    private void OnInlineRenameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is not TextBox tb) return;
        if (tb.DataContext is not TreeNodeVm vm) return;

        if (e.Key == Key.Return)
        {
            e.Handled = true;
            CommitInlineRename(vm, tb.Text ?? string.Empty);
            FocusTreeRow(vm);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            vm.CancelEdit();
            FocusTreeRow(vm);
        }
        else if (e.Key is Key.Left or Key.Right)
        {
            // Same Tunnel-interception point as Enter/Escape above (issue #591): this runs
            // before TreeViewItem.OnKeyDown, which otherwise treats Left/Right as
            // expand/collapse and steals keyboard focus off the TextBox (ending the rename
            // via OnInlineRenameLostFocus) instead of just moving the caret. We move the
            // caret ourselves rather than re-dispatching the key, since re-raising it on the
            // TextBox would route back through this same Tunnel handler.
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Shift extends the selection from its fixed end; the caret is the moving end.
                var length = (tb.Text ?? string.Empty).Length;
                var caret = Math.Clamp(tb.CaretIndex, 0, length);
                var anchor = tb.SelectionStart == tb.SelectionEnd
                    ? caret
                    : (tb.SelectionStart == caret ? tb.SelectionEnd : tb.SelectionStart);
                var moved = Math.Clamp(caret + (e.Key == Key.Left ? -1 : 1), 0, length);
                // Setting CaretIndex collapses the selection, so it goes first.
                tb.CaretIndex = moved;
                tb.SelectionStart = anchor;
                tb.SelectionEnd = moved;
                return;
            }
            var min = Math.Min(tb.SelectionStart, tb.SelectionEnd);
            var max = Math.Max(tb.SelectionStart, tb.SelectionEnd);
            var hasSelection = min != max;
            var newCaret = e.Key == Key.Left
                ? (hasSelection ? min : Math.Max(0, tb.CaretIndex - 1))
                : (hasSelection ? max : Math.Min((tb.Text ?? string.Empty).Length, tb.CaretIndex + 1));
            tb.SelectionStart = newCaret;
            tb.SelectionEnd = newCaret;
        }
        else if (e.Key is Key.Up or Key.Down)
        {
            // Single-line rename box: Up/Down have no caret meaning. Swallow them here so
            // TreeViewItem doesn't navigate to a sibling row and end the rename via focus loss.
            e.Handled = true;
        }
    }

    /// <summary>
    /// Shift+Up/Down range-select (#1023): extends the selection by one visible row from a
    /// fixed anchor (<see cref="_treeSelectionAnchor"/>), the far end moving with each key
    /// press — the same semantics as Shift+Click range-select. Plain Up/Down (no Shift) is
    /// untouched and falls through to Avalonia's native single-selection navigation.
    /// </summary>
    private void OnAnimTreeShiftArrowKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Shift)) return;
        if (e.Key is not (Key.Up or Key.Down)) return;
        if (e.Source is TextBox) return; // inline rename owns Up/Down; see OnInlineRenameKeyDown

        var visible = TreeBuilder.FlattenVisible(_treeRoots);
        if (visible.Count == 0) return;

        var anchor = _treeSelectionAnchor ?? AnimTree.SelectedItem as TreeNodeVm;
        if (anchor is null) return;
        int anchorIndex = visible.IndexOf(anchor);
        if (anchorIndex < 0) return;

        // The current selection's far end is whichever bound of its index range isn't the
        // anchor — this lets the range's growth direction be read back from AnimTree.SelectedItems
        // itself rather than tracking a second piece of state.
        var selectedIndices = AnimTree.SelectedItems!.OfType<TreeNodeVm>()
            .Select(n => visible.IndexOf(n))
            .Where(i => i >= 0)
            .ToList();
        int lo = selectedIndices.Count > 0 ? selectedIndices.Min() : anchorIndex;
        int hi = selectedIndices.Count > 0 ? selectedIndices.Max() : anchorIndex;
        int farIndex = lo == anchorIndex ? hi : lo;

        int newFarIndex = e.Key == Key.Down
            ? Math.Min(visible.Count - 1, farIndex + 1)
            : Math.Max(0, farIndex - 1);

        int rangeLo = Math.Min(anchorIndex, newFarIndex);
        int rangeHi = Math.Max(anchorIndex, newFarIndex);

        _isApplyingShiftRangeSelection = true;
        try
        {
            AnimTree.SelectedItems!.Clear();
            for (int i = rangeLo; i <= rangeHi; i++)
                AnimTree.SelectedItems.Add(visible[i]);
        }
        finally
        {
            _isApplyingShiftRangeSelection = false;
        }

        e.Handled = true;
    }

    /// <summary>
    /// Home selects the first visible row and End the last, as in a file manager. Visible means
    /// after the search filter and collapsed chains, so End lands on the last row the user can
    /// see, not on a frame hidden inside a collapsed chain. Focus follows the row so the arrow
    /// keys carry on from there.
    /// </summary>
    private void OnAnimTreeHomeEndKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Home or Key.End)) return;
        if (e.Source is TextBox) return; // inline rename owns the caret keys

        var visible = TreeBuilder.FlattenVisible(_treeRoots);
        if (visible.Count == 0) return;

        var target = e.Key == Key.Home ? visible[0] : visible[^1];
        AnimTree.SelectedItems!.Clear();
        AnimTree.SelectedItems.Add(target);
        _treeSelectionAnchor = target;
        FocusTreeRow(target);
        e.Handled = true;
    }

    // AnimTree (the TreeView itself) has Focusable=false — only its TreeViewItem containers
    // are focusable — so AnimTree.Focus() is always a no-op. Committing/cancelling a rename
    // also flips the TextBox's IsVisible binding off, and Avalonia's own focus-fallback (moving
    // focus off a now-invisible control) runs on a later dispatcher tick than this handler.
    // Without an explicit refocus posted after that fallback, keyboard focus ends up on
    // whatever window chrome is next in tab order (e.g. the minimize button) instead of back
    // on the row that was being renamed.
    private void FocusTreeRow(TreeNodeVm vm)
        => Dispatcher.UIThread.Post(() =>
        {
            AnimTree.GetVisualDescendants()
                .OfType<TreeViewItem>()
                .FirstOrDefault(t => t.DataContext == vm)
                ?.Focus();
        }, DispatcherPriority.Render);

    private void OnInlineRenameLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox tb) return;
        if (tb.DataContext is not TreeNodeVm vm) return;
        if (!vm.IsEditing) return;
        CommitInlineRename(vm, tb.Text ?? string.Empty);
    }

    private void BeginInlineRename(TreeNodeVm vm, string initialText)
    {
        vm.EditingText = initialText;
        vm.IsEditing = true;
        // After the visual tree updates, focus and select-all in the TextBox
        Dispatcher.UIThread.Post(() =>
        {
            var tb = AnimTree.GetVisualDescendants()
                .OfType<TextBox>()
                .FirstOrDefault(t => t.DataContext == vm);
            if (tb is null) return;
            tb.Focus();
            tb.SelectAll();
        }, DispatcherPriority.Render);
    }

    private void BeginInlineRenameSelected(AnimationChainSave chain)
    {
        var vm = TreeBuilder.FindNodeForData(_treeRoots, chain);
        if (vm is null) return;
        BeginInlineRename(vm, chain.Name);
    }

    private void CommitInlineRename(TreeNodeVm vm, string newName)
    {
        newName = newName.Trim();
        vm.IsEditing = false;

        EditResult? result = null;
        if (vm.Data is AnimationChainSave chain)
            result = RenameEdit.RenameChain(_projectManager, _appCommands, chain, newName);
        else if (vm.Data is ShapeSave shape)
            result = RenameEdit.RenameShape(_appCommands, _objectFinder, shape, newName);

        // An emptied shape name reverts silently; everything else that fails is reported.
        if (result is { Success: false } && !(vm.Data is ShapeSave && result.HasError(EditErrorCode.EmptyName)))
            ShowProblem(result.Errors[0]);

        AnimTree.Focus();
    }

    internal void CommitInlineRenamePublic(TreeNodeVm vm, string newName) =>
        CommitInlineRename(vm, newName);

    /// <summary>
    /// Applies what is typed into the Inspector field that has the focus, as Enter would, when the document is left or
    /// saved. A field otherwise commits its text on Enter or focus loss, which a tab switch, Ctrl+S, back/forward or opening
    /// another file does not cause. The Apply methods read the selection, so this runs before the selection changes.
    /// </summary>
    private void CommitPendingInspectorField()
    {
        if (FocusManager?.GetFocusedElement() is not Avalonia.Visual focused) return;
        foreach (var control in focused.GetSelfAndVisualAncestors().OfType<Control>())
        {
            if (!_commitTyped.TryGetValue(control, out var commit)) continue;
            commit();
            _appCommands.SealPendingEdits();
            return;
        }
    }

    /// <summary>
    /// The part of <see cref="CommitPendingInspectorField"/> that any command causes: the name and texture boxes. A number
    /// or event box keeps its text through a command that stays in the document (undo, redo, playback).
    /// </summary>
    private void CommitPendingInspectorName()
    {
        if (FocusManager?.GetFocusedElement() is TextBox box && _commitTyped.TryGetValue(box, out var commit)) commit();
    }

    /// <summary>The ANIMATIONS tree nodes whose in-place rename box is open.</summary>
    private List<TreeNodeVm> EditingTreeNodes()
    {
        var editing = new List<TreeNodeVm>();
        void Collect(IEnumerable<TreeNodeVm> nodes)
        {
            foreach (var node in nodes)
            {
                if (node.IsEditing) editing.Add(node);
                Collect(node.Children);
            }
        }
        Collect(_treeRoots);
        return editing;
    }

    /// <summary>
    /// Applies the name typed into an open ANIMATIONS-tree rename, as Enter would. The tree's own commit is the box
    /// losing focus, which a tab switch, a hotkey, undo, back/forward or a press on blank space does not cause; those
    /// reach it through <see cref="SettlePendingInput"/>. A refused name shows the message and keeps the old one.
    /// </summary>
    private void CommitPendingTreeRename()
    {
        CommitPendingInspectorName();
        foreach (var vm in EditingTreeNodes())
            CommitInlineRename(vm, vm.EditingText);
    }

    // A press that leaves the focus where it is (blank tree space, a label) would leave a rename open. When the press
    // does take the focus off the box, its focus-loss commit has run by the time this post does.
    private void OnWindowPointerPressedCommitTreeRename(object? sender, PointerPressedEventArgs e)
    {
        var editing = EditingTreeNodes();
        if (editing.Count == 0) return;
        if (e.Source is Avalonia.Visual source && source.GetSelfAndVisualAncestors().OfType<TextBox>().Any(box => box.DataContext is TreeNodeVm { IsEditing: true })) return;
        // Posted, and limited to what was open now: a double-click's second press begins a new rename that this must not end.
        Dispatcher.UIThread.Post(() =>
        {
            foreach (var vm in editing)
                if (vm.IsEditing) CommitInlineRename(vm, vm.EditingText);
        });
    }

    internal IReadOnlyList<TreeNodeVm> GetTreeRoots() => _treeRoots;

    // ── Reveal Texture in File Manager ──────────────────────────────────────────────

    private void ViewTextureInExplorer(AnimationFrameSave frame)
    {
        if (string.IsNullOrEmpty(frame.TextureName))
        {
            ShowProblem("This frame has no texture path set.");
            return;
        }

        string? achxDir = null;
        if (!string.IsNullOrEmpty(_projectManager.FileName))
            achxDir = (Path.GetDirectoryName(_projectManager.FileName) ?? string.Empty);

        var absPath = achxDir is not null
            ? Path.GetFullPath(Path.Combine(achxDir, frame.TextureName))
            : frame.TextureName;

        if (!File.Exists(absPath))
        {
            ShowProblem($"⚠ Texture file not found: {absPath}");
            return;
        }

        var error = Services.ShellExplorer.RevealFile(absPath);
        if (error is not null)
            ShowProblem($"⚠ {error}");
    }
}

