using AnimationEditor.App.Services;
using AnimationEditor.Core.Logging;
using AnimationEditor.App.Theming;
using AnimationEditor.Core;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.Input;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Sequences;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.App.Controls;

/// <summary>
/// Animated sprite preview panel. Plays the selected AnimationChain at runtime speed
/// (one frame = FrameLength seconds). When a single frame is selected, shows that
/// frame statically with optional onion-skin overlay.
/// </summary>
public partial class PreviewControl : Control, IZoomTarget, IPanScrollTarget, IWheelInputTarget
{
    // -- Animation state -------------------------------------------------------
    private readonly DispatcherTimer _timer;
    private readonly AnimationEditor.Core.CommandsAndState.PlaybackController _playback = new();

    // -- Group (multi-chain) preview playback (#576) ---------------------------
    // One independent PlaybackController per selected chain, keyed by chain identity. Synced
    // (added/removed) only when ISelectedState.SelectedChains membership changes — never
    // recreated on unrelated selection changes (e.g. selecting a shape) — so drift and paused
    // positions survive everything except the group itself changing.
    private readonly Dictionary<AnimationChainSave, PlaybackController> _groupPlayback = new();

    // Measures real wall-clock time between timer ticks so playback advances by true
    // elapsed time, not the timer's nominal interval (a DispatcherTimer fires later than
    // its Interval, which otherwise makes the animation run slow — see #526).
    // Not readonly: tests swap in a controllable clock via SetPlaybackClock for determinism.
    private AnimationEditor.Core.CommandsAndState.TickClock _clock =
        new(System.Diagnostics.Stopwatch.GetTimestamp, System.Diagnostics.Stopwatch.Frequency);

    // A stall (window drag, GC pause) shouldn't fast-forward playback by the whole frozen
    // span; cap a single tick's advance so one bad frame doesn't jump the animation.
    private const double MaxTickSeconds = 0.25;

    // -- Camera ----------------------------------------------------------------
    private float _zoom = 1f;
    private float _panX, _panY;

    // -- Smooth (animated) wheel zoom (#451 / #802) --------------------------------
    // ZoomAnimator owns target/pivot/timer; this control supplies ApplyZoomTowardPivot and a
    // settle-tick snap onto the exact target scalar.
    private readonly ZoomAnimator _zoomAnimator;
    private readonly PanZoomWheelInput _wheelInput;

    // -- Render diagnostics (#514) ---------------------------------------------
    // When enabled, overlays the rolling-average Skia render time (ms/frame + fps) top-left.
    // Measures the compositor-thread render — where the cost actually lands (the UI-thread
    // Render() only builds the snapshot). Toggled at runtime via DiagnosticsEnabled; MainWindow
    // wires F3 and the Help menu item to flip this in lock-step with the wireframe panel.
    private readonly DiagnosticsOverlayHost _diagnostics;

    /// <summary>
    /// Shows/hides the draw-time diagnostics overlay. Toggled at runtime from MainWindow
    /// (F3 and the Help ▸ Show Render Diagnostics menu item).
    /// </summary>
    public bool DiagnosticsEnabled
    {
        get => _diagnostics.Enabled;
        set => _diagnostics.Enabled = value;
    }

    // -- Settings --------------------------------------------------------------
    private bool _showOnionSkin;
    private bool _showShapes = true;
    private bool _showOrigin;
    private bool _showUserGuides = true;
    private bool _showBoundingBox = true;
    // -- Pan drag --------------------------------------------------------------
    private bool  _isPanning;
    private Point _lastMousePt;

    // -- Rulers / guides -------------------------------------------------------
    private const float RulerSize = 20f;
    private const float PanPadding = 0f;

    // Set by OnPointerPressed when a right-click removes a guide; consumed by
    // OnPointerReleased to suppress the reveal-in-explorer ContextMenu for that same click.
    private bool _suppressContextMenuOnRelease;

    // Neutral canvas/ruler colors for the active theme variant. Refreshed from
    // ActualThemeVariant on every render and whenever the variant changes.
    private CanvasPalette _palette = CanvasPalette.Dark;

    private uint? _canvasBackgroundOverride;

    /// <summary>
    /// Optional user-chosen canvas background as a packed <c>0xAARRGGBB</c> value; <c>null</c>
    /// follows the theme. Setting it re-resolves the palette and repaints. Chrome (rulers, guides)
    /// stays theme-driven.
    /// </summary>
    public uint? CanvasBackgroundOverride
    {
        get => _canvasBackgroundOverride;
        set
        {
            if (_canvasBackgroundOverride == value) return;
            _canvasBackgroundOverride = value;
            UpdatePalette();
            InvalidateVisual();
        }
    }

    private uint? _guideLineOverride;

    /// <summary>
    /// Optional user-chosen guide-line color as a packed <c>0xAARRGGBB</c> value; <c>null</c>
    /// follows the theme. Setting it re-resolves the palette and repaints.
    /// </summary>
    public uint? GuideLineOverride
    {
        get => _guideLineOverride;
        set
        {
            if (_guideLineOverride == value) return;
            _guideLineOverride = value;
            UpdatePalette();
            InvalidateVisual();
        }
    }
    private readonly List<float> _hGuides = new(); // world-Y values (positive = down on screen)
    private readonly List<float> _vGuides = new(); // world-X values (positive = right on screen)
    private int  _draggedGuideIdx = -1;
    private bool _draggingHGuide;                  // true = horizontal guide
    private bool  _guideDragIsNew;                 // the dragged guide was created by this press
    private float _guideDragStart;                 // its world coordinate when the drag began
    private float _guidePressWorld;                // the pointer's world coordinate at the press
    private float _guideGrab;                      // pointer minus guide; 0 for a new guide, which follows the pointer

    // -- Shape drag -----------------------------------------------------------
    private object?    _draggingShape;   // AARectSave or CircleSave
    private float      _shapeDragStartX;
    private float      _shapeDragStartY;
    private Point      _shapeDragAnchor;
    private HandleKind _shapeResizeHandle  = HandleKind.None;
    private float      _shapeDragStartScaleX;  // rect ScaleX or circle Radius at drag start
    private float      _shapeDragStartScaleY;  // rect ScaleY at drag start (0 for circle)
    // The other multi-selected shapes that move with _draggingShape (#1324); null for a single-shape drag.
    private (ShapeSave Shape, float StartX, float StartY)[]? _shapeDragCompanions;
    // Screen pixels the pointer must travel from the press before a shape press counts as a drag
    // rather than a click. Latched in _shapeDragTraveled, so dragging back to the start stays a drag.
    private const double ShapeClickSlopPx = 4;
    private bool _shapeDragTraveled;

    // -- Polygon vertex drag ----------------------------------------------------
    // The selected polygon's vertices and edge midpoints are handles: dragging a vertex moves it,
    // pressing an edge midpoint inserts a vertex there and drags it, and hovering a vertex then
    // pressing Delete removes it (TryDeleteHoveredVertex). The points change live during the drag;
    // release records one undo entry.
    private PolygonSave?       _draggingVertexPolygon;
    private int                _draggingVertexIndex = -1;
    private List<Vector2Save>? _vertexDragPointsBefore;
    private PolygonVertexEdit  _vertexDragEdit;
    private float              _vertexDragStartX, _vertexDragStartY;
    private (float X, float Y) _vertexPressWorld;  // the pointer's world point at the press
    private (float X, float Y) _vertexGrab;        // pointer minus vertex; an inserted vertex sits on the pointer
    private const float        VertexHandleRadius = 5f;
    private int                _hoverVertexIndex = -1;
    private int                _inspectorVertexIndex = -1;
    private RevealHost?        _vertexReveal;

    // -- Frame (sprite position) drag -------------------------------------------
    // Repositions AnimationFrameSave.RelativeX/Y by dragging the rendered sprite. Only
    // active when exactly one frame is selected (SelectedFrame set, SelectedFrames.Count
    // <= 1) and the pointer-down lands on that frame's rendered sprite footprint — checked
    // last in OnPointerPressed's fallback chain, after guides and shapes, so it never
    // steals a click meant for shape selection/drag.
    private AnimationFrameSave? _draggingFrame;
    private float _frameDragStartX;
    private float _frameDragStartY;
    private Point _frameDragAnchor;

    // -- Bulk sprite drag --------------------------------------------------------
    // Same gesture as the single-frame drag above, for any grab that moves more than one frame:
    // whole animations (#912), multi-selected frames (#917), or a mix of both. What moves is
    // decided per selected item by ResolveSpriteDragScope; locked items are skipped. Each frame
    // keeps its own starting RelativeX/Y and one MoveFrameOffsetBulkCommand is recorded. Mutually
    // exclusive with _draggingFrame; reuses _frameDragAnchor for the shared world-space delta math.
    private AnimationFrameSave[]? _draggingChainFrames;
    private float[]? _chainFrameStartX;
    private float[]? _chainFrameStartY;
    // Whole-animation grabs also carry the animations' shapes (#1583); frame-level grabs never do.
    private (ShapeSave Shape, AnimationFrameSave Frame)[]? _chainShapes;
    private float[]? _chainShapeStartX;
    private float[]? _chainShapeStartY;

    // -- Public properties -----------------------------------------------------

    /// <summary>The selected polygon's vertex being dragged, else the one under the pointer, else -1.</summary>
    public int ActiveVertexIndex => _draggingVertexIndex >= 0 ? _draggingVertexIndex : _hoverVertexIndex;

    /// <summary>Fires when <see cref="ActiveVertexIndex"/> changes, so the inspector can highlight that vertex's row.</summary>
    public event Action<int>? ActiveVertexChanged;

    private int _lastNotifiedVertex = -1;

    private void NotifyActiveVertex()
    {
        int vertex = ActiveVertexIndex;
        if (vertex == _lastNotifiedVertex) return;
        _lastNotifiedVertex = vertex;
        ActiveVertexChanged?.Invoke(vertex);
    }

    /// <summary>
    /// Index of the selected polygon's vertex whose inspector row has focus, or -1. It is drawn
    /// highlighted unless the pointer is over (or dragging) a different vertex. Changing it to a
    /// vertex plays the same shrink-to-rest reveal as a wireframe frame selection.
    /// </summary>
    public int InspectorVertexIndex
    {
        get => _inspectorVertexIndex;
        set
        {
            if (_inspectorVertexIndex == value) return;
            _inspectorVertexIndex = value;
            if (value >= 0)
                (_vertexReveal ??= new RevealHost(InvalidateVisual)).Restart();
            else
                _vertexReveal?.Settle();
            InvalidateVisual();
        }
    }

    /// <summary>Test-only: finishes the inspector-focus vertex reveal synchronously.</summary>
    internal void SettleVertexReveal() => _vertexReveal?.Settle();

    public bool ShowOnionSkin
    {
        get => _showOnionSkin;
        set { _showOnionSkin = value; InvalidateVisual(); }
    }

    /// <summary>
    /// Whether collision shapes are drawn and editable in the preview. View-only (never saved). While off, every
    /// shape gesture is inert (hit-test, handles, vertices, drag). Selecting a shape turns it back on.
    /// </summary>
    public bool ShowShapes
    {
        get => _showShapes;
        set
        {
            if (_showShapes == value) return;
            _showShapes = value;
            // A hidden shape must not stay selected (its inspector fields would still edit it): fall back to its frame.
            if (!value && _selectedState?.SelectedShape is { } selected && FindOwningFrame(selected) is { } owner)
                _selectedState.SelectedFrame = owner;
            InvalidateVisual();
            ShowShapesChanged?.Invoke();
        }
    }

    /// <summary>Raised when <see cref="ShowShapes"/> changes, so the toolbar toggle can follow.</summary>
    public event Action? ShowShapesChanged;

    /// <summary>Toggles the origin crosshair overlay — unrelated to user-placed guides, see <see cref="ShowUserGuides"/>.</summary>
    public bool ShowOrigin
    {
        get => _showOrigin;
        set { _showOrigin = value; InvalidateVisual(); }
    }

    /// <summary>
    /// Toggles visibility of user-placed ruler guides. Placing a new guide while this is
    /// <c>false</c> sets it back to <c>true</c> (matches Photoshop) so guides never pile up
    /// unseen. Does not affect guide hit-testing: a hidden guide cannot be dragged or
    /// right-click-removed, since there's nothing on screen to target.
    /// </summary>
    public bool ShowUserGuides
    {
        get => _showUserGuides;
        set { _showUserGuides = value; InvalidateVisual(); }
    }

    /// <summary>Toggles the 1-px outline drawn around the rendered sprite. When <c>false</c>,
    /// only the sprite itself is drawn — no outline around it or the onion-skin frame.</summary>
    public bool ShowBoundingBox
    {
        get => _showBoundingBox;
        set { _showBoundingBox = value; InvalidateVisual(); }
    }

    private IReadOnlyList<SequenceSprite>? _composite;

    /// <summary>
    /// Sprites to draw back to front in place of the achx selection: a sequence tab's composited preview. Each draws
    /// from its own texture at its frame offsets, with its frame's own flip and its chain's shapes. Null (the default) shows the
    /// selection. A control used this way should be given an <see cref="ISelectedState"/> of its own that nothing
    /// selects in, so its shape and sprite gestures have nothing to edit.
    /// </summary>
    public IReadOnlyList<SequenceSprite>? Composite
    {
        get => _composite;
        set
        {
            _composite = value;
            InvalidateVisual();
            RaiseViewChanged();
        }
    }

    /// <summary>
    /// Fires on every pointer-move frame during a frame-offset drag (see <see cref="HitTestFrameSprite"/>) —
    /// no save, just a live refresh — mirroring <see cref="AnimationEditor.App.Controls.WireframeControl.FrameLiveUpdated"/>
    /// so the property panel tracks the drag instead of only updating on release.
    /// </summary>
    public event Action<AnimationFrameSave>? FrameLiveUpdated;

    /// <summary>Fires whenever a guide is added, removed, or bulk-replaced via <see cref="SetGuides"/>.</summary>
    public event Action? GuidesChanged;

    /// <summary>The canvas background as it is drawn now (theme or user override), packed <c>0xAARRGGBB</c>.</summary>
    public uint CanvasBackgroundArgb => (uint)_palette.Background;

    public double SpeedMultiplier
    {
        get => _playback.SpeedMultiplier;
        set
        {
            _playback.SpeedMultiplier = value;
            foreach (var c in _groupPlayback.Values) c.SpeedMultiplier = value;
        }
    }

    /// <summary>
    /// Whether the preview loops back to the start when a chain finishes, or freezes/pauses on
    /// the last frame instead. Applies to the singular preview and every active group track.
    /// </summary>
    public bool Loop
    {
        get => _playback.Loop;
        set
        {
            _playback.Loop = value;
            foreach (var c in _groupPlayback.Values) c.Loop = value;
        }
    }

    public void Play()
    {
        _playback.Play();
        foreach (var c in _groupPlayback.Values) c.Play();
    }

    public void Pause()
    {
        _playback.Pause();
        foreach (var c in _groupPlayback.Values) c.Pause();
    }

    public void StopPlayback()
    {
        _playback.Reset();
        foreach (var c in _groupPlayback.Values) c.Reset();
        InvalidateVisual();
    }

    // -- Group (multi-chain) preview playback (#576) ---------------------------

    /// <summary>True when 2+ whole AnimationChains are selected — the preview composites every
    /// selected chain (see <see cref="GroupTracks"/>) instead of showing the single SelectedChain.</summary>
    public bool IsGroupPreviewActive => _groupPlayback.Count >= 2;

    /// <summary>
    /// The active group's chains and their independent PlaybackControllers, back-to-front in
    /// selection (click) order — see <see cref="ISelectedState.SelectedNodes"/>. Empty when
    /// <see cref="IsGroupPreviewActive"/> is false.
    /// </summary>
    public IReadOnlyList<(AnimationChainSave Chain, PlaybackController Playback)> GroupTracks
    {
        get
        {
            if (_groupPlayback.Count == 0) return Array.Empty<(AnimationChainSave, PlaybackController)>();
            var chains = _selectedState!.PreviewChains;
            var result = new List<(AnimationChainSave, PlaybackController)>(chains.Count);
            foreach (var chain in chains)
                if (_groupPlayback.TryGetValue(chain, out var controller))
                    result.Add((chain, controller));
            return result;
        }
    }

    /// <summary>
    /// Fired when the set of group tracks changes (entering/leaving group mode, or a chain being
    /// added to/removed from the group) — a structural change the host must rebuild its per-track
    /// timeline rows for. Not fired for playback ticks; see <see cref="GroupPlaybackTicked"/>.
    /// </summary>
    public event Action? GroupTracksChanged;

    /// <summary>
    /// Fired after every group-mode timer tick and after <see cref="ScrubGroupTrack"/>, so the host
    /// can refresh each track's playhead position without rebuilding the track list.
    /// </summary>
    public event Action? GroupPlaybackTicked;

    /// <summary>
    /// Scrubs <paramref name="chain"/>'s own track to (<paramref name="frameIndex"/>,
    /// <paramref name="fraction"/>) while pausing every group track in place (#576 scope item 6).
    /// Unlike <see cref="ScrubToFrame"/>, this never touches <see cref="ISelectedState.SelectedChain"/>
    /// or <see cref="ISelectedState.SelectedFrame"/> — the singular selection stays exactly as it
    /// was before the group was formed.
    /// </summary>
    public void ScrubGroupTrack(AnimationChainSave chain, int frameIndex, double fraction)
    {
        // Scrubbing pins only the scrubbed track; every other track keeps doing what it was doing.
        if (_groupPlayback.TryGetValue(chain, out var controller))
        {
            controller.Pause();
            controller.SeekToFrame(frameIndex, fraction);
            PinTrackSelection(chain);
        }
        InvalidateVisual();
        GroupPlaybackTicked?.Invoke();
    }

    /// <summary>True while <paramref name="chain"/>'s group track is playing (not pinned to a frame).</summary>
    public bool IsTrackPlaying(AnimationChainSave chain) =>
        _groupPlayback.TryGetValue(chain, out var c) && c.IsPlaying && GroupPinnedFrame(chain) is null;

    /// <summary>
    /// The per-track play/pause button: a playing track pins at its current frame, a pinned track
    /// resumes from where it stopped. Other tracks are untouched.
    /// </summary>
    public void ToggleTrackPlayPause(AnimationChainSave chain)
    {
        if (!_groupPlayback.TryGetValue(chain, out var controller)) return;
        if (IsTrackPlaying(chain))
        {
            controller.Pause();
            PinTrackSelection(chain);
        }
        else
        {
            UnpinTrackSelection(chain);
            controller.Play();
        }
        InvalidateVisual();
        GroupPlaybackTicked?.Invoke();
    }

    /// <summary>
    /// Swaps <paramref name="chain"/>'s selection entry for the frame its track is showing,
    /// keeping a frame or shape already selected there; the other tracks' entries are left as
    /// they are. The <c>SelectedNodes</c> setter ignores an identical list, so scrubbing inside a
    /// frame changes nothing.
    /// </summary>
    private void PinTrackSelection(AnimationChainSave chain)
    {
        if (chain.Frames.Count == 0 || !_groupPlayback.TryGetValue(chain, out var controller)) return;
        var current = chain.Frames[Math.Clamp(controller.CurrentFrameIndex, 0, chain.Frames.Count - 1)];

        var next = new List<object>();
        bool placed = false;
        foreach (var node in _selectedState!.SelectedNodes)
        {
            var owned = FrameOfBagNode(chain, node);
            if (!ReferenceEquals(node, chain) && owned is null) { next.Add(node); continue; }
            if (owned is not null && ReferenceEquals(owned, current)) { next.Add(node); placed = true; continue; }
            if (!placed) { next.Add(current); placed = true; }
        }
        if (!placed) next.Add(current);
        _selectedState!.SelectedNodes = next;
    }

    /// <summary>Swaps <paramref name="chain"/>'s frame/shape entries for the chain itself (a playing track).</summary>
    private void UnpinTrackSelection(AnimationChainSave chain)
    {
        var next = new List<object>();
        bool placed = false;
        foreach (var node in _selectedState!.SelectedNodes)
        {
            if (!ReferenceEquals(node, chain) && FrameOfBagNode(chain, node) is null) { next.Add(node); continue; }
            if (!placed) { next.Add(chain); placed = true; }
        }
        if (!placed) next.Add(chain);
        _selectedState!.SelectedNodes = next;
    }

    // Tracks the selection paused; when their frame leaves the selection they play again.
    private readonly HashSet<AnimationChainSave> _pinnedBySelection = new();

    /// <summary>
    /// Adds/removes per-chain PlaybackControllers to match <see cref="ISelectedState.SelectedChains"/>.
    /// A no-op (no event fired) when the group's membership hasn't actually changed, so unrelated
    /// selection changes (e.g. selecting a shape while a group is active) never disturb playback.
    /// </summary>
    private void SyncGroupPlayback()
    {
        var chains = _selectedState!.PreviewChains;
        if (chains.Count < 2)
        {
            bool hadAny = _groupPlayback.Count > 0;
            _groupPlayback.Clear();
            _pinnedBySelection.Clear();
            if (hadAny) GroupTracksChanged?.Invoke();
            return;
        }

        var (toAdd, toRemove) = AnimationEditor.Core.CommandsAndState.GroupPlaybackSync.ComputeDiff(
            _groupPlayback.Keys, chains);
        foreach (var chain in toRemove) { _groupPlayback.Remove(chain); _pinnedBySelection.Remove(chain); }
        foreach (var chain in toAdd)
        {
            // Loop is deliberately not seeded from _playback here -- PlaybackController.Loop
            // proxies the chain assigned via SetChain below, so each group track independently
            // reflects its own chain's persisted Loop value instead of inheriting the primary
            // track's.
            var controller = new PlaybackController { SpeedMultiplier = _playback.SpeedMultiplier };
            controller.SetChain(chain, DocumentUnit);
            _groupPlayback[chain] = controller;
        }

        PinGroupTracksToSelectedFrames();

        if (toAdd.Count > 0 || toRemove.Count > 0)
            GroupTracksChanged?.Invoke();
    }

    /// <summary>
    /// The selected frame that pins <paramref name="chain"/>'s group track (the first selected
    /// frame it owns), or null when the chain is selected whole and so keeps playing.
    /// </summary>
    private AnimationFrameSave? GroupPinnedFrame(AnimationChainSave chain)
    {
        foreach (var node in _selectedState!.SelectedNodes)
            if (FrameOfBagNode(chain, node) is { } frame)
                return frame;
        return null;
    }

    /// <summary>
    /// The frame of <paramref name="chain"/> a selected node pins: the frame itself, or the
    /// frame owning a selected shape (a shape selected inside the group stands in for its frame).
    /// </summary>
    private static AnimationFrameSave? FrameOfBagNode(AnimationChainSave chain, object node) => node switch
    {
        AnimationFrameSave f => chain.Frames.Contains(f) ? f : null,
        ShapeSave s => chain.Frames.FirstOrDefault(f => f.ShapesSave?.Shapes.Contains(s) == true),
        _ => null,
    };

    /// <summary>
    /// Selects <paramref name="shape"/> inside the active group without losing the other tracks'
    /// frames: it replaces its parent frame (and any shape already selected in that frame) in
    /// the selection, in place.
    /// </summary>
    private void SelectShapeInGroup(object shape)
    {
        var owner = FindOwningFrame(shape);
        var bag = new List<object>();
        bool placed = false;
        foreach (var node in _selectedState!.SelectedNodes)
        {
            bool sameFrame = ReferenceEquals(node, owner)
                || (node is ShapeSave s && owner?.ShapesSave?.Shapes.Contains(s) == true);
            if (sameFrame)
            {
                if (!placed) { bag.Add(shape); placed = true; }
                continue;
            }
            // One shape at a time: a shape selected in another frame falls back to its frame.
            object replacement = node is ShapeSave other && FindOwningFrame(other) is { } otherFrame ? otherFrame : node;
            if (!bag.Contains(replacement)) bag.Add(replacement);
        }
        if (!placed) bag.Add(shape);
        _selectedState!.SelectedNodes = bag;
        _selectedState!.SelectShape(shape);
    }

    /// <summary>
    /// Ctrl/Cmd+click: adds <paramref name="shape"/> to the shape selection or removes it. The first
    /// selected shape stays the primary (<see cref="ISelectedState.SelectedShape"/>) until deselected;
    /// the tree follows through <see cref="ISelectedState.SelectedNodes"/>.
    /// </summary>
    private void ToggleShapeSelection(object shape)
    {
        var result = ShapeSelectionToggle.Toggle(_selectedState!.SelectedShapes, shape);
        _selectedState.SelectedNodes = result.Count > 1 ? result : new List<object>();
        _selectedState.SelectShape(result.Count > 0 ? result[0] : null);
        InvalidateVisual();
    }

    /// <summary>Selects a clicked shape: in place within a group, otherwise as the sole selection.</summary>
    private void SelectShapeFromClick(object shape)
    {
        if (IsGroupPreviewActive)
        {
            SelectShapeInGroup(shape);
            return;
        }
        _selectedState!.SelectedNodes = new List<object>();
        _selectedState!.SelectShape(shape);
    }

    /// <summary>
    /// Parks each track whose frame is selected on that frame and pauses it. Skips the seek when
    /// the track is already on the frame so a scrub's sub-frame position survives the selection
    /// change it triggered.
    /// </summary>
    private void PinGroupTracksToSelectedFrames()
    {
        foreach (var (chain, controller) in _groupPlayback)
        {
            if (GroupPinnedFrame(chain) is not { } pinned)
            {
                if (_pinnedBySelection.Remove(chain)) controller.Play(); // its frame left the selection
                continue;
            }
            int idx = chain.Frames.IndexOf(pinned);
            if (controller.CurrentFrameIndex != idx) controller.SeekToFrame(idx);
            controller.Pause();
            _pinnedBySelection.Add(chain);
        }
    }


    /// <summary>
    /// Builds the back-to-front layer list for the active group (#576 scope items 2–4): each
    /// selected chain's current frame at its own RelativeX/Y offset. Warms the texture cache for
    /// every layer, mirroring the single-selection render path.
    /// </summary>
    private PreviewLayer[] BuildGroupLayers()
    {
        var chains = _selectedState!.PreviewChains;
        var layers = new List<PreviewLayer>(chains.Count);
        foreach (var chain in chains)
        {
            if (!_groupPlayback.ContainsKey(chain)) continue;
            if (GetCurrentPlaybackFrame(chain) is not { } frame) continue;
            string? texPath = _thumbnailService!.ResolveTexturePath(frame);
            _thumbnailService.GetImage(texPath);
            var sample = DrawnSample(chain, frame);
            layers.Add(new PreviewLayer(frame, texPath, sample.OffsetX, sample.OffsetY, sample.Color, sample.ScaleX, sample.ScaleY));
        }
        return layers.ToArray();
    }

    private PreviewLayer[] BuildCompositeLayers(IReadOnlyList<SequenceSprite> sprites)
    {
        var layers = new PreviewLayer[sprites.Count];
        for (int i = 0; i < sprites.Count; i++)
        {
            var sprite = sprites[i];
            string? texPath = CacheKey(sprite.TexturePath);
            _thumbnailService!.GetImage(texPath);
            var sample = sprite.Sample();
            layers[i] = new PreviewLayer(sprite.Frame, texPath, sample.OffsetX, sample.OffsetY, sample.Color, sample.ScaleX, sample.ScaleY);
        }
        return layers;
    }

    // The image and bitmap caches are keyed with forward slashes (see ThumbnailService.GetImage).
    private static string? CacheKey(string? path) => path?.Replace('\\', '/');

    private PreviewShapeInfo[] BuildCompositeShapes(IReadOnlyList<SequenceSprite> sprites)
    {
        if (!_showShapes) return Array.Empty<PreviewShapeInfo>();
        return sprites
            .SelectMany(sprite => BuildShapeInfos(sprite.Frame, pinned: false, sprite.ElapsedInFrame, sprite.Unit, sprite.Chain))
            .ToArray();
    }

    /// <summary>
    /// The offset and color <paramref name="frame"/> is drawn with when its chain shows it, glided by the stored
    /// curves (#1478). A pinned frame the playhead isn't on shows its value at the start of the frame.
    /// </summary>
    private KeyframeSample DrawnSample(AnimationChainSave chain, AnimationFrameSave frame)
    {
        int index = chain.Frames.IndexOf(frame);
        return KeyframeSampler.Sample(chain, DocumentUnit, index, DrawnElapsed(chain, index));
    }

    // How far into a shown frame its sprite and shapes are drawn: the playhead's position when it is on that frame, else the start.
    private double DrawnElapsed(AnimationChainSave chain, int frameIndex) =>
        GetPlaybackController(chain) is { } controller && controller.CurrentFrameIndex == frameIndex ? controller.FrameElapsed : 0;

    /// <summary>Offset and size <paramref name="shape"/> is drawn with, gliding by the curves stored on the shapes (#1478); with the default snap curve its own.</summary>
    private static KeyframeShapeValue SampleShape(
        AnimationChainSave? chain, FrameLengthUnit unit, int frameIndex, double elapsedInFrame, ShapeSave shape)
    {
        if (chain is not null && frameIndex >= 0)
            return KeyframeSampler.SampleShape(chain, unit, frameIndex, elapsedInFrame, shape);
        var own = SaveKeyframeShape.Create(shape);
        return new KeyframeShapeValue(own.X, own.Y, own.SizeX, own.SizeY);
    }

    /// <summary>The points <paramref name="polygon"/> is drawn with, gliding by its stored points curve (#1484); with the default snap curve its own.</summary>
    private static IReadOnlyList<System.Numerics.Vector2> SamplePoints(
        AnimationChainSave? chain, FrameLengthUnit unit, int frameIndex, double elapsedInFrame, PolygonSave polygon) =>
        chain is not null && frameIndex >= 0
            ? KeyframeSampler.SampleShapePoints(chain, unit, frameIndex, elapsedInFrame, polygon)
            : SaveKeyframeShape.Create(polygon).Points;

    private (AnimationChainSave? Chain, int Index, double Elapsed) DrawnFrameOf(ShapeSave shape)
    {
        var frame = FindOwningFrame(shape);
        var chain = FindOwningChain(frame);
        int index = chain?.Frames.IndexOf(frame!) ?? -1;
        return (chain, index, chain is null ? 0 : DrawnElapsed(chain, index));
    }

    /// <summary>Offset and size <paramref name="shape"/> is drawn with while its frame is shown, so a press hits what is on screen.</summary>
    private KeyframeShapeValue DrawnShape(ShapeSave shape)
    {
        var (chain, index, elapsed) = DrawnFrameOf(shape);
        return SampleShape(chain, DocumentUnit, index, elapsed, shape);
    }

    /// <summary>Whether the animation is currently playing.</summary>
    public bool IsPlaying => _playback.IsPlaying;

    /// <summary>Fires when play/pause state changes, so a transport button can resync its icon.</summary>
    public event Action<bool>? IsPlayingChanged
    {
        add    => _playback.IsPlayingChanged += value;
        remove => _playback.IsPlayingChanged -= value;
    }

    /// <summary>Toggles between playing (<see cref="ResumePlayback"/>) and paused (<see cref="PausePlayback"/>).</summary>
    public void TogglePlayPause()
    {
        // In a group, Space pauses everything while any track plays, else resumes every track.
        bool playing = IsGroupPreviewActive
            ? _groupPlayback.Keys.Any(IsTrackPlaying)
            : _playback.IsPlaying;
        if (playing) PausePlayback();
        else         ResumePlayback();
    }

    /// <summary>
    /// Resumes playback from the current playhead position, clearing any pinned-frame selection so
    /// the preview animates again. Does not reset to the start (#432: resume-from-playhead).
    /// </summary>
    public void ResumePlayback()
    {
        // Clearing the pinned frame lets OnSelectionChanged keep the playback position (it only
        // re-seeks when the chain changes), so playback continues from where the playhead sits.
        // Skipped in group mode (#576): singular SelectedFrame must stay untouched by group code.
        if (!IsGroupPreviewActive && _selectedState!.SelectedFrame is not null)
            _selectedState!.SelectedFrame = null;
        // A pinned group (frames selected) goes back to its whole chains; each frame's owner is
        // already known, so nothing needs remembering.
        if (IsGroupPreviewActive && _selectedState!.SelectedNodes.Any(n => n is not AnimationChainSave))
            _selectedState!.SelectedNodes = _selectedState!.PreviewChains.Cast<object>().ToList();
        _playback.Play();
        foreach (var c in _groupPlayback.Values) c.Play();
        StartAutoTimer();
        InvalidateVisual();
    }

    /// <summary>
    /// Pauses playback and pins the frame currently showing so the inspector/wireframe reflect it.
    /// Keeps the sub-frame playhead position (does not snap to the frame's start). In group mode
    /// (#576) every group track is paused too, but the singular SelectedChain/SelectedFrame pinning
    /// is skipped — group-preview code never touches the singular selection.
    /// </summary>
    public void PausePlayback()
    {
        _playback.Pause();
        foreach (var c in _groupPlayback.Values) c.Pause();

        if (IsGroupPreviewActive)
        {
            foreach (var chain in _selectedState!.PreviewChains) PinTrackSelection(chain);
        }
        else
        {
            var chain = _selectedState!.SelectedChain;
            if (chain is not null && chain.Frames.Count > 0)
            {
                int idx = Math.Clamp(_playback.CurrentFrameIndex, 0, chain.Frames.Count - 1);
                var frame = chain.Frames[idx];
                if (!ReferenceEquals(_selectedState!.SelectedFrame, frame))
                    _selectedState!.SelectedFrame = frame;
            }
        }
        InvalidateVisual();
    }

    /// <summary>
    /// Scrubs to <paramref name="frameIndex"/> at <paramref name="fraction"/> through that frame:
    /// pauses, seeks playback, and selects that frame so the inspector/wireframe follow. The
    /// selection does not snap the playhead back to the frame start because the seek already set
    /// the sub-frame position (#432). With <paramref name="followShape"/> and exactly one shape selected, the
    /// same-named shape on the new frame is selected too (#1924); a plain frame selection otherwise.
    /// </summary>
    public void ScrubToFrame(int frameIndex, double fraction, bool followShape = true)
    {
        _playback.Pause();
        _playback.SeekToFrame(frameIndex, fraction);
        var chain = _selectedState!.SelectedChain;
        if (chain is not null && frameIndex >= 0 && frameIndex < chain.Frames.Count)
        {
            var frame = chain.Frames[frameIndex];
            if (!ReferenceEquals(_selectedState!.SelectedFrame, frame))
            {
                var selected = _selectedState!.SelectedShapes;
                var follow = followShape && selected.Count == 1 ? ShapeFollowsFrame.Find(selected[0], frame) : null;
                _selectedState!.SelectedFrame = frame;
                if (follow is not null) _selectedState!.SelectShape(follow);
            }
        }
        InvalidateVisual();
    }

    /// <summary>
    /// Direct access to the playback state machine.
    /// Agents and tests can call <see cref="PlaybackController.Advance"/>,
    /// <see cref="PlaybackController.SetChain"/>, etc. without going through the timer.
    /// </summary>
    public PlaybackController Playback => _playback;

    /// <summary>
    /// Stops the internal timer so frame advancement is fully under caller control.
    /// Combine with <see cref="Playback"/>.<see cref="PlaybackController.Advance"/> for
    /// deterministic frame-level tests.
    /// </summary>
    public void PauseAutoPlayback()
    {
        _timer.Stop();
        _playback.Pause();
    }

    /// <summary>Restarts the internal 60 fps timer and resumes playback.</summary>
    public void ResumeAutoPlayback()
    {
        _playback.Play();
        StartAutoTimer();
    }

    /// <summary>
    /// (Re)starts the playback timer, first resetting the tick clock so the span during
    /// which the timer was stopped is not credited as one huge delta on the first tick.
    /// Without this, resuming after <see cref="PauseAutoPlayback"/> (which stops the timer,
    /// letting the clock baseline go stale) fast-forwards the playhead by up to
    /// <see cref="MaxTickSeconds"/> on the next tick — jumping a frame nondeterministically.
    /// </summary>
    private void StartAutoTimer()
    {
        _clock.Reset();
        _timer.Start();
    }

    /// <summary>
    /// Test hook: replaces the wall-clock tick source with a controllable one so playback
    /// advancement is fully deterministic under test (no dependency on real elapsed time).
    /// </summary>
    internal void SetPlaybackClock(TickClock clock) => _clock = clock;

    /// <summary>
    /// Renders the current preview state to an off-screen bitmap of the given size.
    /// Uses the same frame-selection and cache-warming logic as the live render path.
    /// <para>
    /// Call <see cref="PauseAutoPlayback"/> first so the frame index stays stable
    /// while the bitmap is being assembled. Must be called on the UI thread.
    /// Caller is responsible for disposing the returned bitmap.
    /// </para>
    /// </summary>
    public SKBitmap RenderToBitmap(int width, int height)
    {
        var snap = BuildRenderSnapshot(width, height);
        UpdatePalette();
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        RenderSkCore(canvas, snap, _thumbnailService!.ImageCache, _palette);
        return bitmap;
    }

    /// <summary>
    /// Builds the snapshot both the live and off-screen render paths draw from. In group-preview
    /// mode (#576, <see cref="IsGroupPreviewActive"/>) this returns <see cref="RenderSnapshot.GroupLayers"/>
    /// populated and Frame/OnionFrame null; otherwise it mirrors the pre-#576 single-selection logic.
    /// </summary>
    private RenderSnapshot BuildRenderSnapshot(float width, float height)
    {
        float renderScaling = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0);
        if (_composite is not null)
        {
            return new RenderSnapshot(
                null, null, _zoom, _panX, _panY, _showOrigin, _showUserGuides, _showBoundingBox, null, null, width, height,
                _appState!.OffsetMultiplier,
                _hGuides.ToArray(), _vGuides.ToArray(),
                _draggedGuideIdx, _draggingHGuide,
                BuildCompositeShapes(_composite), 0f, 0f, default, default,
                BuildCompositeLayers(_composite), renderScaling);
        }
        if (IsGroupPreviewActive)
        {
            return new RenderSnapshot(
                null, null, _zoom, _panX, _panY, _showOrigin, _showUserGuides, _showBoundingBox, null, null, width, height,
                _appState!.OffsetMultiplier,
                _hGuides.ToArray(), _vGuides.ToArray(),
                _draggedGuideIdx, _draggingHGuide,
                BuildShapeInfos(), 0f, 0f, default, default,
                BuildGroupLayers(), renderScaling);
        }

        var chain         = _selectedState!.SelectedChain;
        var selectedFrame = _selectedState!.SelectedFrame;

        AnimationFrameSave? displayFrame = null;
        AnimationFrameSave? onionFrame   = null;

        if (selectedFrame is not null)
        {
            displayFrame = selectedFrame;
            if (_showOnionSkin && chain is not null && chain.Frames.Count > 1)
            {
                int idx     = chain.Frames.IndexOf(selectedFrame);
                int prevIdx = (idx - 1 + chain.Frames.Count) % chain.Frames.Count;
                if (prevIdx != idx)
                    onionFrame = chain.Frames[prevIdx];
            }
        }
        else if (chain is not null && chain.Frames.Count > 0)
        {
            int idx  = Math.Clamp(_playback.CurrentFrameIndex, 0, chain.Frames.Count - 1);
            displayFrame = chain.Frames[idx];
        }

        string? texPath   = _thumbnailService!.ResolveTexturePath(displayFrame);
        string? onionPath = _thumbnailService!.ResolveTexturePath(onionFrame);
        // GetImage warms both the image cache (drawn below) and the bitmap cache it decodes from.
        _thumbnailService.GetImage(texPath);
        _thumbnailService.GetImage(onionPath);

        var frameSample = ResolveFrameSample(chain, displayFrame, selectedFrame is not null);

        (float a, float b, float c, float d)? flipMatrix = null;
        float flipDx = 0f, flipDy = 0f;
        var activeFlip = _flips.Find(f => ReferenceEquals(f.Change.Frame, displayFrame));
        if (activeFlip is not null)
        {
            float t = Math.Clamp((float)(activeFlip.Elapsed / FlipTransition.DurationSeconds), 0f, 1f);
            flipMatrix = FlipTransition.Matrix(activeFlip.Change.Before, activeFlip.Change.After, t);
            (flipDx, flipDy) = FlipTransition.OffsetDelta(activeFlip.Change.Before, (activeFlip.Change.Frame.RelativeX, activeFlip.Change.Frame.RelativeY), t);
        }

        return new RenderSnapshot(displayFrame, onionFrame, _zoom, _panX, _panY,
                                  _showOrigin, _showUserGuides, _showBoundingBox, texPath, onionPath, width, height,
                                  _appState!.OffsetMultiplier,
                                  _hGuides.ToArray(), _vGuides.ToArray(),
                                  _draggedGuideIdx, _draggingHGuide,
                                  BuildShapeInfos(), frameSample.OffsetX + flipDx, frameSample.OffsetY + flipDy,
                                  frameSample.Color, OnionSample(chain, onionFrame),
                                  Array.Empty<PreviewLayer>(), renderScaling, flipMatrix,
                                  frameSample.ScaleX, frameSample.ScaleY);
    }

    // -- Injected services -----------------------------------------------------

    private ISelectedState? _selectedState;
    private IAppState? _appState;
    private IAppCommands? _appCommands;
    private IApplicationEvents? _events;
    private IProjectManager? _projectManager;

    /// <summary>The unit of the open file's frame lengths (#1829), for everything the preview plays or samples from it.</summary>
    private FrameLengthUnit DocumentUnit => FrameLengthUnit.Of(_projectManager?.AnimationChainListSave);
    private IUndoManager? _undoManager;
    private ThumbnailService? _thumbnailService;
    private IPendingCutState? _pendingCutState;
    private Action<string>? _showError;


    // -- Chain lock (#1032) -----------------------------------------------------
    // A locked chain must be inert to drag gestures: it can be displayed (e.g. as a multi-
    // selected "background reference" alongside an unlocked chain being edited) but must never
    // move. Gated at drag-start (both here and in the Simulate* test hooks) rather than only at
    // commit, so a locked target never starts following the pointer in the first place.

    /// <summary>
    /// Resolves <paramref name="frame"/>'s owning chain. Prefers <see cref="ISelectedState.SelectedChain"/>
    /// when it actually contains the frame (covers callers/tests that never added the chain to
    /// <see cref="IProjectManager.AnimationChainListSave"/>), falling back to a full ACLS search
    /// (covers a multi-frame selection spanning chains other than the one pinned as SelectedChain).
    /// </summary>
    private AnimationChainSave? FindOwningChain(AnimationFrameSave? frame)
    {
        if (frame is null) return null;
        var selectedChain = _selectedState?.SelectedChain;
        if (selectedChain is not null && selectedChain.Frames.Contains(frame))
            return selectedChain;
        return _projectManager?.AnimationChainListSave?.AnimationChains
            .FirstOrDefault(c => c.Frames.Contains(frame));
    }

    private AnimationFrameSave? FindOwningFrame(object? shape)
    {
        if (shape is null) return null;
        var selectedFrame = _selectedState?.SelectedFrame;
        if (selectedFrame?.ShapesSave?.Shapes.Contains(shape) == true) return selectedFrame;

        var chains = _projectManager?.AnimationChainListSave?.AnimationChains;
        if (chains is null) return null;
        foreach (var chain in chains)
            foreach (var frame in chain.Frames)
                if (frame.ShapesSave?.Shapes.Contains(shape) == true)
                    return frame;
        return null;
    }

    private bool IsFrameLocked(AnimationFrameSave? frame) => FindOwningChain(frame)?.IsLocked == true;

    // Hidden shapes are inert exactly like locked ones, so no drag/resize/vertex gesture can edit what isn't drawn.
    private bool IsShapeLocked(object? shape) => !_showShapes || IsFrameLocked(FindOwningFrame(shape));

    // A gesture also takes no press on a value whose keyframe is off: playback ignores that value, so a drag there
    // would edit data nothing reads (#1484, #2167).
    private bool IsGestureLocked(ShapeSave shape, params ShapeKeyframeGroup[] writes) =>
        IsShapeLocked(shape) || !writes.All(group => KeyframeInspectorState.IsEffectivelyKeyframe(
            group, shape, FindOwningChain(FindOwningFrame(shape))));

    private bool IsPolygonVertexLocked(PolygonSave polygon) => IsGestureLocked(polygon, ShapeKeyframeGroup.Points);

    // A value a design token sets (#2255) takes no gesture either; with one axis bound, a drag moves along the other.
    private bool IsShapeMoveLocked(ShapeSave shape) => IsGestureLocked(shape, ShapeKeyframeGroup.Offset)
        || TokenLocks.Offset(shape) is (true, true);

    // A rectangle keeps its opposite edge, so resizing it moves its center too; a circle keeps its center.
    private bool IsShapeResizeLocked(ShapeSave shape) => shape switch
    {
        AARectSave rect => IsGestureLocked(shape, ShapeKeyframeGroup.Size, ShapeKeyframeGroup.Offset) || TokenLocks.RectResize(rect) is (true, true),
        CircleSave circle => IsGestureLocked(shape, ShapeKeyframeGroup.Size) || TokenLocks.Radius(circle),
        _ => IsGestureLocked(shape, ShapeKeyframeGroup.Size),
    };

    private bool IsFrameMoveLocked(AnimationFrameSave frame) => IsFrameLocked(frame)
        || !KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Offset, frame, FindOwningChain(frame))
        || TokenLocks.Offset(frame) is (true, true);

    // The world-space delta with each token-bound axis of owner's offset held still.
    private static (float Dx, float Dy) FreeAxes(object owner, float dx, float dy)
    {
        var (lockX, lockY) = TokenLocks.Offset(owner);
        return (lockX ? 0f : dx, lockY ? 0f : dy);
    }

    // The move cursor for owner: both arrows, or only the axis a token leaves free.
    private static StandardCursorType MoveCursor(object owner) => TokenLocks.Offset(owner) switch
    {
        (true, false) => StandardCursorType.SizeNorthSouth,
        (false, true) => StandardCursorType.SizeWestEast,
        _ => StandardCursorType.SizeAll,
    };

    /// <summary>
    /// Called from MainWindow after DI container wires all services.
    /// Moves subscriptions out of the constructor so services are available.
    /// </summary>
    public void InitializeServices(
        ISelectedState selectedState,
        IAppState appState,
        IAppCommands appCommands,
        IApplicationEvents events,
        IProjectManager projectManager,
        IUndoManager undoManager,
        ThumbnailService thumbnailService,
        IPendingCutState pendingCutState,
        Action<string>? showError = null)
    {
        _selectedState  = selectedState;
        _appState       = appState;
        _appCommands    = appCommands;
        _events         = events;
        _projectManager = projectManager;
        _undoManager    = undoManager;
        _thumbnailService = thumbnailService;
        _pendingCutState  = pendingCutState;
        _showError        = showError;

        _selectedState.SelectionChanged                        += () => Dispatcher.UIThread.InvokeAsync(OnSelectionChanged);
        _pendingCutState.Changed                               += () => Dispatcher.UIThread.InvokeAsync(InvalidateVisual);
        // Content edits change the union extent, hence the scrollbar range — refresh alongside the repaint.
        _events.AnimationChainsChanged                         += () => Dispatcher.UIThread.InvokeAsync(() => { InvalidateVisual(); RaiseViewChanged(); });
        _events.AchxLoaded                                     += _ => Dispatcher.UIThread.InvokeAsync(OnSelectionChanged);
        // Registered synchronously: the repaint the flip triggers must already see the old pose.
        _events.FramesFlipped                                  += OnFramesFlipped;
        _appCommands.RefreshAnimationFrameDisplayRequested     += () => Dispatcher.UIThread.InvokeAsync(() => { InvalidateVisual(); RaiseViewChanged(); });
    }

    // -- Constructor -----------------------------------------------------------

    public PreviewControl()
    {
        ClipToBounds = true;
        Focusable    = true;
        _diagnostics = new DiagnosticsOverlayHost(InvalidateVisual);
        _zoomAnimator = new ZoomAnimator(
            () => _zoom,
            (px, py, factor) => ApplyZoomTowardPivot(px, py, factor),
            z => _zoom = z,
            () => WheelZoomPresets);
        _wheelInput = new PanZoomWheelInput(
            PanBy,
            (px, py, notches) => _zoomAnimator.Wheel(px, py, notches),
            () => PanChanged?.Invoke(_panX, _panY));
        _wheelInput.AttachPinch(this, this);

        // Right-click (when it doesn't hit a guide — see OnPointerPressed) opens this menu
        // with a "Reveal <filename> in File Manager" item for the currently previewed texture.
        var contextMenu = new ContextMenu();
        contextMenu.Opening += OnContextMenuOpening;
        ContextMenu = contextMenu;

        // Repaint when the app theme variant changes so the canvas/ruler colors update.
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();

        // A resize changes the viewport extent, hence the scrollbar range — refresh the host's scrollbars.
        SizeChanged += (_, _) => RaiseViewChanged();

        // Stop the smooth-zoom and diagnostics timers if the control leaves the tree.
        DetachedFromVisualTree += (_, _) => { _zoomAnimator.StopTimer(); _diagnostics.Stop(); };

        // Subscriptions are deferred to InitializeServices (called from MainWindow)

        _playback.FrameIndexChanged += _ => Dispatcher.UIThread.InvokeAsync(InvalidateVisual);
        // While a stored curve glides, repaint every tick so the motion is smooth, not stepped
        // to once-per-frame-switch like the snap path.
        _playback.PlaybackTicked += () =>
        {
            if (KeyframeSampler.IsAnimated(_playback.Chain)) Dispatcher.UIThread.InvokeAsync(InvalidateVisual);
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += OnTimerTick;
        _timer.Start();
    }

    // -- Flip animation --------------------------------------------------------

    // A flip changes the model at once; the preview then plays FlipTransition from the old pose so
    // the user sees which way the sprite turned. Only the frame on screen animates.
    private sealed class ActiveFlip
    {
        public FrameFlipChange Change;
        public double Elapsed;
    }

    private readonly List<ActiveFlip> _flips = new();

    /// <summary>True while a flip animation is playing for the frame on screen.</summary>
    public bool IsFlipAnimating => _flips.Count > 0;

    /// <summary>Seconds the oldest running flip animation has played, or null when none is running. Lets tests report where an animation stood when an assertion failed.</summary>
    internal double? FlipElapsedSeconds => _flips.Count == 0 ? null : _flips[0].Elapsed;

    private void OnFramesFlipped(IReadOnlyList<FrameFlipChange> changes)
    {
        if (IsGroupPreviewActive) return;
        var shown = _selectedState!.SelectedFrame ?? CurrentPlaybackFrame();
        foreach (var change in changes)
        {
            if (!ReferenceEquals(change.Frame, shown)) continue;
            _flips.RemoveAll(f => ReferenceEquals(f.Change.Frame, change.Frame));
            _flips.Add(new ActiveFlip { Change = change });
        }
        if (_flips.Count > 0) InvalidateVisual();
    }

    private AnimationFrameSave? CurrentPlaybackFrame()
    {
        var chain = _selectedState!.SelectedChain;
        if (chain is null || chain.Frames.Count == 0) return null;
        return chain.Frames[Math.Clamp(_playback.CurrentFrameIndex, 0, chain.Frames.Count - 1)];
    }

    /// <summary>Moves every running flip animation forward by <paramref name="seconds"/> and drops the finished ones. Called by the tick timer; tests call it directly.</summary>
    internal void AdvanceFlipAnimation(double seconds)
    {
        if (_flips.Count == 0) return;
        foreach (var flip in _flips) flip.Elapsed += seconds;
        _flips.RemoveAll(f => f.Elapsed >= FlipTransition.DurationSeconds);
        InvalidateVisual();
    }

    // -- Timer -----------------------------------------------------------------

    private void OnTimerTick(object? sender, EventArgs e)
    {
        // Tick every time so the baseline stays current even while paused/pinned; this keeps
        // a resume from crediting the whole paused span as one huge delta.
        double delta = _clock.Tick();
        double clamped = Math.Min(delta, MaxTickSeconds);

        AdvanceFlipAnimation(clamped);

        // Only advance when the whole chain is playing (no specific frame pinned)
        if (_selectedState!.SelectedFrame is null)
            _playback.Advance(clamped);

        // Each group track loops on its own clock (#576 scope item 4) — paused tracks no-op.
        if (_groupPlayback.Count > 0)
        {
            foreach (var c in _groupPlayback.Values) c.Advance(clamped);
            InvalidateVisual();
            GroupPlaybackTicked?.Invoke();
        }
    }

    // -- State reset -----------------------------------------------------------

    private void OnSelectionChanged()
    {
        // Picking a shape (tree, add, paste) means the user wants to see it.
        if (!_showShapes && _selectedState!.SelectedShape is not null) ShowShapes = true;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        SyncGroupPlayback();
        AppLog.Task(LogCategories.SelectionPerf, $"      PreviewControl.SyncGroupPlayback: {sw.ElapsedMilliseconds}ms");

        var chain = _selectedState!.SelectedChain;
        var frame = _selectedState!.SelectedFrame;

        // Only reload (which resets to the start) when the chain itself changes; a frame select or
        // a resume on the same chain must keep the current playhead position.
        if (!ReferenceEquals(chain, _playback.Chain))
            _playback.SetChain(chain, DocumentUnit);

        if (frame is not null && chain is not null)
        {
            // Selecting a frame pauses at its start — but skip the seek when playback is already on
            // that frame, so a scrub/pause that set a sub-frame position does not snap to the start.
            int idx = chain.Frames.IndexOf(frame);
            if (idx >= 0 && _playback.CurrentFrameIndex != idx)
                _playback.SeekToFrame(idx);
            _playback.Pause();
        }
        else if (chain is not null)
        {
            // Selecting a whole animation auto-plays, overriding any prior paused state.
            _playback.Play();
        }

        InvalidateVisual();
        // A new chain/frame changes the union extent → refresh the host's scrollbars.
        RaiseViewChanged();
    }

    /// <summary>
    /// Resolves the offset and color for the display frame from the curves stored in the chain, at the
    /// playhead's position. A pinned frame (tree selection or scrub) glides too when the playhead is on
    /// it, so scrubbing shows what playback would show (#1385); a pinned frame the playhead is not on
    /// shows its value at the start of the frame, which for a keyframe is its own stored value.
    /// </summary>
    private KeyframeSample ResolveFrameSample(
        AnimationChainSave? chain, AnimationFrameSave? displayFrame, bool pinned)
    {
        if (displayFrame is null) return default;
        if (chain is null)
            return new KeyframeSample(displayFrame.RelativeX, displayFrame.RelativeY, ResolveColor(chain, displayFrame), displayFrame.ScaleX, displayFrame.ScaleY);

        int displayIndex = chain.Frames.IndexOf(displayFrame);
        bool playheadOnFrame = _playback.CurrentFrameIndex == displayIndex;
        if (displayIndex < 0)
            return new KeyframeSample(displayFrame.RelativeX, displayFrame.RelativeY, ResolveColor(chain, displayFrame), displayFrame.ScaleX, displayFrame.ScaleY);
        return KeyframeSampler.Sample(chain, DocumentUnit, displayIndex, pinned && !playheadOnFrame ? 0 : _playback.FrameElapsed);
    }

    /// <summary>
    /// The onion frame as the preview shows it when playback reaches it (elapsed 0): a frame whose keyframe is off
    /// gets the offset, scale and color glided from its neighbours, not its stored values.
    /// </summary>
    private KeyframeSample OnionSample(AnimationChainSave? chain, AnimationFrameSave? onionFrame) =>
        chain is not null && onionFrame is not null
            ? KeyframeSampler.Sample(chain, DocumentUnit, chain.Frames.IndexOf(onionFrame), 0)
            : default;

    // -- Public API ------------------------------------------------------------

    /// <summary>
    /// Fired after every zoom change. Payload is the new zoom as a percentage
    /// (e.g. 100f = 100 %).
    /// </summary>
    public event Action<float>? ZoomChanged;

    /// <summary>Fired when the user finishes a pan gesture (pointer released after drag).</summary>
    public event Action<float, float>? PanChanged;

    /// <summary>
    /// Fired whenever the view (pan, zoom, content extent, or viewport size) changes, so the
    /// host can refresh the Preview's scrollbars (#415). Distinct from <see cref="PanChanged"/>,
    /// which only fires on pan-gesture completion for persistence.
    /// </summary>
    public event Action? ViewChanged;

    private void RaiseViewChanged() => ViewChanged?.Invoke();

    /// <summary>
    /// When non-null, mouse-wheel zoom steps through these preset percentages instead
    /// of applying a raw ×1.25/×0.8 multiplier.  Set by <c>MainWindow</c> on startup.
    /// <para>
    /// Standalone controls (no <c>MainWindow</c>) leave this null and retain the legacy
    /// multiplier behaviour, which is still useful in precision-zoom tests.
    /// </para>
    /// </summary>
    public int[]? WheelZoomPresets { get; set; }

    public void SetZoomPercent(int pct)
    {
        CancelZoomAnimation();   // an explicit zoom overrides any in-flight wheel ease
        _zoom = Math.Clamp(pct / 100f, CanvasTransform.MinZoom, CanvasTransform.MaxZoom);
        ClampPan();
        InvalidateVisual();
        ZoomChanged?.Invoke(_zoom * 100f);
        RaiseViewChanged();
    }

    /// <summary>Current zoom factor (1.0 = 100 %).</summary>
    public float Zoom => _zoom;

    /// <summary>Current pan offset (panX, panY).</summary>
    public (float X, float Y) PanOffset => (_panX, _panY);

    /// <summary>
    /// Pans the preview so the entity-space point (<paramref name="entityX"/>,
    /// <paramref name="entityY"/>) appears at the canvas centre.
    /// The current zoom and <see cref="IAppState.OffsetMultiplier"/> are preserved.
    /// </summary>
    public void CenterOnEntityPoint(float entityX, float entityY)
    {
        CancelZoomAnimation();   // an explicit recentre overrides any in-flight wheel ease
        float offMult = _appState!.OffsetMultiplier;
        _panX = -entityX * offMult * _zoom;
        _panY =  entityY * offMult * _zoom;
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>
    /// Pans to where a tree row's object draws (<see cref="PreviewCenterTarget"/>): a frame row to its sprite,
    /// a shape row to the shape. A row outside every chain uses its stored values; other rows do nothing.
    /// </summary>
    public void CenterOnRow(object row)
    {
        var frame = row as AnimationFrameSave ?? FindOwningFrame(row);
        var chain = FindOwningChain(frame);
        var target = frame is null || chain is null
            ? PreviewCenterTarget.ForUnattached(row)
            : PreviewCenterTarget.For(chain, DocumentUnit, chain.Frames.IndexOf(frame), row);
        if (target is { } p)
            CenterOnEntityPoint(p.X, p.Y);
    }

    /// <summary>Test-only: adds a horizontal guide at the given world-Y coordinate.</summary>
    public void AddHGuide(float worldY) { _hGuides.Add(worldY); OnGuideAdded(); }

    /// <summary>Test-only: adds a vertical guide at the given world-X coordinate.</summary>
    public void AddVGuide(float worldX) { _vGuides.Add(worldX); OnGuideAdded(); }

    /// <summary>
    /// Common bookkeeping for every guide-creation path (ruler click, <see cref="AddHGuide"/>/
    /// <see cref="AddVGuide"/>, <see cref="SimulateAddHGuide"/>/<see cref="SimulateAddVGuide"/>):
    /// reveals guides if they were hidden and notifies listeners the guide set changed.
    /// </summary>
    private void OnGuideAdded()
    {
        _showUserGuides = true;
        InvalidateVisual();
        GuidesChanged?.Invoke();
    }

    /// <summary>Test-only: returns the number of user-created horizontal guides.</summary>
    public int HGuideCount => _hGuides.Count;

    /// <summary>Test-only: returns the number of user-created vertical guides.</summary>
    public int VGuideCount => _vGuides.Count;

    /// <summary>
    /// Test-only: simulates a right-click at the given control-space point,
    /// removing any guide within hit distance. Mirrors <see cref="OnPointerPressed"/> so
    /// headless tests can drive the right-click removal code path without synthesising events.
    /// Returns <c>true</c> if a guide was removed — <see cref="OnPointerPressed"/> uses this
    /// to decide whether to suppress the reveal-in-explorer context menu.
    /// </summary>
    public bool SimulateRightClick(float x, float y) => TryRemoveGuideAt(x, y);

    /// <summary>
    /// Test-only: simulates a left-click on the canvas at (<paramref name="px"/>, <paramref name="py"/>)
    /// and selects the topmost collision shape under the cursor, if any.
    /// Mirrors the shape-selection code path in <see cref="OnPointerPressed"/>.
    /// </summary>
    internal void SimulateCanvasClick(float px, float py)
    {
        if (HitTestShape(px, py) is { } shape) SelectShapeFromClick(shape);
    }

    /// <summary>
    /// Test-only: applies a world-space drag delta to the currently selected shape and commits.
    /// Bypasses coordinate conversion, so results are independent of zoom/pan/OffsetMultiplier.
    /// </summary>
    internal void SimulateShapeDrag(float worldDx, float worldDy)
    {
        var shape = _selectedState!.SelectedShape;
        if (shape is not ShapeSave save || IsShapeMoveLocked(save)) return;
        _draggingShape = shape;

        (_shapeDragStartX, _shapeDragStartY) = (save.X, save.Y);
        ApplyShapeDrag(worldDx, worldDy);
        CommitShapeDrag();
    }

    /// <summary>
    /// Test-only: applies new shape dimensions to the currently selected shape and commits a resize.
    /// Bypasses coordinate conversion, so results are independent of zoom/pan/OffsetMultiplier.
    /// For rectangles: <paramref name="newParam1"/> = ScaleX, <paramref name="newParam2"/> = ScaleY.
    /// For circles:    <paramref name="newParam1"/> = Radius,  <paramref name="newParam2"/> is ignored.
    /// </summary>
    internal void SimulateShapeResize(HandleKind handle, float newParam1, float newParam2 = 0f)
    {
        var shape = _selectedState!.SelectedShape;
        if (shape is not ShapeSave save || IsShapeResizeLocked(save)) return;
        _draggingShape = shape;

        _shapeResizeHandle = handle;

        if (_draggingShape is AARectSave r)
        {
            _shapeDragStartX      = r.X;
            _shapeDragStartY      = r.Y;
            _shapeDragStartScaleX = r.ScaleX;
            _shapeDragStartScaleY = r.ScaleY;
            r.ScaleX = newParam1;
            r.ScaleY = newParam2;
        }
        else if (_draggingShape is CircleSave c)
        {
            _shapeDragStartX      = c.X;
            _shapeDragStartY      = c.Y;
            _shapeDragStartScaleX = c.Radius;
            _shapeDragStartScaleY = 0f;
            c.Radius = newParam1;
        }

        CommitShapeResize();
    }

    /// <summary>
    /// Test-only: drags <paramref name="handle"/> of the selected shape by a world-space delta through
    /// the same resize path as a live drag (snapping included), then commits.
    /// </summary>
    internal void SimulateShapeResizeDrag(HandleKind handle, float worldDx, float worldDy)
    {
        var shape = _selectedState!.SelectedShape;
        if (shape is not ShapeSave save || IsShapeResizeLocked(save)) return;
        _draggingShape = shape;
        _shapeResizeHandle = handle;

        if (shape is AARectSave r)
        {
            _shapeDragStartX = r.X; _shapeDragStartY = r.Y;
            _shapeDragStartScaleX = r.ScaleX; _shapeDragStartScaleY = r.ScaleY;
        }
        else if (shape is CircleSave c)
        {
            _shapeDragStartX = c.X; _shapeDragStartY = c.Y;
            _shapeDragStartScaleX = c.Radius; _shapeDragStartScaleY = 0f;
        }
        ApplyShapeResizeWorld(worldDx, worldDy);
        CommitShapeResize();
    }

    /// <summary>
    /// Test-only: applies a world-space drag delta to the currently selected frame's
    /// <see cref="AnimationFrameSave.RelativeX"/>/<see cref="AnimationFrameSave.RelativeY"/> and
    /// commits. Bypasses coordinate conversion, so results are independent of zoom/pan/
    /// OffsetMultiplier. No-op unless exactly one frame is selected, mirroring the gate
    /// <see cref="OnPointerPressed"/> applies before starting a live frame drag.
    /// <paramref name="shiftHeld"/> mirrors the live Shift-axis-lock (#1022) applied in
    /// <see cref="OnPointerMoved"/> via <see cref="AxisLock"/>.
    /// </summary>
    internal void SimulateFrameDrag(float worldDx, float worldDy, bool shiftHeld = false)
    {
        var frame = _selectedState!.SelectedFrame;
        if (frame is null || _selectedState!.SelectedFrames.Count > 1 || IsFrameMoveLocked(frame)) return;

        (worldDx, worldDy) = AxisLock.Apply(worldDx, worldDy, shiftHeld);

        _draggingFrame   = frame;
        _frameDragStartX = frame.RelativeX;
        _frameDragStartY = frame.RelativeY;
        ApplyFrameDrag(worldDx, worldDy);
        CommitFrameDrag();
    }

    /// <summary>
    /// Test-only: applies a world-space drag delta to everything <see cref="ResolveSpriteDragScope"/>
    /// would move for a sprite grab (every unlocked selected animation's frames plus every unlocked
    /// selected frame), each frame keeping its own starting offset, and commits as one undo step.
    /// No-op when the selection is a single frame (see <see cref="SimulateFrameDrag"/>) or nothing
    /// unlocked is selected. Bypasses coordinate conversion and the sprite hit-test, so results are
    /// independent of zoom/pan/OffsetMultiplier. <paramref name="shiftHeld"/> mirrors the live
    /// Shift-axis-lock (#1022) applied in <see cref="OnPointerMoved"/> via <see cref="AxisLock"/>.
    /// </summary>
    internal void SimulateChainDrag(float worldDx, float worldDy, bool shiftHeld = false)
    {
        if (ResolveSpriteDragScope(0, 0, requireHit: false) is not { IsSingleFrame: false } scope) return;

        (worldDx, worldDy) = AxisLock.Apply(worldDx, worldDy, shiftHeld);

        BeginChainDrag(scope);
        ApplyChainDrag(worldDx, worldDy);
        CommitChainDrag();
    }

    /// <summary>Captures the start offsets of everything <paramref name="scope"/> will move.</summary>
    private void BeginChainDrag(SpriteDragScope scope)
    {
        _draggingChainFrames = scope.Frames;
        _chainFrameStartX    = scope.Frames.Select(f => f.RelativeX).ToArray();
        _chainFrameStartY    = scope.Frames.Select(f => f.RelativeY).ToArray();
        _chainShapes         = scope.Shapes;
        _chainShapeStartX    = scope.Shapes.Select(s => s.Shape.X).ToArray();
        _chainShapeStartY    = scope.Shapes.Select(s => s.Shape.Y).ToArray();
    }

    private void ApplyFrameDrag(float dx, float dy)
    {
        (dx, dy) = FreeAxes(_draggingFrame!, dx, dy);
        _draggingFrame!.RelativeX = DragTo(_frameDragStartX, dx);
        _draggingFrame.RelativeY = DragTo(_frameDragStartY, dy);
    }

    /// <summary>Places the dragged shape, and the selected shapes that move with it, at its start offset plus the world-space delta.</summary>
    private void ApplyShapeDrag(float dx, float dy)
    {
        var dragged = (ShapeSave)_draggingShape!;
        var (draggedDx, draggedDy) = FreeAxes(dragged, dx, dy);
        dragged.X = DragTo(_shapeDragStartX, draggedDx);
        dragged.Y = DragTo(_shapeDragStartY, draggedDy);
        foreach (var (shape, startX, startY) in _shapeDragCompanions ?? [])
        {
            var (shapeDx, shapeDy) = FreeAxes(shape, dx, dy);
            shape.X = DragTo(startX, shapeDx);
            shape.Y = DragTo(startY, shapeDy);
        }
    }

    /// <summary>Places every dragged frame and shape at its start offset plus the world-space delta.</summary>
    private void ApplyChainDrag(float dx, float dy)
    {
        for (int i = 0; i < _draggingChainFrames!.Length; i++)
        {
            var (frameDx, frameDy) = FreeAxes(_draggingChainFrames[i], dx, dy);
            _draggingChainFrames[i].RelativeX = DragTo(_chainFrameStartX![i], frameDx);
            _draggingChainFrames[i].RelativeY = DragTo(_chainFrameStartY![i], frameDy);
        }
        for (int i = 0; i < _chainShapes!.Length; i++)
        {
            var (shapeDx, shapeDy) = FreeAxes(_chainShapes[i].Shape, dx, dy);
            _chainShapes[i].Shape.X = DragTo(_chainShapeStartX![i], shapeDx);
            _chainShapes[i].Shape.Y = DragTo(_chainShapeStartY![i], shapeDy);
        }
    }

    /// <summary>Puts every dragged frame and shape back at its start offset and ends the drag.</summary>
    private void RestoreChainDrag()
    {
        ApplyChainDrag(0, 0);
        ClearChainDrag();
    }

    private void ClearChainDrag()
    {
        _draggingChainFrames = null;
        _chainFrameStartX    = null;
        _chainFrameStartY    = null;
        _chainShapes         = null;
        _chainShapeStartX    = null;
        _chainShapeStartY    = null;
    }

    /// <summary>Test-only: same drag as <see cref="SimulateChainDrag"/>; kept as a second name for tests of the multi-frame scope.</summary>
    internal void SimulateMultiFrameDrag(float worldDx, float worldDy, bool shiftHeld = false) =>
        SimulateChainDrag(worldDx, worldDy, shiftHeld);


    /// <summary>
    /// Test-only: simulates a wheel-zoom notch at the given
    /// control-space point and runs the resulting smooth-zoom animation to completion
    /// synchronously, so the camera lands on its settled state. Mirrors
    /// <see cref="OnPointerWheelChanged"/>. Use <see cref="SimulateWheelZoomBegin"/> instead to
    /// observe the animation mid-flight.
    /// </summary>
    public void SimulateWheelZoom(double x, double y, bool zoomIn)
    {
        _zoomAnimator.Begin((float)x, (float)y, zoomIn);
        SettleZoomAnimation();
    }

    // -- Smooth (animated) wheel zoom (#451) -----------------------------------

    /// <summary>
    /// Test-only: begins a smooth wheel-zoom toward the <b>control-space</b> pivot WITHOUT settling,
    /// so a test can drive <see cref="StepZoomAnimation"/> tick-by-tick and observe the ease and
    /// retargeting. Mirrors the live <see cref="OnPointerWheelChanged"/> path.
    /// </summary>
    public void SimulateWheelZoomBegin(float vpX, float vpY, bool zoomIn) =>
        _zoomAnimator.Begin(vpX, vpY, zoomIn);

    /// <summary>True while a smooth wheel-zoom (#451) is easing toward its target. The host gates
    /// companion-file persistence on this so only the settled state is saved, not every tick.</summary>
    public bool IsZoomAnimating => _zoomAnimator.IsAnimating;

    /// <summary>Test-only: the zoom factor the in-flight animation is easing toward (1.0 = 100 %).</summary>
    public float TargetZoom => _zoomAnimator.Target;

    /// <summary>
    /// Advances the in-flight smooth zoom by <paramref name="dtSeconds"/>, easing toward the target
    /// via <see cref="ZoomChase"/> and applying each step through the pivot-preserving
    /// <see cref="ApplyZoomTowardPivot"/>. Returns <c>true</c> while still animating, <c>false</c>
    /// once settled (at which point the timer is stopped). The live 60 fps timer calls this; tests
    /// call it directly for deterministic stepping.
    /// </summary>
    public bool StepZoomAnimation(float dtSeconds) => _zoomAnimator.Step(dtSeconds);

    /// <summary>Runs <see cref="StepZoomAnimation"/> to completion synchronously. Used by the
    /// instant <see cref="SimulateWheelZoom"/> overload and any caller that must force settle.</summary>
    public void SettleZoomAnimation() => _zoomAnimator.Settle();

    /// <summary>Stops any in-flight wheel-zoom animation, holding the camera at its current value.
    /// Competing camera actions (pan, combo zoom, centre-on-point) call this so they don't fight the
    /// easing timer.</summary>
    private void CancelZoomAnimation() => _zoomAnimator.Cancel();

    /// <summary>
    /// Applies a zoom <paramref name="factor"/> relative to the current zoom, holding the
    /// control-space pivot (<paramref name="vpX"/>, <paramref name="vpY"/>) fixed. Updates pan/zoom,
    /// clamps, repaints, and fires <see cref="ZoomChanged"/> / <see cref="ViewChanged"/>.
    /// </summary>
    private void ApplyZoomTowardPivot(float vpX, float vpY, float factor)
    {
        float oldZoom = _zoom;

        // Preview pan is relative to the canvas center; convert to the absolute pan
        // (the origin's screen position) that CanvasTransform.ZoomToward operates on,
        // then convert the result back.
        float cx0 = (float)((Bounds.Width  - RulerSize) / 2f + RulerSize);
        float cy0 = (float)((Bounds.Height - RulerSize) / 2f + RulerSize);
        var (absPanX, absPanY, newZoom) = CanvasTransform.ZoomToward(
            vpX, vpY, factor, cx0 + _panX, cy0 + _panY, oldZoom);

        _zoom = newZoom;
        _panX = absPanX - cx0;
        _panY = absPanY - cy0;
        ClampPan();
        InvalidateVisual();
        ZoomChanged?.Invoke(_zoom * 100f);
        RaiseViewChanged();
    }

    public void SetPan(float panX, float panY)
    {
        _panX = panX;
        _panY = panY;
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>
    /// Sets the horizontal pan from a scrollbar value (see <see cref="PanScrollBar"/>) and
    /// repaints. Clamped defensively to the pan band. The scroll→pan inversion is applied here,
    /// not by the caller, so both <see cref="IPanScrollTarget"/> implementations agree.
    /// </summary>
    public void SetPanX(float scrollValue)
    {
        _panX = PanScrollBar.PanFromValue(scrollValue);
        ClampPan();
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>
    /// Sets the vertical pan from a scrollbar value (see <see cref="PanScrollBar"/>) and
    /// repaints. Clamped defensively to the pan band. The scroll→pan inversion is applied here,
    /// not by the caller, so both <see cref="IPanScrollTarget"/> implementations agree.
    /// </summary>
    public void SetPanY(float scrollValue)
    {
        _panY = PanScrollBar.PanFromValue(scrollValue);
        ClampPan();
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>
    /// Keeps the displayed content within reach so it never drifts fully off-screen, while
    /// letting the user scroll across it. The pan band scales with the content's on-screen
    /// extent (content × zoom), so zooming in on content offset from the entity origin never
    /// pins it to one edge (#412). No-op until layout has run (<c>Bounds.Width > 1</c>).
    /// </summary>
    private void ClampPan()
    {
        if (Bounds.Width <= 1) return;

        float viewW = (float)(Bounds.Width  - RulerSize);
        float viewH = (float)(Bounds.Height - RulerSize);

        var (minX, maxX, minY, maxY) = ComputeContentExtentScreenPx();
        (_panX, _panY) = CanvasTransform.ClampPan(
            _panX, _panY, viewW, viewH, minX, maxX, minY, maxY, PanPadding);
    }

    /// <summary>
    /// Bounding box of the chain's content (every frame's sprite footprint + collision shapes)
    /// in screen pixels, relative to the entity origin (world Y up is flipped to screen Y down).
    /// The origin itself is always included, so empty content collapses the band back to the
    /// simple "origin stays on screen" clamp.
    /// <para>
    /// The union of <b>all</b> frames (each at its offset and scale at the frame's start) is used, not
    /// the current playback frame, so the extent — and the scrollbar range and pan clamp derived
    /// from it — stays stable during playback instead of breathing frame-to-frame (#415).
    /// </para>
    /// </summary>
    private (float MinX, float MaxX, float MinY, float MaxY) ComputeContentExtentScreenPx()
    {
        float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
        float om = _appState!.OffsetMultiplier * _zoom;

        void Include(float cx, float cy, float halfW, float halfH)
        {
            minX = Math.Min(minX, cx - halfW); maxX = Math.Max(maxX, cx + halfW);
            minY = Math.Min(minY, cy - halfH); maxY = Math.Max(maxY, cy + halfH);
        }

        void IncludeSprite(AnimationFrameSave frame, float offsetX, float offsetY, FrameScale scale)
        {
            var rect = ComputeSpriteRect(frame, offsetX * om, -offsetY * om, _zoom, scale);
            Include(rect.MidX, rect.MidY, rect.Width / 2f, rect.Height / 2f);
        }

        void IncludeFrame(AnimationFrameSave frame, KeyframeSample start)
        {
            // Sprite footprint at the frame's offset and scale at its start, glided where its keyframe is off. Pixel size scales by
            // zoom only (not OffsetMultiplier). Skip it when the texture isn't cached yet — the offset
            // center alone still keeps the frame reachable.
            string? texPath = _thumbnailService!.ResolveTexturePath(frame);
            if (texPath is not null &&
                _thumbnailService.BitmapCache.TryGetValue(texPath, out var bm) && bm is not null)
                IncludeSprite(frame, start.OffsetX, start.OffsetY, start.Scale);

            if (frame.ShapesSave is null) return;
            foreach (var r in frame.ShapesSave.AARectSaves)
                Include(r.X * om, -r.Y * om, r.ScaleX * om, r.ScaleY * om);
            foreach (var c in frame.ShapesSave.CircleSaves)
                Include(c.X * om, -c.Y * om, c.Radius * om, c.Radius * om);
            foreach (var p in frame.ShapesSave.PolygonSaves)
                foreach (var point in p.Points)
                    Include((p.X + point.X) * om, -(p.Y + point.Y) * om, 0f, 0f);
        }

        if (_composite is not null)
        {
            // Each sprite where it draws now, so the extent follows playback instead of a chain's union of frames.
            foreach (var sprite in _composite)
            {
                var sample = sprite.Sample();
                if (CacheKey(sprite.TexturePath) is { } key &&
                    _thumbnailService!.BitmapCache.TryGetValue(key, out var bitmap) && bitmap is not null)
                    IncludeSprite(sprite.Frame, sample.OffsetX, sample.OffsetY, sample.Scale);
            }
            return (minX, maxX, minY, maxY);
        }

        var chain = _selectedState!.SelectedChain;
        if (chain is not null)
        {
            var starts = KeyframeSampler.FrameStartSamples(chain, DocumentUnit);
            for (int i = 0; i < chain.Frames.Count; i++) IncludeFrame(chain.Frames[i], starts[i]);
        }
        else if (_selectedState!.SelectedFrame is { } frame)
            IncludeFrame(frame, FindOwningChain(frame) is { } owner
                ? DrawnSample(owner, frame)
                : new KeyframeSample(frame.RelativeX, frame.RelativeY, default, frame.ScaleX, frame.ScaleY));

        return (minX, maxX, minY, maxY);
    }

    /// <summary>
    /// Scrollbar (Minimum, Maximum, Value, ViewportSize) for each axis, derived from the
    /// current pan, viewport, and content extent. <c>MainWindow</c> applies these to the
    /// Preview's two <c>ScrollBar</c>s; the value axis is the negation of the pan axis (see
    /// <see cref="PanScrollBar"/>). Returns a degenerate (zero) range before layout has run.
    /// </summary>
    public (ScrollBarRange Horizontal, ScrollBarRange Vertical) GetScrollBarRanges()
    {
        float viewW = (float)(Bounds.Width  - RulerSize);
        float viewH = (float)(Bounds.Height - RulerSize);
        if (viewW <= 0 || viewH <= 0)
            return (new ScrollBarRange(0f, 0f, 0f, 1f), new ScrollBarRange(0f, 0f, 0f, 1f));

        var (minX, maxX, minY, maxY) = ComputeContentExtentScreenPx();
        return (PanScrollBar.FromPan(_panX, viewW, minX, maxX, PanPadding),
                PanScrollBar.FromPan(_panY, viewH, minY, maxY, PanPadding));
    }
    // -- Avalonia rendering ----------------------------------------------------

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w <= 0 || h <= 0) return;

        // Pre-fill the image cache synchronously before handing off to the render thread.
        // GetImage warms both the image cache (drawn by the render op) and the bitmap cache it
        // decodes from — the cached SKImage is what avoids a per-frame full-atlas copy (#514).
        var snap = BuildRenderSnapshot((float)w, (float)h);

        UpdatePalette();
        ctx.Custom(new DrawOp(
            snap, _thumbnailService!.ImageCache, _palette, _diagnostics.ActiveSampler));
    }

    // ActualThemeVariant resolves Default to the concrete platform variant, so a simple
    // "is it Light?" check correctly handles the follow-system case.
    private void UpdatePalette() =>
        _palette = CanvasPalette.Resolve(ActualThemeVariant != ThemeVariant.Light, _canvasBackgroundOverride, _guideLineOverride);

    // -- Guide helpers ---------------------------------------------------------

    private float GetCenterX(float? width  = null) => ((width  ?? (float)Bounds.Width)  - RulerSize) / 2f + RulerSize + _panX;
    private float GetCenterY(float? height = null) => ((height ?? (float)Bounds.Height) - RulerSize) / 2f + RulerSize + _panY;
    private float WorldToScreenY(float wy) => GetCenterY() + wy * _zoom;
    private float WorldToScreenX(float wx) => GetCenterX() + wx * _zoom;
    private float ScreenToWorldY(float sy, float? height = null) => (sy - GetCenterY(height)) / _zoom;
    private float ScreenToWorldX(float sx, float? width  = null) => (sx - GetCenterX(width))  / _zoom;

    // Guides snap to the nearest integer (pixel boundary) in world space.
    private static float SnapToPixel(float world) => MathF.Round(world, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Where a drag puts a coordinate: on a whole pixel, or exactly where it was when the drag does not move it
    /// along this axis (a Shift lock, a drag moved back to its start, or a cancelled one).
    /// </summary>
    private static float DragTo(float start, float delta) => delta == 0f ? start : SnapToPixel(start + delta);

    /// <summary>
    /// <see cref="DragTo"/> for a drag held in world space, so a zoom or scroll during it keeps the item on the pointer.
    /// </summary>
    private static float FollowPointer(float start, float pressWorld, float grab, float pointerWorld)
    {
        // A zoom keeps the world point under the pointer only up to float rounding.
        const float unmoved = 1e-3f;
        return MathF.Abs(pointerWorld - pressWorld) < unmoved ? start : SnapToPixel(pointerWorld - grab);
    }

    // -- Test helpers (internal) ----------------------------------------------

    /// <summary>Horizontal guide world-Y values; exposed for headless tests.</summary>
    internal IReadOnlyList<float> HGuides => _hGuides;

    /// <summary>Vertical guide world-X values; exposed for headless tests.</summary>
    internal IReadOnlyList<float> VGuides => _vGuides;

    /// <summary>Test-only: world-space point under a control-space screen point at the current
    /// camera. Mirrors the pivot math the smooth-zoom animation preserves.</summary>
    internal (float X, float Y) ScreenToWorldForTest(float screenX, float screenY)
        => (ScreenToWorldX(screenX), ScreenToWorldY(screenY));

    /// <summary>
    /// Simulates a ruler-click that creates a horizontal guide at <paramref name="screenY"/>
    /// within a control of height <paramref name="controlHeight"/>. Applies the same
    /// snap-to-pixel logic as the live pointer handler.
    /// </summary>
    internal void SimulateAddHGuide(float screenY, float controlHeight)
    {
        _hGuides.Add(SnapToPixel(ScreenToWorldY(screenY, controlHeight)));
        OnGuideAdded();
    }

    /// <summary>
    /// Simulates a ruler-click that creates a vertical guide at <paramref name="screenX"/>
    /// within a control of width <paramref name="controlWidth"/>. Applies the same
    /// snap-to-pixel logic as the live pointer handler.
    /// </summary>
    internal void SimulateAddVGuide(float screenX, float controlWidth)
    {
        _vGuides.Add(SnapToPixel(ScreenToWorldX(screenX, controlWidth)));
        OnGuideAdded();
    }

    /// <summary>
    /// Simulates dragging horizontal guide at <paramref name="idx"/> to
    /// <paramref name="screenY"/>. Applies snap-to-pixel.
    /// </summary>
    internal void SimulateDragHGuide(int idx, float screenY, float controlHeight)
    {
        _hGuides[idx] = SnapToPixel(ScreenToWorldY(screenY, controlHeight));
        InvalidateVisual();
    }

    /// <summary>
    /// Simulates dragging vertical guide at <paramref name="idx"/> to
    /// <paramref name="screenX"/>. Applies snap-to-pixel.
    /// </summary>
    internal void SimulateDragVGuide(int idx, float screenX, float controlWidth)
    {
        _vGuides[idx] = SnapToPixel(ScreenToWorldX(screenX, controlWidth));
        InvalidateVisual();
    }

    /// <summary>
    /// Marks guide <paramref name="idx"/> as the active drag target so the
    /// value label renders in <see cref="RenderToBitmap"/>. Use in headless
    /// tests together with <see cref="SimulateAddHGuide"/> /
    /// <see cref="SimulateAddVGuide"/> to verify label rendering.
    /// </summary>
    internal void SimulateBeginGuideDrag(bool isHorizontal, int idx)
    {
        _draggedGuideIdx = idx;
        _draggingHGuide  = isHorizontal;
        InvalidateVisual();
    }

    /// <summary>Clears the active drag state set by <see cref="SimulateBeginGuideDrag"/>.</summary>
    internal void SimulateEndGuideDrag()
    {
        _draggedGuideIdx = -1;
        InvalidateVisual();
    }

    /// <summary>
    /// Replaces all guides with the provided world-coordinate values.
    /// Used to restore guide state from the companion .aeproperties file.
    /// </summary>
    internal void SetGuides(IReadOnlyList<float> hGuides, IReadOnlyList<float> vGuides)
    {
        _draggedGuideIdx = -1; // a guide held now is gone
        _hGuides.Clear();
        _hGuides.AddRange(hGuides);
        _vGuides.Clear();
        _vGuides.AddRange(vGuides);
        InvalidateVisual();
        GuidesChanged?.Invoke();
    }

    /// <summary>
    /// Formats the coordinate label shown next to a guide while it is being dragged.
    /// Returns <c>"Y: N"</c> for horizontal guides and <c>"X: N"</c> for vertical ones.
    /// </summary>
    internal static string FormatGuideLabel(bool isHorizontal, float worldValue)
        => isHorizontal
            ? $"Y: {(int)MathF.Round(worldValue)}"
            : $"X: {(int)MathF.Round(worldValue)}";

    /// <summary>
    /// Returns the cursor type to show when the pointer is at screen position
    /// (<paramref name="px"/>, <paramref name="py"/>), based on proximity to
    /// user-placed guides. Returns <c>null</c> when no guide is nearby.
    /// </summary>
    public StandardCursorType? GetGuideCursorAt(float px, float py)
        => !_showUserGuides ? null : GuideCursorResolver.CursorTypeAt(px, py,
            _hGuides.ToArray(), _vGuides.ToArray(),
            _panX, _panY, _zoom,
            (float)Bounds.Width, (float)Bounds.Height);

    private void UpdateHoverCursor(Point pos)
    {
        var cursorType = ResolveHoverCursorType(pos);
        Cursor = cursorType is null ? Cursor.Default : new Cursor(cursorType.Value);
    }

    /// <summary>
    /// Pure cursor-type decision behind <see cref="UpdateHoverCursor"/> — extracted so tests can
    /// assert on the plain <see cref="StandardCursorType"/> result instead of the Avalonia
    /// <see cref="Control.Cursor"/> property, which exposes no equality on it (same rationale as
    /// <see cref="AnimationEditor.App.Controls.WireframeControl.IsShowingAddFrameCursor"/>).
    /// Returns <c>null</c> for the default arrow.
    /// </summary>
    private StandardCursorType? ResolveHoverCursorType(Point pos)
    {
        if (_draggingShape is not null)
            return _shapeResizeHandle != HandleKind.None
                ? GetResizeCursor(_shapeResizeHandle)
                : MoveCursor(_draggingShape);

        if (_draggingFrame is not null) return MoveCursor(_draggingFrame);
        if (_draggingChainFrames is not null || _draggingVertexPolygon is not null)
            return StandardCursorType.SizeAll;

        if (_selectedState!.SelectedPolygon is { } hoverPolygon && !IsPolygonVertexLocked(hoverPolygon))
        {
            var vertices = PolygonScreenVertices(hoverPolygon);
            if (PreviewShapeHitTester.HitVertex((float)pos.X, (float)pos.Y, vertices, VertexHandleRadius) >= 0
                || PreviewShapeHitTester.HitEdgeMidpoint((float)pos.X, (float)pos.Y, vertices,
                    PolygonVertices.IsClosed(hoverPolygon), VertexHandleRadius) >= 0)
                return StandardCursorType.Hand;
        }

        // The cursor must not imply a drag that OnPointerPressed refuses (a locked chain, hidden shapes, or a value
        // whose keyframe is off), so it tests the same locks in the same order (#1032 follow-up).
        var handle = HitTestShapeHandle((float)pos.X, (float)pos.Y);
        if (handle != HandleKind.None)
            return GetResizeCursor(handle);

        StandardCursorType? cursorType = _draggedGuideIdx >= 0
            ? (_draggingHGuide ? StandardCursorType.SizeNorthSouth : StandardCursorType.SizeWestEast)
            : GetGuideCursorAt((float)pos.X, (float)pos.Y);
        if (cursorType is not null) return cursorType;
        if (HitTestPressedShape((float)pos.X, (float)pos.Y) is ShapeSave hitShape)
            return IsShapeMoveLocked(hitShape) ? null : MoveCursor(hitShape);
        if (!HitTestFrameSprite((float)pos.X, (float)pos.Y)) return null;
        // A single selected frame drags alone, so the cursor shows the axes its tokens leave free.
        return _selectedState!.SelectedFrames.Count == 1 && _selectedState.SelectedFrame is { } frame
            ? IsFrameMoveLocked(frame) ? null : MoveCursor(frame)
            : StandardCursorType.SizeAll;
    }

    /// <summary>Test-only: the cursor type <see cref="UpdateHoverCursor"/> would apply at the
    /// given screen-space point, without touching the Avalonia <see cref="Control.Cursor"/> property.</summary>
    internal StandardCursorType? GetHoverCursorTypeForTest(float px, float py)
        => ResolveHoverCursorType(new Point(px, py));

    private static StandardCursorType GetResizeCursor(HandleKind kind) => kind switch
    {
        HandleKind.TopCenter or HandleKind.BotCenter => StandardCursorType.SizeNorthSouth,
        HandleKind.MidLeft   or HandleKind.MidRight  => StandardCursorType.SizeWestEast,
        HandleKind.TopLeft   or HandleKind.BotRight  => StandardCursorType.TopLeftCorner,
        HandleKind.TopRight  or HandleKind.BotLeft   => StandardCursorType.TopRightCorner,
        _ => StandardCursorType.SizeAll,
    };

    /// <summary>
    /// Captures a thread-safe snapshot of collision shapes for the current display frame.
    /// When a frame is pinned via tree selection, shapes come from that frame and selection
    /// highlighting is applied. During free playback (no pinned frame), shapes come from the
    /// currently-playing frame and are all rendered in the unselected style.
    /// </summary>
    private PreviewShapeInfo[] BuildShapeInfos()
    {
        if (!_showShapes) return Array.Empty<PreviewShapeInfo>();
        if (IsGroupPreviewActive)
        {
            // Group mode: every track's shapes follow that track's own playhead (the singular
            // pinned frame/playback controller belongs to a different chain), unselected.
            var all = new List<PreviewShapeInfo>();
            foreach (var chain in _selectedState!.PreviewChains)
                if (GetCurrentPlaybackFrame(chain) is { } groupFrame)
                    all.AddRange(BuildShapeInfos(groupFrame, pinned: GroupPinnedFrame(chain) is not null,
                        DrawnElapsed(chain, chain.Frames.IndexOf(groupFrame)), DocumentUnit));
            return all.ToArray();
        }

        var pinnedFrame = _selectedState!.SelectedFrame;
        var frame = pinnedFrame ?? GetCurrentPlaybackFrame();
        if (frame is null) return Array.Empty<PreviewShapeInfo>();
        // A pinned frame the playhead is not on shows its shapes at the start of the frame; otherwise they glide
        // with the playhead, like the sprite (#1478).
        bool playheadOnPinned = FindOwningChain(frame) is { } owner && _playback.CurrentFrameIndex == owner.Frames.IndexOf(frame);
        return BuildShapeInfos(frame, pinnedFrame is not null, pinnedFrame is not null && !playheadOnPinned ? 0 : _playback.FrameElapsed, DocumentUnit);
    }

    private PreviewShapeInfo[] BuildShapeInfos(AnimationFrameSave frame, bool pinned, double elapsedInFrame, FrameLengthUnit unit,
        AnimationChainSave? owningChain = null)
    {
        if (frame.ShapesSave is null) return Array.Empty<PreviewShapeInfo>();

        var chain = owningChain ?? FindOwningChain(frame);
        int frameIndex = chain?.Frames.IndexOf(frame) ?? -1;
        KeyframeShapeValue ValueOf(ShapeSave shape) => SampleShape(chain, unit, frameIndex, elapsedInFrame, shape);

        var selectedRects   = new HashSet<AARectSave>();
        var selectedCircles  = new HashSet<CircleSave>();
        var selectedPolygons = new HashSet<PolygonSave>();

        if (pinned)
        {
            selectedRects = _selectedState!.SelectedRectangles.ToHashSet();
            if (_selectedState!.SelectedRectangle is { } sr) selectedRects.Add(sr);
            selectedCircles = _selectedState!.SelectedCircles.ToHashSet();
            if (_selectedState!.SelectedCircle is { } sc) selectedCircles.Add(sc);
            selectedPolygons = _selectedState!.SelectedPolygons.ToHashSet();
        }

        var list = new List<PreviewShapeInfo>();
        var pendingShapes = _pendingCutState?.WireframeShapes.ToHashSet() ?? [];
        foreach (var r in frame.ShapesSave!.AARectSaves)
        {
            var v = ValueOf(r);
            list.Add(new PreviewShapeInfo(PreviewShapeKind.Rect, v.X, v.Y, v.SizeX, v.SizeY,
                selectedRects.Contains(r), pendingShapes.Contains(r), selectedRects.Contains(r) && IsShapeResizeLocked(r), IsHovered: pinned && IsHoverTarget(r),
                HandlesLockedX: TokenLocks.RectResize(r).X, HandlesLockedY: TokenLocks.RectResize(r).Y));
        }
        foreach (var c in frame.ShapesSave!.CircleSaves)
        {
            var v = ValueOf(c);
            list.Add(new PreviewShapeInfo(PreviewShapeKind.Circle, v.X, v.Y, v.SizeX, 0f,
                selectedCircles.Contains(c), pendingShapes.Contains(c), selectedCircles.Contains(c) && IsShapeResizeLocked(c), IsHovered: pinned && IsHoverTarget(c)));
        }
        foreach (var p in frame.ShapesSave!.PolygonSaves)
        {
            var sampled = SamplePoints(chain, unit, frameIndex, elapsedInFrame, p);
            int n = PolygonVertices.Count(sampled);
            var points = new float[n * 2];
            for (int i = 0; i < n; i++)
                (points[i * 2], points[i * 2 + 1]) = (sampled[i].X, sampled[i].Y);
            var v = ValueOf(p);
            list.Add(new PreviewShapeInfo(PreviewShapeKind.Polygon, v.X, v.Y, 0f, 0f,
                selectedPolygons.Contains(p), pendingShapes.Contains(p), selectedPolygons.Contains(p) && IsPolygonVertexLocked(p),
                points, sampled.Count >= 2 && sampled[0] == sampled[^1], PolygonVertices.IsSelfIntersecting(p),
                ReferenceEquals(p, _selectedState!.SelectedPolygon) ? HighlightedVertexIndex(n) : -1,
                ReferenceEquals(p, _selectedState!.SelectedPolygon) ? VertexRevealInflation() : 0f,
                pinned && IsHoverTarget(p)));
        }
        return list.ToArray();
    }

    private int HighlightedVertexIndex(int vertexCount)
    {
        int index = _draggingVertexIndex >= 0 ? _draggingVertexIndex
            : _hoverVertexIndex >= 0 ? _hoverVertexIndex
            : _inspectorVertexIndex;
        return index < vertexCount ? index : -1;
    }

    // Half the frame reveal's bump: a full 24px per side would bury a 5.5px vertex handle and its neighbors.
    private float VertexRevealInflation()
    {
        bool inspectorDriven = _draggingVertexIndex < 0 && _hoverVertexIndex < 0 && _inspectorVertexIndex >= 0;
        return inspectorDriven && _vertexReveal is { } reveal
            ? RevealAnimation.InflationPixels(reveal.Progress) / 2f
            : 0f;
    }

    private void UpdateHoverVertex(Point pos)
    {
        int index = -1;
        if (_selectedState!.SelectedPolygon is { } polygon && !IsPolygonVertexLocked(polygon))
            index = PreviewShapeHitTester.HitVertex((float)pos.X, (float)pos.Y, PolygonScreenVertices(polygon), VertexHandleRadius);
        if (index == _hoverVertexIndex) return;
        _hoverVertexIndex = index;
        NotifyActiveVertex();
        InvalidateVisual();
    }

    /// <summary>Returns the frame in <see cref="ISelectedState.SelectedChain"/> at the current playback index.</summary>
    private AnimationFrameSave? GetCurrentPlaybackFrame()
        => _selectedState!.SelectedChain is { } chain ? GetCurrentPlaybackFrame(chain) : null;

    /// <summary>
    /// Returns <paramref name="chain"/>'s current playback frame: the shared single-chain
    /// controller when <paramref name="chain"/> is the pinned <see cref="ISelectedState.SelectedChain"/>,
    /// or that chain's own group-playback controller (see <see cref="GroupTracks"/>) for any other
    /// selected-and-shown chain. Null when the chain has no frames or isn't currently playing.
    /// </summary>
    private AnimationFrameSave? GetCurrentPlaybackFrame(AnimationChainSave chain)
    {
        if (chain.Frames.Count == 0) return null;
        if (IsGroupPreviewActive && GroupPinnedFrame(chain) is { } pinned) return pinned;
        if (GetPlaybackController(chain) is not { } controller) return null;
        int idx = Math.Clamp(controller.CurrentFrameIndex, 0, chain.Frames.Count - 1);
        return chain.Frames[idx];
    }

    /// <summary>Test-only: returns the display-frame offset the renderer would draw at for the current state.</summary>
    internal (float X, float Y) GetFrameOffsetForTest()
    {
        var snap = BuildRenderSnapshot(100f, 100f);
        return (snap.FrameOffsetX, snap.FrameOffsetY);
    }

    /// <summary>Test-only: returns the display-frame color the renderer would draw with for the current state.</summary>
    internal ResolvedFrameColor GetFrameColorForTest() => BuildRenderSnapshot(100f, 100f).FrameColor;

    /// <summary>Test-only: returns each group layer's drawn color, back-to-front.</summary>
    internal ResolvedFrameColor[] GetGroupLayerColorsForTest() =>
        BuildGroupLayers().Select(l => l.Color).ToArray();

    /// <summary>Test-only: returns each group layer's drawn offset, back-to-front.</summary>
    internal (float X, float Y)[] GetGroupLayerOffsetsForTest() =>
        BuildGroupLayers().Select(l => (l.OffsetX, l.OffsetY)).ToArray();

    /// <summary>The chain's own group track, or the single-chain controller when it is the selected chain.</summary>
    private PlaybackController? GetPlaybackController(AnimationChainSave chain) =>
        _groupPlayback.GetValueOrDefault(chain)
            ?? (ReferenceEquals(chain, _selectedState!.SelectedChain) ? _playback : null);

    /// <summary>Test-only: returns the shape infos that would be passed to the renderer for the current state.</summary>
    internal PreviewShapeInfo[] GetShapeInfosForTest() => _composite is not null ? BuildCompositeShapes(_composite) : BuildShapeInfos();

    // -- Pointer events --------------------------------------------------------

    /// <summary>
    /// Removes the first guide within hit distance of (<paramref name="px"/>, <paramref name="py"/>).
    /// Clicks inside the ruler strips are ignored - guides are only visible in the canvas area.
    /// Returns <c>true</c> if a guide was removed.
    /// </summary>
    private bool TryRemoveGuideAt(float px, float py)
    {
        if (!_showUserGuides || px < RulerSize || py < RulerSize) return false;

        const float hitPx = 4f;
        for (int i = 0; i < _hGuides.Count; i++)
        {
            if (MathF.Abs(py - WorldToScreenY(_hGuides[i])) < hitPx)
            {
                _hGuides.RemoveAt(i);
                InvalidateVisual();
                GuidesChanged?.Invoke();
                return true;
            }
        }
        for (int i = 0; i < _vGuides.Count; i++)
        {
            if (MathF.Abs(px - WorldToScreenX(_vGuides[i])) < hitPx)
            {
                _vGuides.RemoveAt(i);
                InvalidateVisual();
                GuidesChanged?.Invoke();
                return true;
            }
        }
        return false;
    }

    // -- Reveal in Explorer -----------------------------------------------------

    /// <summary>
    /// Resolves the absolute path of the currently previewed frame's texture (via
    /// <see cref="ISelectedState.SelectedTextureName"/>), relative to the loaded .achx file's
    /// directory. Returns <c>null</c> when nothing is selected or the frame has no texture set.
    /// </summary>
    internal string? ResolveSelectedTexturePath()
    {
        var textureName = _selectedState?.SelectedTextureName;
        if (string.IsNullOrEmpty(textureName)) return null;

        var achxFile = _projectManager?.FileName;
        if (string.IsNullOrEmpty(achxFile)) return textureName;

        var achxDir = new FilePath(achxFile).GetDirectoryContainingThis();
        return new FilePath(TexturePathHelper.IsAbsolute(textureName) ? textureName : achxDir.FullPath + textureName).FullPath;
    }

    /// <summary>
    /// Rebuilds the ContextMenu: a vertex menu over a polygon vertex, else the texture menu
    /// (<see cref="TextureContextMenu"/>), or cancels it when there is no texture.
    /// </summary>
    private void OnContextMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e) =>
        PopulateContextMenu(_contextMenuPos, e);

    // Where the last right-press landed; the menu opens after the release, by which time the
    // pointer may have moved.
    private Point _contextMenuPos;

    private void PopulateContextMenu(Point pos, System.ComponentModel.CancelEventArgs e)
    {
        if (TryPopulateVertexMenu(pos)) return;
        TextureContextMenu.Populate(ContextMenu, ResolveSelectedTexturePath(), _showError, OpenTextureInNewTabRequested, e);
    }

    /// <summary>Raised with the texture's absolute path when the user picks "Open &lt;file&gt; in New Tab" on the canvas menu.</summary>
    public event Action<string>? OpenTextureInNewTabRequested;

    /// <summary>Right-click on a vertex of the selected polygon: a single "Delete Vertex" item (disabled at three vertices).</summary>
    private bool TryPopulateVertexMenu(Point pos)
    {
        if (ContextMenu is null || _selectedState!.SelectedPolygon is not { } polygon || IsPolygonVertexLocked(polygon)) return false;
        if (pos.X < RulerSize || pos.Y < RulerSize) return false;
        int vertex = PreviewShapeHitTester.HitVertex((float)pos.X, (float)pos.Y, PolygonScreenVertices(polygon), VertexHandleRadius);
        if (vertex < 0) return false;

        bool canDelete = PolygonVertices.Count(polygon) > 3;
        var item = new MenuItem { Header = "Delete Vertex", IsEnabled = canDelete };
        if (!canDelete) ToolTip.SetTip(item, "A polygon needs at least three vertices");
        item.Click += (_, _) =>
        {
            _appCommands!.DeletePolygonVertex(polygon, vertex);
            InvalidateVisual();
        };
        ContextMenu.Items.Clear();
        ContextMenu.Items.Add(item);
        return true;
    }

    /// <summary>Test hook: the context menu as it would be built for a right-click at <paramref name="pos"/> (control-local).</summary>
    internal ContextMenu BuildContextMenuForTest(Point pos, out bool cancelled)
    {
        var e = new System.ComponentModel.CancelEventArgs();
        PopulateContextMenu(pos, e);
        cancelled = e.Cancel;
        return ContextMenu!;
    }

    /// <summary>
    /// Returns the topmost collision shape under the given screen-space point, or
    /// <c>null</c> if no shape is hit. The currently selected shape has priority over
    /// unselected shapes; circles are checked before rectangles (rendered on top).
    /// Returns <c>null</c> for clicks inside the ruler strips.
    /// </summary>
    private object? HitTestShape(float px, float py)
    {
        // Selected shape has priority so the user can drag what they already selected.
        var under = ShapesUnder(px, py);
        var sel = _selectedState!.SelectedShape;
        if (sel is not null && under.Any(s => ReferenceEquals(s, sel))) return sel;
        return under.Count > 0 ? under[0] : null;
    }

    /// <summary>
    /// The shape a plain press grabs. Where the selected shape's undrawn handles would be, that is what lies under them:
    /// the shape's own grab margin there must not turn a resize that is refused into a move.
    /// </summary>
    private object? HitTestPressedShape(float px, float py) =>
        HitTestShapeHandle(px, py, drawn: false) == HandleKind.None
            ? HitTestShape(px, py)
            : ShapesUnder(px, py).FirstOrDefault(s => !ReferenceEquals(s, _selectedState!.SelectedShape));

    /// <summary>
    /// Every collision shape of the pinned frame under the point, topmost first (polygons render
    /// last, then circles, then rects; later list entries draw on top). Empty outside the ruler
    /// strips or when no frame is pinned. Selection is ignored here — see <see cref="HitTestShape"/>.
    /// </summary>
    private List<object> ShapesUnder(float px, float py)
    {
        var result = new List<object>();
        if (!_showShapes || px < RulerSize || py < RulerSize) return result;

        float cx = GetCenterX();
        float cy = GetCenterY();
        float om = _appState!.OffsetMultiplier * _zoom;
        const float tolerance = 5f;

        foreach (var frame in EditableShapeFrames().AsEnumerable().Reverse())
        {
            if (frame.ShapesSave is null) continue;

            var polygons = frame.ShapesSave.PolygonSaves.ToList();
            for (int i = polygons.Count - 1; i >= 0; i--)
                if (PreviewShapeHitTester.HitsPolygon(px, py, PolygonScreenVertices(polygons[i]), tolerance))
                    result.Add(polygons[i]);

            var circles = frame.ShapesSave.CircleSaves.ToList();
            for (int i = circles.Count - 1; i >= 0; i--)
            {
                var v = DrawnShape(circles[i]);
                if (PreviewShapeHitTester.HitsCircle(px, py, cx + v.X * om, cy - v.Y * om, v.SizeX * om, tolerance))
                    result.Add(circles[i]);
            }

            var rects = frame.ShapesSave.AARectSaves.ToList();
            for (int i = rects.Count - 1; i >= 0; i--)
            {
                var v = DrawnShape(rects[i]);
                if (PreviewShapeHitTester.HitsRect(px, py, cx + v.X * om, cy - v.Y * om, v.SizeX * om, v.SizeY * om, tolerance))
                    result.Add(rects[i]);
            }
        }
        return result;
    }

    /// <summary>
    /// Frames whose shapes can be clicked and edited: the pinned frame, or in a group the frame
    /// each pinned (frame/shape-selected) track is parked on. Playing tracks are not editable.
    /// </summary>
    private List<AnimationFrameSave> EditableShapeFrames()
    {
        var frames = new List<AnimationFrameSave>();
        if (IsGroupPreviewActive)
        {
            foreach (var chain in _selectedState!.PreviewChains)
                if (GroupPinnedFrame(chain) is { } f) frames.Add(f);
        }
        else if (_selectedState!.SelectedFrame is { } single)
            frames.Add(single);
        return frames;
    }

    /// <summary>The shape a plain click at the point would select (see <see cref="ShapeClickCycle"/>).</summary>
    private object? ShapeClickTarget(float px, float py)
        => ShapeClickCycle.NextTarget(ShapesUnder(px, py), _selectedState!.SelectedShape);

    // The shape the hover preview outlines; set from pointer moves, cleared on exit/drag.
    private object? _hoverShape;

    // The shape whose tree row the pointer is over (#1297); drawn like _hoverShape.
    private object? _treeHoverShape;

    /// <summary>
    /// Outlines <paramref name="data"/> when it is a shape (tree row hover, #1297); any other row
    /// data or null clears it. Already-selected shapes get no extra outline, as with pointer hover.
    /// </summary>
    public void SetTreeHoverShape(object? data)
    {
        object? shape = data is ShapeSave ? data : null;
        if (ReferenceEquals(shape, _treeHoverShape)) return;
        _treeHoverShape = shape;
        InvalidateVisual();
    }

    private bool IsHoverTarget(object shape) =>
        ReferenceEquals(shape, _hoverShape)
        || (ReferenceEquals(shape, _treeHoverShape) && !ReferenceEquals(shape, _selectedState!.SelectedShape));

    private void UpdateHoverShape(Point pos)
    {
        // Only worth outlining when a click would actually change the selection.
        var target = ShapeClickTarget((float)pos.X, (float)pos.Y);
        if (ReferenceEquals(target, _selectedState!.SelectedShape)) target = null;
        if (ReferenceEquals(target, _hoverShape)) return;
        _hoverShape = target;
        InvalidateVisual();
    }

    // Set on press of the already-selected shape while others overlap there: a release without
    // moving it cycles to this shape instead.
    private object? _pendingCycleShape;

    /// <summary>
    /// Finalises an in-progress shape drag: records an undo command (unless nothing
    /// moved), fires <see cref="ApplicationEvents.RaiseAnimationChainsChanged"/>,
    /// saves, and re-assigns the selection so the property panel refreshes.
    /// </summary>
    private void CommitShapeDrag()
    {
        if (_draggingShape is null) return;
        if (_shapeDragCompanions is not null)
        {
            CommitMultiShapeDrag();
            return;
        }

        var dragged = (ShapeSave)_draggingShape;
        float newX = dragged.X, newY = dragged.Y;

        if (!newX.Equals(_shapeDragStartX) || !newY.Equals(_shapeDragStartY))
        {
            var frame = FindOwningFrame(_draggingShape);
            // Defense-in-depth: OnPointerPressed/Simulate* already refuse to start a drag on a
            // locked chain's shape, so this should never fire for one — kept in case a future
            // code path sets _draggingShape without going through those gates.
            if (frame is not null && !IsFrameLocked(frame))
                _undoManager!.Record(new MoveShapeCommand(
                    frame, _draggingShape, _shapeDragStartX, _shapeDragStartY, newX, newY,
                    _appCommands!, _events!));
            _events!.RaiseAnimationChainsChanged();
            _appCommands!.SaveCurrentAnimationChainList();
        }

        // Re-assign to fire SelectionChanged so the property panel refreshes.
        _selectedState!.SelectShape(_draggingShape);

        _draggingShape = null;
    }

    /// <summary>
    /// The other selected shapes that a press on <paramref name="pressed"/> drags along, with their
    /// start positions; null unless <paramref name="pressed"/> is one of two or more selected shapes.
    /// Locked shapes are left behind.
    /// </summary>
    private (ShapeSave Shape, float StartX, float StartY)[]? ResolveShapeDragCompanions(object pressed)
    {
        var selected = _selectedState!.SelectedShapes;
        if (selected.Count < 2 || !selected.Contains(pressed)) return null;
        return selected
            .Where(s => !ReferenceEquals(s, pressed))
            .Cast<ShapeSave>()
            .Where(s => !IsShapeMoveLocked(s))
            .Select(s => (s, s.X, s.Y))
            .ToArray();
    }

    /// <summary>Records one undo step for every shape a multi-shape drag moved; the selection is left as is.</summary>
    private void CommitMultiShapeDrag()
    {
        var pressed = (ShapeSave)_draggingShape!;
        var snapshots = new List<MoveShapesCommand.ShapeSnapshot>();
        foreach (var (shape, startX, startY) in _shapeDragCompanions!.Prepend((pressed, _shapeDragStartX, _shapeDragStartY)))
        {
            if (shape.X.Equals(startX) && shape.Y.Equals(startY)) continue;
            // Defense-in-depth: see the comment in CommitShapeDrag.
            if (FindOwningFrame(shape) is not { } frame || IsFrameLocked(frame)) continue;
            snapshots.Add(new MoveShapesCommand.ShapeSnapshot(frame, shape, startX, startY, shape.X, shape.Y));
        }

        if (snapshots.Count > 0)
        {
            _undoManager!.Record(new MoveShapesCommand(snapshots, _appCommands!, _events!));
            _events!.RaiseAnimationChainsChanged();
            _appCommands!.SaveCurrentAnimationChainList();
        }

        _draggingShape       = null;
        _shapeDragCompanions = null;
    }

    /// <summary>Screen-space positions <paramref name="polygon"/>'s vertices are drawn at (closing point excluded).</summary>
    private (float X, float Y)[] PolygonScreenVertices(PolygonSave polygon)
    {
        float cx = GetCenterX();
        float cy = GetCenterY();
        float om = _appState!.OffsetMultiplier * _zoom;
        var (chain, index, elapsed) = DrawnFrameOf(polygon);
        var origin = SampleShape(chain, DocumentUnit, index, elapsed, polygon);
        var points = SamplePoints(chain, DocumentUnit, index, elapsed, polygon);
        int n = PolygonVertices.Count(points);
        var result = new (float X, float Y)[n];
        for (int i = 0; i < n; i++)
            result[i] = (cx + (origin.X + points[i].X) * om, cy - (origin.Y + points[i].Y) * om);
        return result;
    }

    /// <summary>The point under the pointer in shape offsets (Y up).</summary>
    private (float X, float Y) PointerToShapeWorld(float px, float py)
    {
        float om = _appState!.OffsetMultiplier * _zoom;
        return ((px - GetCenterX()) / om, -(py - GetCenterY()) / om);
    }

    /// <summary>
    /// Starts a vertex gesture on the selected, unlocked polygon when the press lands on one of
    /// its handles: a vertex (drag it; hover it and press Delete to remove it) or an edge midpoint (insert a
    /// vertex there and drag it). Returns <c>true</c> when the press was consumed.
    /// </summary>
    private bool TryBeginPolygonVertexGesture(float px, float py)
    {
        if (_selectedState!.SelectedPolygon is not { } polygon || IsPolygonVertexLocked(polygon)) return false;
        if (px < RulerSize || py < RulerSize) return false;

        var vertices = PolygonScreenVertices(polygon);
        int vertex = PreviewShapeHitTester.HitVertex(px, py, vertices, VertexHandleRadius);

        var before = PolygonVertices.CopyPoints(polygon);
        PolygonVertexEdit edit;
        if (vertex >= 0)
        {
            edit = PolygonVertexEdit.Move(vertex);
        }
        else
        {
            int edge = PreviewShapeHitTester.HitEdgeMidpoint(px, py, vertices,
                PolygonVertices.IsClosed(polygon), VertexHandleRadius);
            if (edge < 0) return false;
            var (ax, ay) = PolygonVertices.Get(polygon, edge);
            var (bx, by) = PolygonVertices.Get(polygon, (edge + 1) % vertices.Length);
            vertex = edge + 1;
            PolygonVertices.Insert(polygon, vertex, SnapToPixel((ax + bx) / 2f), SnapToPixel((ay + by) / 2f));
            edit = PolygonVertexEdit.Insert(vertex);
        }

        _draggingVertexPolygon  = polygon;
        _draggingVertexIndex    = vertex;
        NotifyActiveVertex();
        _vertexDragPointsBefore = before;
        _vertexDragEdit         = edit;
        (_vertexDragStartX, _vertexDragStartY) = PolygonVertices.Get(polygon, vertex);
        _vertexPressWorld       = PointerToShapeWorld(px, py);
        if (edit.Inserted && DrawnShape(polygon) is var origin)
            _vertexGrab = (origin.X, origin.Y);
        else
            _vertexGrab = (_vertexPressWorld.X - _vertexDragStartX, _vertexPressWorld.Y - _vertexDragStartY);
        InvalidateVisual();
        return true;
    }

    /// <summary>
    /// Deletes the selected polygon's vertex under the pointer (the Delete key's first claim, ahead
    /// of deleting the shape). Returns <c>true</c> when the pointer is over such a vertex, even if
    /// the polygon refused (a triangle keeps its three vertices), so Delete never falls through
    /// to removing the whole shape by accident.
    /// </summary>
    public bool TryDeleteHoveredVertex()
    {
        int vertex = _hoverVertexIndex;
        if (vertex < 0 || _selectedState!.SelectedPolygon is not { } polygon || IsPolygonVertexLocked(polygon)) return false;

        _appCommands!.DeletePolygonVertex(polygon, vertex);
        _hoverVertexIndex = -1; // the old index may be gone; the next pointer move re-resolves it
        NotifyActiveVertex();
        InvalidateVisual();
        return true;
    }

    private void CommitPolygonVertexDrag()
    {
        if (_draggingVertexPolygon is null) return;
        _appCommands!.CommitPolygonPoints(_draggingVertexPolygon, _vertexDragPointsBefore!, _vertexDragEdit);
        _selectedState!.SelectShape(_draggingVertexPolygon);
        _draggingVertexPolygon  = null;
        _draggingVertexIndex    = -1;
        NotifyActiveVertex();
        _vertexDragPointsBefore = null;
        InvalidateVisual();
    }

    /// <summary>
    /// Finalises an in-progress frame-offset drag: records an undo command (unless nothing
    /// moved), fires <see cref="ApplicationEvents.RaiseAnimationChainsChanged"/>, and saves.
    /// </summary>
    private void CommitFrameDrag()
    {
        if (_draggingFrame is null) return;

        float newX = _draggingFrame.RelativeX;
        float newY = _draggingFrame.RelativeY;

        // Defense-in-depth: see the comment in CommitShapeDrag.
        if ((!newX.Equals(_frameDragStartX) || !newY.Equals(_frameDragStartY))
            && !IsFrameLocked(_draggingFrame))
        {
            _undoManager!.Record(new MoveFrameOffsetCommand(
                _draggingFrame, _frameDragStartX, _frameDragStartY, newX, newY,
                _appCommands!, _events!));
            _events!.RaiseAnimationChainsChanged();
            _appCommands!.SaveCurrentAnimationChainList();
        }

        _draggingFrame = null;
    }

    /// <summary>
    /// Finalises an in-progress whole-animation drag: records a single
    /// <see cref="MoveFrameOffsetBulkCommand"/> covering every frame that actually moved (unless
    /// none did), fires <see cref="ApplicationEvents.RaiseAnimationChainsChanged"/>,
    /// and saves. Mirrors <see cref="CommitFrameDrag"/> for the single-frame case.
    /// </summary>
    private void CommitChainDrag()
    {
        if (_draggingChainFrames is null) return;

        var snapshots = new List<MoveFrameOffsetBulkCommand.FrameSnapshot>();
        for (int i = 0; i < _draggingChainFrames.Length; i++)
        {
            var frame = _draggingChainFrames[i];
            // Defense-in-depth: see the comment in CommitShapeDrag.
            if (IsFrameLocked(frame)) continue;
            float newX = frame.RelativeX;
            float newY = frame.RelativeY;
            if (!newX.Equals(_chainFrameStartX![i]) || !newY.Equals(_chainFrameStartY![i]))
                snapshots.Add(new MoveFrameOffsetBulkCommand.FrameSnapshot(
                    frame, _chainFrameStartX[i], _chainFrameStartY![i], newX, newY));
        }

        var shapeSnapshots = new List<MoveShapesCommand.ShapeSnapshot>();
        for (int i = 0; i < _chainShapes!.Length; i++)
        {
            var (shape, owner) = _chainShapes[i];
            if (shape.X.Equals(_chainShapeStartX![i]) && shape.Y.Equals(_chainShapeStartY![i])) continue;
            shapeSnapshots.Add(new MoveShapesCommand.ShapeSnapshot(
                owner, shape, _chainShapeStartX![i], _chainShapeStartY![i], shape.X, shape.Y));
        }

        if (snapshots.Count > 0 || shapeSnapshots.Count > 0)
        {
            _undoManager!.Record(new MoveFrameOffsetBulkCommand(snapshots, _appCommands!, _events!, shapeSnapshots));
            _events!.RaiseAnimationChainsChanged();
            _appCommands!.SaveCurrentAnimationChainList();
        }

        ClearChainDrag();
    }

    /// <summary>
    /// Returns the resize <see cref="HandleKind"/> under the cursor for the currently selected
    /// shape, or <see cref="HandleKind.None"/> if no resize handle is hit.
    /// Handles are positioned outside the bounding box by <c>Hs</c> pixels.
    /// <paramref name="drawn"/> false tests where the handles of a shape that cannot be resized would be.
    /// </summary>
    private HandleKind HitTestShapeHandle(float px, float py, bool drawn = true)
    {
        var sel = _selectedState!.SelectedShape;
        if (!_showShapes || sel is null || (_selectedState!.SelectedFrame is null && !IsGroupPreviewActive)) return HandleKind.None;
        if (px < RulerSize || py < RulerSize) return HandleKind.None;

        float cx = GetCenterX();
        float cy = GetCenterY();
        float om = _appState!.OffsetMultiplier * _zoom;
        const float Hs = 5f;

        if (sel is not (AARectSave or CircleSave) || IsShapeResizeLocked((ShapeSave)sel) == drawn) return HandleKind.None;
        var shape = DrawnShape((ShapeSave)sel);
        float sx = cx + shape.X * om;
        float sy = cy - shape.Y * om;
        float hw = shape.SizeX * om;
        float hh = (sel is CircleSave ? shape.SizeX : shape.SizeY) * om;
        float left = sx - hw, right  = sx + hw;
        float top  = sy - hh, bottom = sy + hh;

        var kind = DragHandleHitTester.GetHandleAt(px, py, left, top, right, bottom,
            hitRadius: Hs, handleOffset: Hs);
        if (drawn && sel is AARectSave rect && !IsHandleShown(kind, TokenLocks.RectResize(rect))) return HandleKind.None;
        // Only return resize handles; body clicks are handled by the existing HitTestShape path.
        return kind is HandleKind.None or HandleKind.Move ? HandleKind.None : kind;
    }

    // A rectangle handle is hidden when an axis it moves is set by a token (#2255); a corner moves both.
    private static bool IsHandleShown(HandleKind kind, (bool X, bool Y) locked) => kind switch
    {
        HandleKind.MidLeft or HandleKind.MidRight => !locked.X,
        HandleKind.TopCenter or HandleKind.BotCenter => !locked.Y,
        HandleKind.TopLeft or HandleKind.TopRight or HandleKind.BotLeft or HandleKind.BotRight => !locked.X && !locked.Y,
        _ => true,
    };

    /// <summary>
    /// Applies the in-progress shape resize based on the current screen-space pointer position.
    /// Called from <see cref="OnPointerMoved"/> while <see cref="_shapeResizeHandle"/> is active.
    /// </summary>
    private void ApplyShapeResize(Point pos)
    {
        if (_draggingShape is null || _shapeResizeHandle == HandleKind.None) return;

        float om = _appState!.OffsetMultiplier * _zoom;
        float worldDX = ((float)(pos.X - _shapeDragAnchor.X)) / om;
        float worldDY = -((float)(pos.Y - _shapeDragAnchor.Y)) / om; // Y flip: screen↓ = world↓
        ApplyShapeResizeWorld(worldDX, worldDY);
    }

    /// <summary>
    /// Resizes <see cref="_draggingShape"/> by a world-space delta from the drag start. Circles keep
    /// their center; rectangles keep the edge opposite the grabbed handle. Moved edges and radii
    /// snap to whole pixels, matching position drags.
    /// </summary>
    private void ApplyShapeResizeWorld(float worldDX, float worldDY)
    {
        if (_draggingShape is CircleSave circle)
        {
            // Use signed delta projected onto the handle's outward direction.
            float delta = _shapeResizeHandle switch
            {
                HandleKind.MidRight   =>  worldDX,
                HandleKind.MidLeft    => -worldDX,
                HandleKind.TopCenter  =>  worldDY,
                HandleKind.BotCenter  => -worldDY,
                HandleKind.TopRight   => (worldDX + worldDY) / 2f,
                HandleKind.TopLeft    => (-worldDX + worldDY) / 2f,
                HandleKind.BotRight   => (worldDX - worldDY) / 2f,
                HandleKind.BotLeft    => (-worldDX - worldDY) / 2f,
                _ => 0f,
            };
            circle.Radius = delta == 0f ? _shapeDragStartScaleX : MathF.Max(1f, SnapToPixel(_shapeDragStartScaleX + delta));
        }
        else if (_draggingShape is AARectSave r)
        {
            var (lockX, lockY) = TokenLocks.RectResize(r);
            if (lockX) worldDX = 0f;
            if (lockY) worldDY = 0f;
            bool movesLeft   = _shapeResizeHandle is HandleKind.MidLeft  or HandleKind.TopLeft  or HandleKind.BotLeft;
            bool movesRight  = _shapeResizeHandle is HandleKind.MidRight or HandleKind.TopRight or HandleKind.BotRight;
            bool movesTop    = _shapeResizeHandle is HandleKind.TopCenter or HandleKind.TopRight or HandleKind.TopLeft;
            bool movesBottom = _shapeResizeHandle is HandleKind.BotCenter or HandleKind.BotRight or HandleKind.BotLeft;
            (r.X, r.ScaleX) = ResizeAxis(_shapeDragStartX, _shapeDragStartScaleX, movesLeft, movesRight, worldDX);
            (r.Y, r.ScaleY) = ResizeAxis(_shapeDragStartY, _shapeDragStartScaleY, movesBottom, movesTop, worldDY); // world Y up
        }
    }

    /// <summary>One axis of a rectangle resize: the moved edge snaps and stays 1 unit from the other, which stays put.</summary>
    private static (float Center, float HalfSize) ResizeAxis(float center, float halfSize, bool movesLow, bool movesHigh, float delta)
    {
        if (delta == 0f || !(movesLow || movesHigh)) return (center, halfSize);

        const float minSize = 1f;
        float low = center - halfSize, high = center + halfSize;
        if (movesLow) low  = MathF.Min(SnapToPixel(low + delta), high - minSize);
        else          high = MathF.Max(SnapToPixel(high + delta), low + minSize);
        return ((low + high) / 2f, (high - low) / 2f);
    }

    /// <summary>
    /// Finalises an in-progress shape resize: records an undo command (unless nothing
    /// moved), fires <see cref="ApplicationEvents.RaiseAnimationChainsChanged"/>,
    /// saves, and re-assigns the selection so the property panel refreshes.
    /// </summary>
    private void CommitShapeResize()
    {
        if (_draggingShape is null || _shapeResizeHandle == HandleKind.None) return;

        float newX, newY, newP1, newP2;
        if (_draggingShape is AARectSave r)
            { newX = r.X; newY = r.Y; newP1 = r.ScaleX; newP2 = r.ScaleY; }
        else
            { var c = (CircleSave)_draggingShape; newX = c.X; newY = c.Y; newP1 = c.Radius; newP2 = 0f; }

        bool changed = !newX.Equals(_shapeDragStartX) || !newY.Equals(_shapeDragStartY)
                    || !newP1.Equals(_shapeDragStartScaleX) || !newP2.Equals(_shapeDragStartScaleY);

        if (changed)
        {
            var frame = FindOwningFrame(_draggingShape);
            // Defense-in-depth: see the comment in CommitShapeDrag.
            if (frame is not null && !IsFrameLocked(frame))
                _undoManager!.Record(new ResizeShapeCommand(
                    frame, _draggingShape,
                    _shapeDragStartX, _shapeDragStartY, _shapeDragStartScaleX, _shapeDragStartScaleY,
                    newX, newY, newP1, newP2,
                    _appCommands!, _events!));
            _events!.RaiseAnimationChainsChanged();
            _appCommands!.SaveCurrentAnimationChainList();
        }

        if (_draggingShape is AARectSave rs) _selectedState!.SelectedRectangle = rs;
        else if (_draggingShape is CircleSave cs)          _selectedState!.SelectedCircle    = cs;

        _shapeResizeHandle = HandleKind.None;
        _draggingShape     = null;
    }

    /// <summary>Test-only: how many times a sprite drag scope has been built. Hover must never build one.</summary>
    internal int DragScopeBuildCount { get; private set; }

    /// <summary>What a sprite grab moves: <see cref="Frames"/>, and whether it is the lone-selected-frame case.</summary>
    private readonly record struct SpriteDragScope(AnimationFrameSave[] Frames, bool IsSingleFrame, (ShapeSave Shape, AnimationFrameSave Frame)[] Shapes);

    /// <summary>
    /// Resolves a sprite grab at (<paramref name="px"/>, <paramref name="py"/>), item by item rather
    /// than by the overall shape of the selection, so any mix of whole animations and individual
    /// frames (a group preview with one track playing and another pinned to a frame) is handled the
    /// same way. Every unlocked selected animation contributes all its frames and every unlocked
    /// selected frame contributes itself; locked ones, and frames whose Offset keyframe is off,
    /// contribute nothing, so they neither move nor block the rest. The grab hits when the cursor is over the sprite currently shown for any
    /// contributing animation or frame. Returns null when nothing unlocked is grabbed, and in a
    /// <c>.tsx</c>, which cannot store a sprite offset.
    /// <paramref name="requireHit"/> false skips the cursor test (test helpers).
    /// </summary>
    private SpriteDragScope? ResolveSpriteDragScope(float px, float py, bool requireHit = true)
    {
        if (requireHit ? !HitTestFrameSprite(px, py) : _projectManager?.IsNativeTsxProject == true) return null;

        DragScopeBuildCount++;
        var moves = new List<AnimationFrameSave>();
        var shapesToMove = new List<(ShapeSave Shape, AnimationFrameSave Frame)>();

        var chains = SelectedChainsForSpriteDrag();
        foreach (var chain in chains)
        {
            if (chain.IsLocked) continue;
            // Offset edits go only to keyframes; the rest inherit and follow on their own.
            moves.AddRange(chain.Frames.Where(f => KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Offset, f, chain)));
            foreach (var chainFrame in chain.Frames)
                foreach (var shape in chainFrame.ShapesSave?.Shapes.OfType<ShapeSave>() ?? [])
                    if (KeyframeInspectorState.IsEffectivelyKeyframe(ShapeKeyframeGroup.Offset, shape, chain))
                        shapesToMove.Add((shape, chainFrame));
        }

        var selectedFrames = _selectedState!.SelectedFrames;
        foreach (var frame in selectedFrames)
            if (!IsFrameMoveLocked(frame)) moves.Add(frame);

        if (moves.Count == 0) return null;
        return new SpriteDragScope(moves.Distinct().ToArray(), chains.Count == 0 && selectedFrames.Count == 1, shapesToMove.Distinct().ToArray());
    }

    /// <summary>
    /// The animations a sprite grab treats as wholly selected: those in the multi-selection, or the
    /// singular <see cref="ISelectedState.SelectedChain"/> when nothing finer is selected
    /// (mirrors <see cref="WireframeControl"/>'s fall back to "drag the whole chain", issue #912).
    /// </summary>
    private List<AnimationChainSave> SelectedChainsForSpriteDrag()
    {
        var chains = _selectedState!.SelectedChains;
        if (chains.Count == 0 && _selectedState.SelectedFrame is null
            && _selectedState.SelectedFrames.Count == 0 && _selectedState.SelectedChain is { } single)
            return new List<AnimationChainSave> { single };
        return chains;
    }

    /// <summary>True when <paramref name="frame"/> is the sprite the preview currently draws for its animation.</summary>
    private bool IsFrameShown(AnimationFrameSave frame) =>
        ReferenceEquals(_selectedState!.SelectedFrame, frame)
        || (FindOwningChain(frame) is { } owner && ReferenceEquals(GetCurrentPlaybackFrame(owner), frame));

    /// <summary>
    /// <c>true</c> when (<paramref name="px"/>, <paramref name="py"/>) grabs something draggable;
    /// gates the sprite drag in <see cref="OnPointerPressed"/> and the move cursor on hover. See
    /// <see cref="ResolveSpriteDragScope"/>. Runs on every pointer move, so it only hit-tests the shown sprites and
    /// never builds the drag scope: that walks every keyframe frame and shape of every selected animation.
    /// An unlocked animation always has something to move (its first frame is a keyframe), as does an
    /// unlocked selected frame, so a hit here means the scope is not empty.
    /// </summary>
    private bool HitTestFrameSprite(float px, float py)
    {
        if (_projectManager?.IsNativeTsxProject == true) return false;
        foreach (var chain in SelectedChainsForSpriteDrag())
            if (!chain.IsLocked && GetCurrentPlaybackFrame(chain) is { } shown && HitTestFrameFootprint(shown, px, py))
                return true;
        foreach (var frame in _selectedState!.SelectedFrames)
            if (!IsFrameMoveLocked(frame) && IsFrameShown(frame) && HitTestFrameFootprint(frame, px, py))
                return true;
        return false;
    }

    /// <summary>
    /// Returns <c>true</c> if (<paramref name="px"/>, <paramref name="py"/>) lands on
    /// <paramref name="frame"/>'s rendered sprite footprint, in screen space. Pure geometry — does
    /// not consider whether the frame or its owning chain is locked.
    /// </summary>
    private bool HitTestFrameFootprint(AnimationFrameSave frame, float px, float py)
    {
        if (px < RulerSize || py < RulerSize) return false;

        string? texPath = _thumbnailService!.ResolveTexturePath(frame);
        if (texPath is null ||
            !_thumbnailService.BitmapCache.TryGetValue(texPath, out var bm) || bm is null)
            return false;

        float om = _appState!.OffsetMultiplier * _zoom;
        var (offsetX, offsetY, scale) = FindOwningChain(frame) is { } chain && DrawnSample(chain, frame) is var drawn
            ? (drawn.OffsetX, drawn.OffsetY, drawn.Scale) : (frame.RelativeX, frame.RelativeY, new FrameScale(frame.ScaleX, frame.ScaleY));
        var rect = ComputeSpriteRect(frame, GetCenterX() + offsetX * om, GetCenterY() - offsetY * om, _zoom, scale);

        return px >= rect.Left && px <= rect.Right && py >= rect.Top && py <= rect.Bottom;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        // The control IS the viewport, so e.GetPosition(this) is the control-space pivot.
        // A mouse wheel smooth-zooms toward the next preset (#451), mirroring the Wireframe; a
        // touchpad scroll pans (#1237, #1238).
        _wheelInput.HandleWheel(e, this);
    }

    /// <inheritdoc/>
    public IWheelSourceDetector WheelSourceDetector
    {
        get => _wheelInput.Detector;
        set => _wheelInput.Detector = value;
    }

    /// <summary>Moves the content by (<paramref name="dx"/>, <paramref name="dy"/>) control pixels,
    /// clamped to the pan band, as a touchpad scroll does.</summary>
    public void PanBy(float dx, float dy)
    {
        CancelZoomAnimation();   // a scroll pan takes over from any in-flight wheel ease
        _panX += dx;
        _panY += dy;
        ClampPan();
        InvalidateVisual();
        RaiseViewChanged();
    }

    // -- Escape cancels a drag ---------------------------------------------------

    private IPointer? _dragPointer;
    private TopLevel? _escapeKeyHost;

    // The playback timer is rooted by the dispatcher, so it must not keep ticking once the control leaves
    // the tree: it would keep the closed window and everything it references alive and burn a tick every 16 ms.
    private bool _timerRanBeforeDetach;

    /// <summary>
    /// Escape cancels whichever drag is in progress (shape move or resize, polygon vertex, frame or
    /// whole-animation offset, guide): everything goes back to its start-of-drag value, no undo entry
    /// is recorded, and the release that follows does nothing. Hooked on the top level (Tunnel) so
    /// it runs before any focused control or window hotkey sees the key.
    /// </summary>
    private void OnTopLevelKeyDownForDragCancel(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !CancelDrag()) return;
        e.Handled = true;
    }

    /// <summary>Restores the in-progress drag's start state and ends it; false when no drag is active.</summary>
    public bool CancelDrag()
    {
        if (_draggingVertexPolygon is { } polygon)
        {
            // Also removes a vertex an edge-midpoint press inserted.
            polygon.Points.Clear();
            polygon.Points.AddRange(_vertexDragPointsBefore!);
            _draggingVertexPolygon  = null;
            _draggingVertexIndex    = -1;
            _vertexDragPointsBefore = null;
            NotifyActiveVertex();
        }
        else if (_draggingShape is not null)
        {
            var shape = (ShapeSave)_draggingShape;
            shape.X = _shapeDragStartX;
            shape.Y = _shapeDragStartY;
            if (_shapeResizeHandle != HandleKind.None)
            {
                if (shape is AARectSave rect) { rect.ScaleX = _shapeDragStartScaleX; rect.ScaleY = _shapeDragStartScaleY; }
                else if (shape is CircleSave circle) circle.Radius = _shapeDragStartScaleX;
            }
            if (_shapeDragCompanions is { } companions)
            {
                foreach (var (companion, startX, startY) in companions)
                {
                    companion.X = startX;
                    companion.Y = startY;
                }
            }
            _draggingShape       = null;
            _shapeDragCompanions = null;
            _shapeResizeHandle   = HandleKind.None;
            _pendingCycleShape   = null;
        }
        else if (_draggingFrame is { } frame)
        {
            frame.RelativeX = _frameDragStartX;
            frame.RelativeY = _frameDragStartY;
            _draggingFrame = null;
            FrameLiveUpdated?.Invoke(frame);
        }
        else if (_draggingChainFrames is { } frames)
        {
            RestoreChainDrag();
            FrameLiveUpdated?.Invoke(frames[0]);
        }
        else if (_draggedGuideIdx >= 0)
        {
            var guides = _draggingHGuide ? _hGuides : _vGuides;
            if (_guideDragIsNew) guides.RemoveAt(_draggedGuideIdx);
            else guides[_draggedGuideIdx] = _guideDragStart;
            _draggedGuideIdx = -1;
            GuidesChanged?.Invoke();
        }
        else return false;

        var pointer = _dragPointer;
        _dragPointer = null;
        pointer?.Capture(null);
        InvalidateVisual();
        return true;
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_timerRanBeforeDetach)
        {
            _timerRanBeforeDetach = false;
            StartAutoTimer();
        }
        _escapeKeyHost = TopLevel.GetTopLevel(this);
        _escapeKeyHost?.AddHandler(KeyDownEvent, OnTopLevelKeyDownForDragCancel, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timerRanBeforeDetach = _timer.IsEnabled;
        _timer.Stop();
        _escapeKeyHost?.RemoveHandler(KeyDownEvent, OnTopLevelKeyDownForDragCancel);
        _escapeKeyHost = null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var props = e.GetCurrentPoint(this).Properties;
        var pos   = e.GetPosition(this);
        float px  = (float)pos.X;
        float py  = (float)pos.Y;
        _dragPointer = e.Pointer;

        if (PointerGestures.IsPanGesture(props.IsMiddleButtonPressed, props.IsLeftButtonPressed, e.KeyModifiers))
        {
            CancelZoomAnimation();   // a pan gesture overrides any in-flight wheel ease
            _isPanning    = true;
            _lastMousePt  = pos;
            Cursor        = Cursor.Default;
            e.Pointer.Capture(this);
            return;
        }

        if (props.IsRightButtonPressed)
        {
            // A guide-removing click consumes the right-click; otherwise let it fall through
            // so Avalonia opens the "Reveal <filename> in File Manager" ContextMenu as normal. Note
            // that Control's context-menu logic runs in OnPointerReleased against the *released*
            // event's own Handled flag — marking Handled here on the pressed event has no effect
            // on it, so the actual suppression happens in OnPointerReleased below.
            _contextMenuPos = pos;
            _suppressContextMenuOnRelease = TryRemoveGuideAt(px, py);
            return;
        }

        if (!props.IsLeftButtonPressed) return;

        // Click in left ruler strip ΓåÆ create horizontal guide
        if (px < RulerSize && py >= RulerSize)
        {
            float wy = SnapToPixel(ScreenToWorldY(py));
            _hGuides.Add(wy);
            _draggedGuideIdx = _hGuides.Count - 1;
            _draggingHGuide  = true;
            _guideDragIsNew  = true;
            _guideDragStart  = wy;
            _guidePressWorld = ScreenToWorldY(py);
            _guideGrab       = 0f;
            e.Pointer.Capture(this);
            OnGuideAdded();
            return;
        }

        // Click in top ruler strip ΓåÆ create vertical guide
        if (py < RulerSize && px >= RulerSize)
        {
            float wx = SnapToPixel(ScreenToWorldX(px));
            _vGuides.Add(wx);
            _draggedGuideIdx = _vGuides.Count - 1;
            _draggingHGuide  = false;
            _guideDragIsNew  = true;
            _guideDragStart  = wx;
            _guidePressWorld = ScreenToWorldX(px);
            _guideGrab       = 0f;
            e.Pointer.Capture(this);
            OnGuideAdded();
            return;
        }

        // Click near existing guide ΓåÆ drag it. Skipped while guides are hidden — there's
        // nothing on screen to target, so a click here falls through to shape drag/select.
        if (_showUserGuides)
        {
            const float hitPx = 4f;
            for (int i = 0; i < _hGuides.Count; i++)
            {
                if (MathF.Abs(py - WorldToScreenY(_hGuides[i])) < hitPx)
                {
                    _draggedGuideIdx = i;
                    _draggingHGuide  = true;
                    _guideDragIsNew  = false;
                    _guideDragStart  = _hGuides[i];
                    _guidePressWorld = ScreenToWorldY(py);
                    _guideGrab       = _guidePressWorld - _guideDragStart;
                    e.Pointer.Capture(this);
                    return;
                }
            }
            for (int i = 0; i < _vGuides.Count; i++)
            {
                if (MathF.Abs(px - WorldToScreenX(_vGuides[i])) < hitPx)
                {
                    _draggedGuideIdx = i;
                    _draggingHGuide  = false;
                    _guideDragIsNew  = false;
                    _guideDragStart  = _vGuides[i];
                    _guidePressWorld = ScreenToWorldX(px);
                    _guideGrab       = _guidePressWorld - _guideDragStart;
                    e.Pointer.Capture(this);
                    return;
                }
            }
        }

        // A sequence tab's composite: a press grabs a track's sprite, or does nothing on empty space.
        if (TrySelectTrackAt(pos)) return;

        // No guide hit — try to drag a shape (or just select one).

        // Ctrl/Cmd+click toggles the shape under the pointer in or out of the selection (#1821).
        // Shift stays the axis lock, so it is not part of this gesture.
        if (props.IsLeftButtonPressed
            && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            && !IsGroupPreviewActive)
        {
            if (HitTestShape(px, py) is { } toggled) ToggleShapeSelection(toggled);
            return;
        }

        // The selected polygon's vertex and edge-midpoint handles come first.
        if (TryBeginPolygonVertexGesture(px, py))
        {
            if (_draggingVertexPolygon is not null) e.Pointer.Capture(this);
            return;
        }

        // Check resize handles on the selected shape first.
        var handleKind = HitTestShapeHandle(px, py);
        if (handleKind != HandleKind.None)
        {
            var sel = (ShapeSave)_selectedState!.SelectedShape!;
            _draggingShape   = sel;
            _shapeDragAnchor = pos;
            if (sel is AARectSave dhr)
            {
                _shapeDragStartX      = dhr.X;
                _shapeDragStartY      = dhr.Y;
                _shapeDragStartScaleX = dhr.ScaleX;
                _shapeDragStartScaleY = dhr.ScaleY;
            }
            else if (sel is CircleSave dhc)
            {
                _shapeDragStartX      = dhc.X;
                _shapeDragStartY      = dhc.Y;
                _shapeDragStartScaleX = dhc.Radius;
                _shapeDragStartScaleY = 0f;
            }
            _shapeResizeHandle = handleKind;
            e.Pointer.Capture(this);
            return;
        }
        var hitShape = HitTestPressedShape(px, py);
        _hoverShape = null;
        _pendingCycleShape = null;
        if (hitShape is not null)
        {
            bool moveLocked = IsShapeMoveLocked((ShapeSave)hitShape);
            // Pressing the already-selected shape where others overlap: drag it as usual, but a
            // release without moving cycles to the next shape beneath (a shape that can't be
            // dragged cycles right away).
            object? cycleTarget = ReferenceEquals(hitShape, _selectedState!.SelectedShape)
                ? ShapeClickTarget(px, py) : null;
            if (ReferenceEquals(cycleTarget, hitShape)) cycleTarget = null;
            if (cycleTarget is not null && moveLocked)
            {
                SelectShapeFromClick(cycleTarget);
                return;
            }
            _pendingCycleShape = cycleTarget;

            // Pressing one of several selected shapes keeps the selection and drags them all.
            _shapeDragCompanions = moveLocked ? null : ResolveShapeDragCompanions(hitShape);
            if (_shapeDragCompanions is null)
                SelectShapeFromClick(hitShape);
            else
                _pendingCycleShape = null;
            if (!moveLocked)
            {
                _draggingShape     = hitShape;
                _shapeDragAnchor   = pos;
                _shapeDragTraveled = false;
                _shapeDragStartX   = ((ShapeSave)hitShape).X;
                _shapeDragStartY   = ((ShapeSave)hitShape).Y;
                e.Pointer.Capture(this);
            }
            return;
        }

        // Nothing above matched — try to drag the selected frame's sprite, or (when no single
        // frame is pinned) the whole selected chain together, or (when 2+ frames are
        // multi-selected) just that subset together.
        if (ResolveSpriteDragScope(px, py) is { } scope)
        {
            if (scope.IsSingleFrame)
            {
                var frame = scope.Frames[0];
                _draggingFrame   = frame;
                _frameDragAnchor = pos;
                _frameDragStartX = frame.RelativeX;
                _frameDragStartY = frame.RelativeY;
            }
            else
            {
                BeginChainDrag(scope);
                _frameDragAnchor = pos;
            }
            e.Pointer.Capture(this);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pos = e.GetPosition(this);

        if (_isPanning)
        {
            _panX      += (float)(pos.X - _lastMousePt.X);
            _panY      += (float)(pos.Y - _lastMousePt.Y);
            ClampPan();
            _lastMousePt = pos;
            InvalidateVisual();
            RaiseViewChanged();
            return;
        }

        if (_shapeResizeHandle != HandleKind.None)
        {
            ApplyShapeResize(pos);
            InvalidateVisual();
            return;
        }

        if (_draggingVertexPolygon is not null)
        {
            var (worldX, worldY) = PointerToShapeWorld((float)pos.X, (float)pos.Y);
            PolygonVertices.Set(_draggingVertexPolygon, _draggingVertexIndex,
                FollowPointer(_vertexDragStartX, _vertexPressWorld.X, _vertexGrab.X, worldX),
                FollowPointer(_vertexDragStartY, _vertexPressWorld.Y, _vertexGrab.Y, worldY));
            InvalidateVisual();
            return;
        }

        if (_draggingShape is not null)
        {
            float om = _appState!.OffsetMultiplier * _zoom;
            float dx = (float)(pos.X - _shapeDragAnchor.X) / om;
            float dy = -(float)(pos.Y - _shapeDragAnchor.Y) / om;
            (dx, dy) = AxisLock.Apply(dx, dy, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            if (Point.Distance(pos, _shapeDragAnchor) > ShapeClickSlopPx) _shapeDragTraveled = true;
            ApplyShapeDrag(dx, dy);
            InvalidateVisual();
            return;
        }

        if (_draggingFrame is not null)
        {
            float om = _appState!.OffsetMultiplier * _zoom;
            float dx = (float)(pos.X - _frameDragAnchor.X) / om;
            float dy = -(float)(pos.Y - _frameDragAnchor.Y) / om;
            (dx, dy) = AxisLock.Apply(dx, dy, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            ApplyFrameDrag(dx, dy);
            InvalidateVisual();
            FrameLiveUpdated?.Invoke(_draggingFrame);
            return;
        }

        if (_draggingChainFrames is not null)
        {
            float om = _appState!.OffsetMultiplier * _zoom;
            float dx = (float)(pos.X - _frameDragAnchor.X) / om;
            float dy = -(float)(pos.Y - _frameDragAnchor.Y) / om;
            (dx, dy) = AxisLock.Apply(dx, dy, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            ApplyChainDrag(dx, dy);
            InvalidateVisual();
            // Param is unused by MainWindow.OnFrameLiveUpdated (only drives a display refresh),
            // so any frame in the chain satisfies the event's signature.
            FrameLiveUpdated?.Invoke(_draggingChainFrames[0]);
            return;
        }

        if (_draggedGuideIdx >= 0)
        {
            if (_draggingHGuide)
                _hGuides[_draggedGuideIdx] = FollowPointer(_guideDragStart, _guidePressWorld, _guideGrab, ScreenToWorldY((float)pos.Y));
            else
                _vGuides[_draggedGuideIdx] = FollowPointer(_guideDragStart, _guidePressWorld, _guideGrab, ScreenToWorldX((float)pos.X));
            InvalidateVisual();
        }

        UpdateHoverCursor(pos);
        UpdateHoverVertex(pos);
        UpdateHoverShape(pos);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        // Must run before base.OnPointerReleased: Control's own override raises
        // ContextRequested (opening the ContextMenu) based on this event's Handled flag
        // *during* that base call, so setting Handled afterwards would be too late.
        if (_suppressContextMenuOnRelease && e.InitialPressMouseButton == MouseButton.Right)
        {
            e.Handled = true;
            _suppressContextMenuOnRelease = false;
        }

        base.OnPointerReleased(e);

        if (_shapeResizeHandle != HandleKind.None)
        {
            CommitShapeResize();
            e.Pointer.Capture(null);
            return;
        }


        if (_draggingShape is not null)
        {
            var cycle = _pendingCycleShape;
            _pendingCycleShape = null;
            var pressed = (ShapeSave)_draggingShape;
            bool moved = _shapeDragTraveled;
            bool wasMulti = _shapeDragCompanions is not null;
            CommitShapeDrag();
            e.Pointer.Capture(null);
            if (cycle is not null && !moved)
                SelectShapeFromClick(cycle);
            // A click (no drag) on one of several selected shapes narrows the selection to it.
            else if (wasMulti && !moved)
                SelectShapeFromClick(pressed);
            return;
        }

        if (_draggingVertexPolygon is not null)
        {
            CommitPolygonVertexDrag();
            e.Pointer.Capture(null);
            return;
        }

        if (_draggingFrame is not null)
        {
            CommitFrameDrag();
            e.Pointer.Capture(null);
            return;
        }

        if (_draggingChainFrames is not null)
        {
            CommitChainDrag();
            e.Pointer.Capture(null);
            return;
        }

        if (_draggedGuideIdx >= 0)
        {
            var pos = e.GetPosition(this);
            bool outside = pos.X < 0 || pos.Y < 0 || pos.X > Bounds.Width || pos.Y > Bounds.Height;
            if (outside)
            {
                if (_draggingHGuide)
                    _hGuides.RemoveAt(_draggedGuideIdx);
                else
                    _vGuides.RemoveAt(_draggedGuideIdx);
                GuidesChanged?.Invoke();
            }
            _draggedGuideIdx = -1;
            InvalidateVisual();
            UpdateHoverCursor(pos);
        }

        _isPanning = false;
        PanChanged?.Invoke(_panX, _panY);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Cursor = Cursor.Default;
        if (_hoverVertexIndex >= 0 || _hoverShape is not null)
        {
            _hoverVertexIndex = -1;
            _hoverShape = null;
            NotifyActiveVertex();
            InvalidateVisual();
        }
    }

    // -- Inner types -----------------------------------------------------------

    internal enum PreviewShapeKind { Rect, Circle, Polygon }

    /// <summary>
    /// Immutable snapshot of a single collision shape, safe to pass to the render thread.
    /// <para>For <see cref="PreviewShapeKind.Rect"/>: Param1=ScaleX, Param2=ScaleY.</para>
    /// <para>For <see cref="PreviewShapeKind.Circle"/>: Param1=Radius, Param2=0.</para>
    /// <para>For <see cref="PreviewShapeKind.Polygon"/>: X/Y is the origin and <see cref="Points"/>
    /// holds the vertices as x,y pairs relative to it (closing point excluded).</para>
    /// </summary>
    internal record PreviewShapeInfo(
        PreviewShapeKind Kind,
        float X, float Y,
        float Param1, float Param2,
        bool IsSelected,
        bool IsPendingCut = false,
        // A selected shape of a locked chain, or one whose keyframe is off, still shows the gold highlight via
        // IsSelected -- only the handles (implying they can be dragged) are suppressed (#1032 follow-up, #2167).
        bool HandlesLocked = false,
        float[]? Points = null,
        bool IsClosed = true,
        bool IsSelfIntersecting = false,
        // Polygon vertex drawn enlarged: the one being dragged, else hovered, else focused in the inspector.
        int HighlightedVertex = -1,
        // Extra screen pixels per side on HighlightedVertex while its inspector-focus reveal plays.
        float HighlightInflation = 0f,
        // The shape a click would select (light-blue preview outline).
        bool IsHovered = false,
        // A rectangle axis set by a design token (#2255): its edge handles, and every corner, are not drawn.
        bool HandlesLockedX = false,
        bool HandlesLockedY = false);

    private record RenderSnapshot(
        AnimationFrameSave? Frame,
        AnimationFrameSave? OnionFrame,
        float  Zoom,
        float  PanX, float PanY,
        bool   ShowOrigin,
        bool   ShowUserGuides,
        bool   ShowBoundingBox,
        string? TexturePath,
        string? OnionTexturePath,
        float  Width, float Height,
        float  OffsetMultiplier,
        float[] HGuides,
        float[] VGuides,
        int    DraggedGuideIdx,
        bool   DraggingHGuide,
        PreviewShapeInfo[] Shapes,
        // Display-frame offset, already glided by the stored curves (see ResolveFrameSample).
        float  FrameOffsetX, float FrameOffsetY,
        // Sticky per-channel color for the live frame: an omitted channel holds whatever an earlier
        // frame last set, matching runtime, rather than resetting each frame.
        ResolvedFrameColor FrameColor,
        // Offset, scale and color the onion frame shows at its start, glided by the stored curves (see OnionSample).
        KeyframeSample Onion,
        // Multi-select group preview (#576): when non-empty, RenderSkCore draws these back-to-front
        // INSTEAD of Frame/OnionFrame. Empty for the ordinary single-selection render path.
        PreviewLayer[] GroupLayers,
        // Logical-to-device scale (display scaling) used to snap the sprite to whole device pixels.
        float RenderScaling,
        // Mid-flip squash/stretch for Frame (see FlipTransition); null when it is not animating.
        (float a, float b, float c, float d)? FrameFlipMatrix = null,
        // Display-frame scale (#2314), already glided by the stored curves.
        float FrameScaleX = 1f, float FrameScaleY = 1f);

    /// <summary>One composited chain in a multi-select group preview (#576) — its current frame,
    /// resolved texture path, and its own resting RelativeX/Y offset and effective color.</summary>
    private record PreviewLayer(
        AnimationFrameSave Frame, string? TexturePath, float OffsetX, float OffsetY, ResolvedFrameColor Color,
        float ScaleX = 1f, float ScaleY = 1f);

    /// <summary>
    /// Resolves a frame's sticky effective color within its chain. Returns an all-unset result
    /// when the frame isn't part of <paramref name="chain"/> (e.g. no selection).
    /// </summary>
    internal static ResolvedFrameColor ResolveColor(AnimationChainSave? chain, AnimationFrameSave? frame)
    {
        if (chain is null || frame is null) return default;
        int idx = chain.Frames.IndexOf(frame);
        return idx < 0 ? default : EffectiveFrameColor.Resolve(chain.Frames, idx);
    }

    // -- Shared SkiaSharp rendering (used by both live and off-screen paths) --

    // Outline through the vertices; (originX, originY) is the polygon origin in screen space.
    private static SKPath BuildPolygonPath(PreviewShapeInfo sh, float originX, float originY, float om)
    {
        using var builder = new SKPathBuilder();
        var pts = sh.Points ?? Array.Empty<float>();
        for (int i = 0; i + 1 < pts.Length; i += 2)
        {
            float x = originX + pts[i] * om;
            float y = originY - pts[i + 1] * om;
            if (i == 0) builder.MoveTo(x, y);
            else builder.LineTo(x, y);
        }
        if (sh.IsClosed) builder.Close();
        return builder.Detach();
    }

    // Normal shapes first, then selected, then hovered, so the shape being edited isn't buried
    // under its neighbors' outlines. Stable within a tier.
    internal static PreviewShapeInfo[] ShapeDrawOrder(PreviewShapeInfo[] shapes) =>
        shapes.OrderBy(sh => sh.IsHovered ? 2 : sh.IsSelected ? 1 : 0).ToArray();

    /// <summary>Draws collision shapes as the preview does: <paramref name="cx"/>, <paramref name="cy"/> is the entity origin on the canvas, <paramref name="om"/> the pixels per offset unit.</summary>
    internal static void DrawShapes(SKCanvas canvas, PreviewShapeInfo[] shapes, float cx, float cy, float om)
    {
        using var shapePaint   = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, IsAntialias = true };
        using var selectedPaint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 2f,   IsAntialias = true };

        foreach (var sh in ShapeDrawOrder(shapes))
        {
            var paint = sh.IsSelected || sh.IsHovered ? selectedPaint : shapePaint;
            paint.Color = sh.IsSelected
                ? EditorColors.SelectedShape
                : sh.IsHovered ? EditorColors.HoveredShape : EditorColors.Shape;

            // Shape coords: X right, Y up (FRB convention); negate Y for screen
            float sx = cx + sh.X * om;
            float sy = cy - sh.Y * om;

            if (sh.Kind == PreviewShapeKind.Polygon)
            {
                // A self-intersecting outline breaks the runtime's collision, so it is drawn in
                // red whether or not it is selected.
                if (sh.IsSelfIntersecting)
                    paint.Color = EditorColors.InvalidShape;
                using var path = BuildPolygonPath(sh, sx, sy, om);
                canvas.DrawPath(path, paint);
                if (sh.IsSelected)
                    DrawPolygonOrigin(canvas, sx, sy);
                if (sh.IsSelected && !sh.HandlesLocked)
                    DrawPolygonHandles(canvas, sh, sx, sy, om);
            }
            else if (sh.Kind == PreviewShapeKind.Rect)
            {
                float hw = sh.Param1 * om;
                float hh = sh.Param2 * om;
                if (sh.IsSelected && !sh.HandlesLocked)
                    DrawShapeHandles(canvas, sx - hw, sy - hh, sx + hw, sy + hh, (sh.HandlesLockedX, sh.HandlesLockedY));
                canvas.DrawRect(new SKRect(sx - hw, sy - hh, sx + hw, sy + hh), paint);
            }
            else
            {
                float sr = sh.Param1 * om;
                if (sh.IsSelected)
                {
                    // Draw the bounding square outline for the circle so handles have context.
                    using var boxPaint = new SKPaint
                    {
                        Color       = EditorColors.SelectedShapeBounds,
                        Style       = SKPaintStyle.Stroke,
                        StrokeWidth = 1f,
                        PathEffect  = SKPathEffect.CreateDash(new float[] { 4f, 4f }, 0f),
                    };
                    if (!sh.HandlesLocked)
                        DrawShapeHandles(canvas, sx - sr, sy - sr, sx + sr, sy + sr);
                    canvas.DrawRect(new SKRect(sx - sr, sy - sr, sx + sr, sy + sr), boxPaint);
                }
                canvas.DrawCircle(sx, sy, sh.Param1 * om, paint);
            }

            if (sh.IsPendingCut)
            {
                using var cutPaint = new SKPaint
                {
                    Color = EditorColors.PendingCut,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 2f,
                    IsAntialias = true,
                    PathEffect = SKPathEffect.CreateDash(new float[] { 6f, 4f }, 0f),
                };
                if (sh.Kind == PreviewShapeKind.Polygon)
                {
                    using var cutPath = BuildPolygonPath(sh, sx, sy, om);
                    canvas.DrawPath(cutPath, cutPaint);
                }
                else if (sh.Kind == PreviewShapeKind.Rect)
                {
                    float hw = sh.Param1 * om;
                    float hh = sh.Param2 * om;
                    canvas.DrawRect(new SKRect(sx - hw, sy - hh, sx + hw, sy + hh), cutPaint);
                }
                else
                    canvas.DrawCircle(sx, sy, sh.Param1 * om, cutPaint);
            }
        }
    }

    // Small "+" at the polygon's X/Y, which its vertices are relative to (#1352). A fixed screen
    // size and a dark underlay so it reads at any zoom and over any texture.
    private static void DrawPolygonOrigin(SKCanvas canvas, float x, float y)
    {
        const float arm = 6f;
        using var underlay = new SKPaint { Color = EditorColors.PolygonOriginUnderlay, Style = SKPaintStyle.Stroke, StrokeWidth = 3f };
        using var cross    = new SKPaint { Color = EditorColors.PolygonOrigin, Style = SKPaintStyle.Stroke, StrokeWidth = 1f };
        foreach (var paint in new[] { underlay, cross })
        {
            canvas.DrawLine(x - arm, y, x + arm, y, paint);
            canvas.DrawLine(x, y - arm, x, y + arm, paint);
        }
    }

    // Filled squares on the vertices; hollow dots on the edge midpoints (press one to add a vertex).
    private static void DrawPolygonHandles(SKCanvas canvas, PreviewShapeInfo sh, float originX, float originY, float om)
    {
        var pts = sh.Points ?? Array.Empty<float>();
        int n = pts.Length / 2;
        using var vertexFill = new SKPaint { Color = EditorColors.PolygonVertex, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var vertexEdge = new SKPaint { Color = EditorColors.PolygonVertexEdge, Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };
        using var midpoint   = new SKPaint { Color = EditorColors.PolygonMidpoint, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, IsAntialias = true };
        const float half = 3.5f;
        const float highlightHalf = 5.5f;

        int edges = sh.IsClosed ? n : n - 1;
        for (int i = 0; i < edges; i++)
        {
            int j = (i + 1) % n;
            float mx = originX + (pts[i * 2] + pts[j * 2]) / 2f * om;
            float my = originY - (pts[i * 2 + 1] + pts[j * 2 + 1]) / 2f * om;
            canvas.DrawCircle(mx, my, 3f, midpoint);
        }
        for (int i = 0; i < n; i++)
        {
            bool highlighted = i == sh.HighlightedVertex;
            float x = originX + pts[i * 2] * om;
            float y = originY - pts[i * 2 + 1] * om;
            float h = highlighted ? highlightHalf + sh.HighlightInflation : half;
            var rect = new SKRect(x - h, y - h, x + h, y + h);
            vertexFill.Color = highlighted ? EditorColors.PolygonVertexHighlight : EditorColors.PolygonVertex;
            canvas.DrawRect(rect, vertexFill);
            canvas.DrawRect(rect, vertexEdge);
        }
    }

    private static void RenderSkCore(
        SKCanvas canvas, RenderSnapshot s, Dictionary<string, SKImage?> cache, CanvasPalette palette,
        GRContext? gpu = null)
    {
        canvas.Clear(palette.Background);

        // Content origin is shifted so the ruler strips sit at the left/top edges
        float cx = (s.Width  - RulerSize) / 2f + RulerSize + s.PanX;
        float cy = (s.Height - RulerSize) / 2f + RulerSize + s.PanY;

        // Clip content/guide drawing to the non-ruler area.
        canvas.Save();
        canvas.ClipRect(new SKRect(RulerSize, RulerSize, s.Width, s.Height));

        if (s.GroupLayers.Length > 0)
        {
            // Multi-select group preview (#576): draw every selected chain's current frame
            // back-to-front, each at its own resting offset — no onion skin in this mode.
            foreach (var layer in s.GroupLayers)
            {
                if (layer.TexturePath is null ||
                    !cache.TryGetValue(layer.TexturePath, out var limg) || limg is null)
                    continue;

                float lcx = cx + layer.OffsetX * s.OffsetMultiplier * s.Zoom;
                float lcy = cy - layer.OffsetY * s.OffsetMultiplier * s.Zoom;
                DrawFrameCore(canvas, layer.Frame, layer.Color, limg, lcx, lcy, s.Zoom, alpha: 1.0f, showOutline: s.ShowBoundingBox, s.RenderScaling, gpu,
                    scaleX: layer.ScaleX, scaleY: layer.ScaleY);
            }
        }
        else
        {
            if (s.OnionFrame is not null &&
                s.OnionTexturePath is not null &&
                cache.TryGetValue(s.OnionTexturePath, out var onionImg) && onionImg is not null)
            {
                float ocx = cx + s.Onion.OffsetX * s.OffsetMultiplier * s.Zoom;
                float ocy = cy - s.Onion.OffsetY * s.OffsetMultiplier * s.Zoom;
                DrawFrameCore(canvas, s.OnionFrame, s.Onion.Color, onionImg, ocx, ocy, s.Zoom, alpha: 0.4f, showOutline: s.ShowBoundingBox, s.RenderScaling, gpu,
                    scaleX: s.Onion.ScaleX, scaleY: s.Onion.ScaleY);
            }

            if (s.Frame is not null &&
                s.TexturePath is not null &&
                cache.TryGetValue(s.TexturePath, out var img) && img is not null)
            {
                float fcx = cx + s.FrameOffsetX * s.OffsetMultiplier * s.Zoom;
                float fcy = cy - s.FrameOffsetY * s.OffsetMultiplier * s.Zoom;
                DrawFrameCore(canvas, s.Frame, s.FrameColor, img, fcx, fcy, s.Zoom, alpha: 1.0f, showOutline: s.ShowBoundingBox, s.RenderScaling, gpu, s.FrameFlipMatrix,
                    s.FrameScaleX, s.FrameScaleY);
            }
        }

        // Origin crosshair (toggled by ShowOrigin)
        if (s.ShowOrigin)
        {
            using var gp = new SKPaint
            {
                Color       = EditorColors.PreviewOriginAxes,
                StrokeWidth = 1f,
                IsAntialias = false
            };
            canvas.DrawLine(cx, RulerSize, cx,       s.Height, gp);
            canvas.DrawLine(RulerSize, cy, s.Width,  cy,       gp);
        }

        // User-created guide lines
        if (s.ShowUserGuides && (s.HGuides.Length > 0 || s.VGuides.Length > 0))
        {
            using var guidePaint = new SKPaint
            {
                Color       = palette.GuideLine.WithAlpha(200),
                StrokeWidth = 1f,
                IsAntialias = false
            };
            foreach (float wy in s.HGuides)
            {
                float sy = cy + wy * s.Zoom;
                if (sy >= RulerSize && sy <= s.Height)
                    canvas.DrawLine(RulerSize, sy, s.Width, sy, guidePaint);
            }
            foreach (float wx in s.VGuides)
            {
                float sx = cx + wx * s.Zoom;
                if (sx >= RulerSize && sx <= s.Width)
                    canvas.DrawLine(sx, RulerSize, sx, s.Height, guidePaint);
            }
        }

        // Collision shapes (AxisAlignedRectangles, Circles and Polygons).
        DrawShapes(canvas, s.Shapes, cx, cy, s.OffsetMultiplier * s.Zoom);

        // Dragged guide value label - drawn last so it stays on top of shapes.
        if (s.ShowUserGuides && s.DraggedGuideIdx >= 0)
        {
            using var dragLabelFont = new SKFont { Size = 11f };
            using var dragLabelPaint = new SKPaint
            {
                Color       = palette.GuideLine.WithAlpha(230),
                IsAntialias = true
            };
            const float lMargin = 4f;
            const float lHeight = 13f; // approximate text height at TextSize=11

            if (s.DraggingHGuide && s.DraggedGuideIdx < s.HGuides.Length)
            {
                float wy = s.HGuides[s.DraggedGuideIdx];
                float sy = cy + wy * s.Zoom;
                if (sy >= RulerSize && sy <= s.Height)
                {
                    float baseline = Math.Clamp(sy - 2f, RulerSize + lHeight, s.Height - lMargin);
                    canvas.DrawText(FormatGuideLabel(true, wy), RulerSize + lMargin, baseline, SKTextAlign.Left, dragLabelFont, dragLabelPaint);
                }
            }
            else if (!s.DraggingHGuide && s.DraggedGuideIdx < s.VGuides.Length)
            {
                float wx = s.VGuides[s.DraggedGuideIdx];
                float sx = cx + wx * s.Zoom;
                if (sx >= RulerSize && sx <= s.Width)
                {
                    float lx = Math.Clamp(sx + lMargin, RulerSize + lMargin, s.Width - 50f);
                    canvas.DrawText(FormatGuideLabel(false, wx), lx, RulerSize + lHeight, SKTextAlign.Left, dragLabelFont, dragLabelPaint);
                }
            }
        }

        canvas.Restore(); // end content clip

        // Ruler strips.
        using var rulerBg = new SKPaint { Color = palette.RulerBackground };
        canvas.DrawRect(new SKRect(0,         0, s.Width, RulerSize), rulerBg);   // top
        canvas.DrawRect(new SKRect(0, RulerSize, RulerSize, s.Height), rulerBg);  // left
        canvas.DrawRect(new SKRect(0,         0, RulerSize, RulerSize), rulerBg); // corner

        using var tickPaint = new SKPaint
        {
            Color       = palette.RulerTick,
            StrokeWidth = 1f,
            IsAntialias = false
        };
        using var labelFont = new SKFont { Size = 8f };
        using var labelPaint = new SKPaint
        {
            Color    = palette.RulerLabel,
            IsAntialias = true
        };

        float majorStep = GetRulerStep(s.Zoom);
        float minorStep = majorStep / 5f;

        // Top (horizontal) ruler - ticks at world-X positions.
        float wxStart = (RulerSize - cx) / s.Zoom;
        float wxEnd   = (s.Width  - cx) / s.Zoom;
        for (float wx = MathF.Floor(wxStart / minorStep) * minorStep; wx <= wxEnd; wx += minorStep)
        {
            float sx = cx + wx * s.Zoom;
            if (sx < RulerSize || sx > s.Width) continue;
            bool isMajor = IsMajorTick(wx, majorStep, minorStep);
            float tickH = isMajor ? RulerSize * 0.55f : RulerSize * 0.30f;
            canvas.DrawLine(sx, RulerSize - tickH, sx, RulerSize, tickPaint);
            if (isMajor)
                canvas.DrawText(FormatRulerLabel(majorStep, wx), sx + 1f, RulerSize - tickH - 1f, SKTextAlign.Left, labelFont, labelPaint);
        }

        // Left (vertical) ruler - ticks at world-Y positions.
        float wyStart = (RulerSize - cy) / s.Zoom;
        float wyEnd   = (s.Height  - cy) / s.Zoom;
        for (float wy = MathF.Floor(wyStart / minorStep) * minorStep; wy <= wyEnd; wy += minorStep)
        {
            float sy = cy + wy * s.Zoom;
            if (sy < RulerSize || sy > s.Height) continue;
            bool isMajor = IsMajorTick(wy, majorStep, minorStep);
            float tickW = isMajor ? RulerSize * 0.55f : RulerSize * 0.30f;
            canvas.DrawLine(RulerSize - tickW, sy, RulerSize, sy, tickPaint);
            if (isMajor)
            {
                canvas.Save();
                canvas.Translate(RulerSize - tickW - 1f, sy);
                canvas.RotateDegrees(-90f);
                canvas.DrawText(FormatRulerLabel(majorStep, wy), 0f, 0f, SKTextAlign.Left, labelFont, labelPaint);
                canvas.Restore();
            }
        }

        // Draw guide value labels on the ruler edge
        if (s.ShowUserGuides)
        {
            using var guideTickPaint = new SKPaint
            {
                Color       = palette.GuideLine.WithAlpha(200),
                StrokeWidth = 1f,
                IsAntialias = false
            };
            foreach (float wy in s.HGuides)
            {
                float sy = cy + wy * s.Zoom;
                if (sy >= RulerSize && sy <= s.Height)
                    canvas.DrawLine(0, sy, RulerSize, sy, guideTickPaint);
            }
            foreach (float wx in s.VGuides)
            {
                float sx = cx + wx * s.Zoom;
                if (sx >= RulerSize && sx <= s.Width)
                    canvas.DrawLine(sx, 0, sx, RulerSize, guideTickPaint);
            }
        }

        // Ruler border lines
        using var borderPaint = new SKPaint { Color = palette.RulerBorder, StrokeWidth = 1f };
        canvas.DrawLine(RulerSize, 0, RulerSize, s.Height, borderPaint);
        canvas.DrawLine(0, RulerSize, s.Width, RulerSize, borderPaint);
    }

    internal static bool IsMajorTick(float value, float majorStep, float minorStep)
    {
        // Use nearest-multiple distance instead of % to correctly handle negative values.
        // C# % truncates toward zero, so e.g. -3.9999998 % 2 ≈ -2 (not ≈ 0).
        float distToNearest = value - MathF.Round(value / majorStep) * majorStep;
        return MathF.Abs(distToNearest) < minorStep * 0.4f;
    }

    internal static float GetRulerStep(float zoom)
    {
        float targetWorld = 50f / zoom; // target ~50 screen px per major tick
        float[] candidates = { 0.125f, 0.25f, 0.5f, 1, 2, 5, 10, 25, 50, 100, 250, 500, 1000 };
        foreach (float c in candidates)
            if (c >= targetWorld) return c;
        return 1000f;
    }

    internal static string FormatRulerLabel(float majorStep, float worldValue) =>
        majorStep >= 1f
            ? ((int)MathF.Round(worldValue)).ToString()
            : worldValue.ToString("0.###");

    /// <summary>
    /// The whole-pixel source rect of <paramref name="frame"/>. Uses <see cref="FrameDisplayValues"/>
    /// (Math.Round) instead of plain <c>(int)</c> truncation so that a fractional region keeps stable
    /// dimensions across drag positions (preview jitter, issue #260).
    /// </summary>
    internal static (int sx, int sy, int sw, int sh) ComputeSourceRect(AnimationFrameSave frame)
    {
        int sx = FrameDisplayValues.GetPixelX(frame);
        int sy = FrameDisplayValues.GetPixelY(frame);
        int sw = FrameDisplayValues.GetPixelWidth(frame);
        int sh = FrameDisplayValues.GetPixelHeight(frame);
        return (sx, sy, sw, sh);
    }

    /// <summary>The whole-pixel size <paramref name="frame"/> is drawn at before zoom.</summary>
    internal static (int Width, int Height) ComputeDisplayedSize(AnimationFrameSave frame)
    {
        var (_, _, sw, sh) = ComputeSourceRect(frame);
        return FrameDisplayValues.DisplayedSize(frame, sw, sh);
    }

    /// <summary>
    /// The screen rect <paramref name="frame"/>'s sprite covers when centred on (<paramref name="cx"/>, <paramref name="cy"/>): its
    /// <see cref="FrameScale.Footprint"/> (flip and frame scale) times <paramref name="zoom"/>. <see cref="DrawFrameCore"/> outlines this
    /// rect and every preview sprite hit test uses it, so what is drawn and what is clicked cannot drift apart.
    /// </summary>
    internal static SKRect ComputeSpriteRect(AnimationFrameSave frame, float cx, float cy, float zoom, FrameScale scale)
    {
        var (_, _, sw, sh) = ComputeSourceRect(frame);
        var (width, height) = scale.Footprint(frame, sw, sh);
        float dw = width * zoom, dh = height * zoom;
        return SKRect.Create(cx - dw / 2, cy - dh / 2, dw, dh);
    }

    /// <param name="scaleX">The frame's (glided) horizontal scale (#2314), applied around (<paramref name="cx"/>, <paramref name="cy"/>) on top of <paramref name="zoom"/>.</param>
    /// <param name="scaleY">The frame's (glided) vertical scale, see <paramref name="scaleX"/>.</param>
    internal static void DrawFrameCore(
        SKCanvas canvas, AnimationFrameSave frame, ResolvedFrameColor color, SKImage img,
        float cx, float cy, float zoom, float alpha, bool showOutline = true, float? snapRenderScaling = null,
        GRContext? gpuContext = null, (float a, float b, float c, float d)? flipMatrixOverride = null,
        float scaleX = 1f, float scaleY = 1f)
    {
        var (sx, sy, sw, sh) = ComputeSourceRect(frame);

        var src = SKRectI.Create(sx, sy, sw, sh);
        float dw = sw * zoom;
        float dh = sh * zoom;
        bool frameScaled = scaleX != 1f || scaleY != 1f;
        // Live preview only (export passes null and keeps exact placement): the sprite is centred on
        // a panel whose size changes, so snap the on-screen footprint to whole device pixels or a
        // 1 px resize sizzles it. A diagonal flip transposes the footprint. A scaled frame has no
        // whole-pixel footprint to keep, so it is not snapped.
        if (snapRenderScaling is { } scale && !frameScaled)
        {
            bool transposed = frame.FlipDiagonal;
            (cx, cy) = CanvasTransform.SnapCenterForPointSampling(
                cx, cy, transposed ? dh : dw, transposed ? dw : dh, zoom, scale);
        }
        // The frame scale is a world-axis scale around the frame's center, outside the flip (the runtime's order).
        var frameScale = SKMatrix.CreateScale(scaleX, scaleY, cx, cy);
        float drawnZoom = zoom * Math.Min(Math.Abs(scaleX), Math.Abs(scaleY));
        float dx = cx - dw / 2;
        float dy = cy - dh / 2;
        var dst = SKRect.Create(dx, dy, dw, dh);

        using var paint = new SKPaint
        {
            // Sticky effective alpha previews as opacity (reference render); an omitted channel holds
            // the last set value, matching runtime. Runtimes apply it however they choose.
            Color = new SKColor(255, 255, 255, FramePreviewOpacity.Resolve(color.Alpha, alpha))
        };
        // Reference render of the frame's sticky effective color operation; runtimes apply it however they choose.
        using var colorFilter = FrameColorFilter.Create(color.Operation, color.Red, color.Green, color.Blue);
        if (colorFilter is not null)
            paint.ColorFilter = colorFilter;
        var sampling = drawnZoom >= 1
            ? new SKSamplingOptions(SKFilterMode.Nearest)
            : new SKSamplingOptions(SKFilterMode.Linear);

        if (frameScaled)
        {
            canvas.Save();
            canvas.Concat(in frameScale);
        }

        bool flip = flipMatrixOverride is not null
            || FlipScaleCalculator.IsFlipped(frame.FlipHorizontal, frame.FlipVertical, frame.FlipDiagonal);
        SKMatrix matrix = SKMatrix.Identity;
        if (flip)
        {
            canvas.Save();
            matrix = flipMatrixOverride is { } m
                ? ComputeFlipMatrix(m, cx, cy)
                : ComputeFlipMatrix(frame.FlipHorizontal, frame.FlipVertical, frame.FlipDiagonal, cx, cy);
            canvas.Concat(in matrix);
        }

        // img is a cached, immutable SKImage owned by ThumbnailService — drawn directly, NOT
        // rebuilt from the source bitmap here. Rebuilding it per frame was a full-atlas copy +
        // GPU re-upload (67 MB/frame for a 4096² sheet), the #514 preview-framerate bottleneck.
        // Below 1x the draw is bilinear, and SkiaSharp's DrawImage has no strict source-rect
        // constraint, so sampling past the source rect pulls in the neighbouring frames on the
        // sheet. Copy the frame 1:1 into its own exact-size image first: a standalone image clamps
        // at its edge. Nothing is cached, so there is nothing to invalidate. On the GPU path the
        // copy is a GPU render target, so the frame never round-trips through CPU memory; with no
        // GPU context (headless tests, export, software rendering) it falls back to a raster surface.
        if (drawnZoom < 1 && sw > 0 && sh > 0)
        {
            var info = new SKImageInfo(sw, sh);
            using var surface = (gpuContext is null ? null : SKSurface.Create(gpuContext, budgeted: true, info))
                                ?? SKSurface.Create(info);
            surface.Canvas.DrawImage(img, src, SKRect.Create(sw, sh), new SKSamplingOptions(SKFilterMode.Nearest));
            using var frameImage = surface.Snapshot();
            canvas.DrawImage(frameImage, dst, sampling, paint);
        }
        else
            canvas.DrawImage(img, src, dst, sampling, paint);

        if (flip) canvas.Restore();
        if (frameScaled) canvas.Restore();

        if (!showOutline) return;

        using var op = new SKPaint
        {
            Color       = EditorColors.FrameBoundingBox.WithAlpha((byte)(200 * alpha)),
            StrokeWidth = 1f,
            IsStroke    = true
        };

        if (flipMatrixOverride is not null)
        {
            // Mid-flip the outline follows the squashing sprite. Its corners are mapped by hand so
            // the 1 px stroke keeps its width instead of being squashed with the canvas.
            var outlineMatrix = frameScale.PreConcat(matrix);
            var corners = new[]
            {
                outlineMatrix.MapPoint(dst.Left, dst.Top), outlineMatrix.MapPoint(dst.Right, dst.Top),
                outlineMatrix.MapPoint(dst.Right, dst.Bottom), outlineMatrix.MapPoint(dst.Left, dst.Bottom),
            };
            for (int i = 0; i < corners.Length; i++)
                canvas.DrawLine(corners[i], corners[(i + 1) % corners.Length], op);
            return;
        }

        // Drawn unscaled at the scaled footprint, so its 1 px stroke keeps its width; the hit tests use the same rect.
        canvas.DrawRect(ComputeSpriteRect(frame, cx, cy, zoom, new FrameScale(scaleX, scaleY)), op);
    }

    /// <summary>
    /// Builds the pivoted flip transform for <see cref="DrawFrameCore"/>: a general 2x2 affine
    /// map (diagonal transposes axes, H/V mirror) pivoted on (<paramref name="cx"/>,
    /// <paramref name="cy"/>) — output = M*(point - pivot) + pivot. Plain <c>canvas.Scale</c>
    /// can't express the diagonal case (off-diagonal coefficients), so the matrix is built
    /// directly. Exposed (internal) for unit testing via <c>SKMatrix.MapPoint</c>.
    /// </summary>
    internal static SKMatrix ComputeFlipMatrix(bool flipHorizontal, bool flipVertical, bool flipDiagonal, float cx, float cy) =>
        ComputeFlipMatrix(FlipScaleCalculator.ComputeMatrix(flipHorizontal, flipVertical, flipDiagonal), cx, cy);

    /// <summary>The pivoted transform for a 2x2 matrix that is already resolved (a mid-flip blend).</summary>
    internal static SKMatrix ComputeFlipMatrix((float a, float b, float c, float d) m, float cx, float cy) =>
        new SKMatrix(m.a, m.b, cx - m.a * cx - m.b * cy, m.c, m.d, cy - m.c * cx - m.d * cy, 0, 0, 1);

    /// <summary>
    /// Draws the 8 resize handles (white fill + DodgerBlue stroke) outside the bounding box
    /// defined by <paramref name="left"/>, <paramref name="top"/>, <paramref name="right"/>,
    /// <paramref name="bottom"/>. All coordinates are in screen space.
    /// </summary>
    private static void DrawShapeHandles(SKCanvas canvas, float left, float top, float right, float bottom, (bool X, bool Y) locked = default)
    {
        const float Hs = 5f; // half the handle square side length
        float cx = (left + right)   / 2f;
        float cy = (top  + bottom)  / 2f;

        (float x, float y, HandleKind kind)[] pts =
        {
            (left  - Hs, top    - Hs, HandleKind.TopLeft), (cx, top    - Hs, HandleKind.TopCenter), (right + Hs, top    - Hs, HandleKind.TopRight),
            (left  - Hs, cy, HandleKind.MidLeft),                                                    (right + Hs, cy, HandleKind.MidRight),
            (left  - Hs, bottom + Hs, HandleKind.BotLeft), (cx, bottom + Hs, HandleKind.BotCenter), (right + Hs, bottom + Hs, HandleKind.BotRight),
        };

        using var fill   = new SKPaint { Color = EditorColors.HandleFill,   Style = SKPaintStyle.Fill };
        using var stroke = new SKPaint { Color = EditorColors.HandleStroke, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };

        foreach (var (hx, hy, kind) in pts)
        {
            if (!IsHandleShown(kind, locked)) continue;
            var hr = new SKRect(hx - Hs, hy - Hs, hx + Hs, hy + Hs);
            canvas.DrawRect(hr, fill);
            canvas.DrawRect(hr, stroke);
        }
    }

    private sealed class DrawOp : ICustomDrawOperation
    {
        private readonly RenderSnapshot              _snap;
        private readonly Dictionary<string, SKImage?> _cache;
        private readonly CanvasPalette                _palette;
        private readonly RollingAverage?             _drawTimes;   // non-null only when diagnostics are on

        public DrawOp(RenderSnapshot snap, Dictionary<string, SKImage?> cache, CanvasPalette palette,
            RollingAverage? drawTimes)
        {
            _snap      = snap;
            _cache     = cache;
            _palette   = palette;
            _drawTimes = drawTimes;
        }

        public Rect Bounds => new(0, 0, _snap.Width, _snap.Height);
        public bool Equals(ICustomDrawOperation? other) => false;
        public bool HitTest(Point p) => true;
        public void Dispose() { }

        public void Render(ImmediateDrawingContext ctx)
        {
            var feature = ctx.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature is null) return;
            using var lease = feature.Lease();

            DrawTimeOverlay.TimeAndDraw(lease, _drawTimes,
                canvas => PreviewControl.RenderSkCore(canvas, _snap, _cache, _palette, lease.GrContext));
        }
    }
}



