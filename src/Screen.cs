using System.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using Microsoft.Xna.Framework.Graphics;
using FlatRedBall2.Animation;
using FlatRedBall2.Collision;
using FlatRedBall2.Content;
using FlatRedBall2.Diagnostics;
using FlatRedBall2.Tiled;
using FlatRedBall2.UI;
using FlatRedBall2.Rendering;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Gum.GueDeriving;

namespace FlatRedBall2;

/// <summary>
/// Base class for a game screen — a self-contained unit of game state with its own camera,
/// content, entities, collision relationships, and rendering pipeline. Override
/// <see cref="CustomInitialize"/>, <see cref="CustomActivity"/>, and <see cref="CustomDestroy"/>
/// to build a game screen; switch between screens with <see cref="MoveToScreen{T}"/>.
/// <para>
/// The engine owns a single <see cref="FlatRedBallService.CurrentScreen"/> at a time. On screen
/// transition, the outgoing screen's <see cref="Token"/> is cancelled, its content is unloaded,
/// and its entities are destroyed before the new screen's <see cref="CustomInitialize"/> runs.
/// </para>
/// </summary>
public class Screen : ILifecycleEvents
{
    private readonly EntityManager _entityManager = new();
    private readonly CollisionSystem _collisionSystem = new();
    private readonly List<GumRenderable> _gumRenderables = new();

    /// <summary>All entities currently managed by this screen (registered via Factory or <see cref="Register"/>).</summary>
    public IReadOnlyList<Entity> Entities => _entityManager.Entities;

    /// <summary>This screen's collision relationships. Used by <see cref="Diagnostics.PerformanceMonitor"/>.</summary>
    internal CollisionSystem CollisionSystem => _collisionSystem;

    internal readonly CancellationTokenSource _cts = new();

    /// <summary>
    /// A <see cref="CancellationToken"/> that is cancelled automatically when this screen is destroyed
    /// (i.e., when <see cref="MoveToScreen{T}"/> is called). Pass this token to
    /// <see cref="TimeManager.DelaySeconds"/>, <see cref="TimeManager.DelayUntil"/>, or any other
    /// async API to ensure tasks are silently cancelled on screen transition rather than running
    /// against the new screen.
    /// </summary>
    public CancellationToken Token => _cts.Token;

    /// <summary>
    /// All cameras on this screen, in draw order. The engine creates one camera by default;
    /// add more for split-screen / multi-viewport rendering by setting each new camera's
    /// <see cref="Camera.NormalizedViewport"/>. Each camera's transform is applied to a separate
    /// draw pass per frame. Cameras inserted into this list have their <c>Screen</c> back-reference
    /// set automatically so <see cref="Camera.Add(Gum.Wireframe.GraphicalUiElement, Layer?)"/> works
    /// without further wiring.
    /// </summary>
    public IList<Camera> Cameras { get; }

    /// <summary>The first camera on this screen — the default for single-camera games. Shortcut for <c>Cameras[0]</c>.</summary>
    public Camera Camera => Cameras[0];

    private sealed class CameraList : Collection<Camera>
    {
        private readonly Screen _screen;
        public CameraList(Screen screen) { _screen = screen; }
        protected override void InsertItem(int index, Camera item)
        {
            item.Screen = _screen;
            base.InsertItem(index, item);
        }
        protected override void SetItem(int index, Camera item)
        {
            item.Screen = _screen;
            base.SetItem(index, item);
        }
        protected override void RemoveItem(int index)
        {
            if (this[index].Screen == _screen) this[index].Screen = null;
            base.RemoveItem(index);
        }
    }
    /// <summary>This screen's content loader. Unloaded automatically on screen transition.</summary>
    public ContentLoader ContentLoader { get; } = new ContentLoader();
    /// <summary>The engine that owns this screen. Injected before <see cref="CustomInitialize"/>.</summary>
    public FlatRedBallService Engine { get; internal set; } = null!;

    /// <summary>
    /// Immediate-mode visual overlay for this screen. Call draw methods each frame — objects
    /// appear for one frame and are hidden automatically the next. Resets on screen transition.
    /// </summary>
    public Overlay Overlay { get; }

    /// <summary>Constructs a new screen and its <see cref="Overlay"/>. Engine injection happens later, before <see cref="CustomInitialize"/>.</summary>
    public Screen()
    {
        Overlay = new Overlay(this);
        var cams = new CameraList(this);
        cams.Add(new Camera());
        Cameras = cams;
        ContentLoader.LiveRenderables = () => _renderList;
    }

    /// <summary>
    /// Custom rendering layers owned by this screen. Add to this list to introduce additional
    /// sort buckets (e.g. a parallax background, a HUD on top of gameplay) and pass the layer
    /// to <see cref="Add(IRenderable, Layer?)"/> when registering renderables.
    /// </summary>
    public List<Layer> Layers { get; } = new();

    /// <summary>
    /// Controls how renderables are ordered before drawing each frame.
    /// Defaults to <see cref="Rendering.SortMode.Z"/>.
    /// Set to <see cref="Rendering.SortMode.ZSecondaryParentY"/> for top-down games
    /// where entities at lower world-space Y should appear in front of entities at higher Y.
    /// </summary>
    public Rendering.SortMode SortMode { get; set; } = Rendering.SortMode.Z;

    private Layer? _layer;

    /// <summary>
    /// Default rendering layer for this screen. Setting this propagates to all existing
    /// entities, renderables, and Gum elements. New objects added after this is set
    /// inherit the layer automatically.
    /// </summary>
    public Layer? Layer
    {
        get => _layer;
        set
        {
            _layer = value;
            foreach (var entity in _entityManager.Entities)
                entity.Layer = value;
            foreach (var renderable in _renderList)
                renderable.Layer = value;
            foreach (var gum in _gumRenderables)
                gum.Layer = value;
        }
    }

    private readonly List<IRenderable> _renderList = new();
    /// <summary>All renderables registered on this screen, in insertion order. The render pass sorts a copy by Layer/Z each frame.</summary>
    public IReadOnlyList<IRenderable> RenderList => _renderList;

    /// <summary>
    /// Registers <paramref name="renderable"/> for drawing. Pass an explicit
    /// <paramref name="layer"/> to override the screen's default <see cref="Layer"/>.
    /// </summary>
    public void Add(IRenderable renderable, Layer? layer = null)
    {
        if (layer != null || Layer != null)
            renderable.Layer = layer ?? Layer;
        _renderList.Add(renderable);
    }

    /// <summary>
    /// Unregisters <paramref name="renderable"/> from drawing and, if it is a <see cref="Sprite"/>, drops it
    /// from every camera's <see cref="Camera.SnappedSprites"/>. Idempotent.
    /// </summary>
    public void Remove(IRenderable renderable)
    {
        _renderList.Remove(renderable);
        if (renderable is Sprite sprite)
        {
            for (int i = 0; i < Cameras.Count; i++)
                Cameras[i].SnappedSprites.Remove(sprite);
        }
    }

    private readonly Dictionary<Collision.TileShapes, (Action<IRenderable> Added, Action<IRenderable> Removed)> _tileShapeSync = new();

    /// <summary>
    /// Registers all tiles in <paramref name="tiles"/> for rendering and wires up future
    /// <see cref="Collision.TileShapes.AddTileAtCell"/> /
    /// <see cref="Collision.TileShapes.RemoveTileAtCell"/> /
    /// <see cref="Collision.TileShapes.AddPolygonTileAtCell"/> /
    /// <see cref="Collision.TileShapes.RemovePolygonTileAtCell"/>
    /// calls so newly added or removed tiles stay in sync automatically. Adding the same
    /// collection twice is a no-op. Undo with <see cref="Remove(Collision.TileShapes)"/>.
    /// </summary>
    public void Add(Collision.TileShapes tiles, Layer? layer = null)
    {
        if (_tileShapeSync.ContainsKey(tiles)) return;
        if (layer != null || Layer != null)
            tiles.Layer = layer ?? Layer;
        foreach (var rect in tiles.AllTiles)
            _renderList.Add(rect);
        Action<IRenderable> added = _renderList.Add;
        Action<IRenderable> removed = r => _renderList.Remove(r);
        tiles._onTileAdded += added;
        tiles._onTileRemoved += removed;
        _tileShapeSync[tiles] = (added, removed);
    }

    /// <summary>
    /// Undoes <see cref="Add(Collision.TileShapes, Layer?)"/>: drops every tile from the render
    /// list and stops tracking later tile changes. Does not touch the geometry or any
    /// <see cref="CollisionRelationship{A,B}"/> using <paramref name="tiles"/>; remove those with
    /// <see cref="RemoveCollisionRelationship{A,B}"/>. Idempotent.
    /// </summary>
    public void Remove(Collision.TileShapes tiles)
    {
        if (!_tileShapeSync.Remove(tiles, out var sync)) return;
        tiles._onTileAdded -= sync.Added;
        tiles._onTileRemoved -= sync.Removed;
        foreach (var rect in tiles.AllTiles)
            _renderList.Remove(rect);
    }

    /// <summary>
    /// Registers a manually-created entity with this screen for physics, activity, and lifecycle management.
    /// <para><b>Pick the spawn path that matches your intent:</b></para>
    /// <para>• <b>Spawning a normal game entity?</b> Use <c>Factory&lt;T&gt;.Create()</c>, not this method.
    /// Factory injects <see cref="Entity.Engine"/>, registers with the screen, and calls
    /// <see cref="Entity.CustomInitialize"/> for you. Calling <c>Register</c> on a Factory-created entity
    /// double-registers it and breaks the update loop.</para>
    /// <para>• <b>Constructing an entity by hand</b> (test scaffolding, hot-reload restoration, or any case
    /// where you need to set fields between <c>new</c> and registration)? Use <c>Register</c>. It does not
    /// call <see cref="Entity.CustomInitialize"/> — by design, so your manual setup is not clobbered. If
    /// your entity overrides <c>CustomInitialize</c> and you want it to run, invoke
    /// <c>entity.CustomInitialize()</c> yourself after <c>Register</c>.</para>
    /// <para><b>Add renderable children before calling <c>Register</c></b> if you want them on this
    /// screen's render list. <c>Register</c> walks the entity's existing children and adds any
    /// <c>IRenderable</c>s to this screen. After registration, <c>entity.Add(...)</c> routes new
    /// renderables through <c>entity.Engine.CurrentScreen</c> instead — which may not be this screen
    /// during initialization (e.g. when registering before <c>Engine.CurrentScreen</c> is set).</para>
    /// </summary>
    public void Register(Entity entity)
    {
        entity.Engine = Engine;
        entity._onDestroy = () => RemoveEntity(entity);
        _entityManager.Register(entity);
        foreach (var child in entity.Children)
        {
            if (child is IRenderable renderable)
                _renderList.Add(renderable);
        }
    }

    // Gum integration
    private readonly Dictionary<GraphicalUiElement, GumRenderable> _gumByVisual = new();

    /// <summary>
    /// Adds all visual layers of a <see cref="TileMap"/> to this screen's render list and
    /// registers the map's <see cref="TileMap.LazySpawner"/> for per-frame ticking
    /// against this screen's camera. Lazy-spawn placements registered before or after this
    /// call will fire when the camera reaches them. Also drives the map's Tiled tile animations:
    /// they advance by the TimeScale-scaled frame delta and freeze while the screen is paused.
    /// Individual layer Z values and visibility are respected. Does not add the map's generated
    /// <see cref="TileShapes"/> or any collision relationship; see <see cref="Add(Collision.TileShapes, Layer?)"/>.
    /// </summary>
    public void Add(TileMap map, Layer? layer = null)
    {
        foreach (var mapLayer in map.Layers)
            Add(mapLayer, layer);
        if (!_tileMaps.Contains(map))
            _tileMaps.Register(map);
    }

    /// <summary>
    /// Adds a single <see cref="TileMapLayer"/> to this screen's render list.
    /// Use this instead of <see cref="Add(TileMap, Layer?)"/> when you need per-layer control
    /// (e.g., assigning different layers to different FRB rendering layers).
    /// </summary>
    public void Add(TileMapLayer mapLayer, Layer? layer = null)
    {
        if (mapLayer.Renderable == null) return;
        mapLayer.Renderable.Layer = layer ?? Layer;
        _renderList.Add(mapLayer.Renderable);
    }

    /// <summary>
    /// Undoes <see cref="Add(TileMap, Layer?)"/>: the map's layers stop drawing and its lazy spawner
    /// and tile animations stop ticking. Idempotent.
    /// </summary>
    /// <remarks>
    /// Visuals only. The shapes from <see cref="TileMap.GenerateCollisionFromClass(string, string?)"/> keep drawing and
    /// colliding, and their <see cref="CollisionRelationship{A,B}"/>s stay active, until you call
    /// <see cref="Remove(Collision.TileShapes)"/> and <see cref="RemoveCollisionRelationship{A,B}"/> yourself.
    /// Entities already spawned from the map stay alive; destroy them yourself. Adding the map back
    /// restores drawing and ticking.
    /// </remarks>
    public void Remove(TileMap map)
    {
        foreach (var mapLayer in map.Layers)
            Remove(mapLayer);
        _tileMaps.Unregister(map);
    }

    /// <summary>Removes a single <see cref="TileMapLayer"/> previously added with <see cref="Add(TileMapLayer, Layer?)"/>.</summary>
    public void Remove(TileMapLayer mapLayer)
    {
        if (mapLayer.Renderable == null) return;
        _renderList.Remove(mapLayer.Renderable);
    }

    private readonly ScreenRegistry<TileMap> _tileMaps = new();
    private SpawnBounds[]? _lazySpawnRectBuffer;

    /// <summary>
    /// Adds a Gum Forms control to this screen's primary camera HUD. Equivalent to
    /// <c>Cameras[0].Add(element, layer)</c>; for split-screen, call <see cref="Camera.Add(FrameworkElement, Layer?)"/>
    /// directly on the desired camera.
    /// </summary>
    public void Add(FrameworkElement element, Layer? layer = null)
        => Cameras[0].Add(element, layer ?? Layer);

    /// <summary>
    /// Adds a Gum visual element to this screen's primary camera HUD. Equivalent to
    /// <c>Cameras[0].Add(visual, layer)</c>. For split-screen, call <see cref="Camera.Add(GraphicalUiElement, Layer?)"/>
    /// directly on the desired camera; for full-window UI shared across all cameras, use
    /// <see cref="AddOverlay(GraphicalUiElement)"/>.
    /// </summary>
    public void Add(GraphicalUiElement visual, Layer? layer = null)
        => Cameras[0].Add(visual, layer ?? Layer);

    /// <summary>Removes a Forms control. See <see cref="Remove(GraphicalUiElement)"/>.</summary>
    public void Remove(FrameworkElement element)
        => Remove(element.Visual);

    /// <summary>
    /// Removes a Gum visual added with <see cref="Add(GraphicalUiElement, Layer?)"/>,
    /// <see cref="AddOverlay(GraphicalUiElement)"/>, or <see cref="Camera.Add(GraphicalUiElement, Layer?)"/>
    /// on any camera. Idempotent: a visual that is not on this screen is ignored, so removing twice is safe.
    /// </summary>
    /// <exception cref="InvalidOperationException">The visual belongs to an entity; call <see cref="Entity.Remove(GraphicalUiElement)"/> instead.</exception>
    public void Remove(GraphicalUiElement visual)
    {
        if (_gumByVisual.TryGetValue(visual, out var renderable))
        {
            if (renderable.Parent != null)
                throw new InvalidOperationException(
                    "This Gum visual was added to an entity with Entity.Add. Remove it with entity.Remove(visual) instead.");
            renderable.OwningCamera?.Remove(visual);
        }
        _overlayRoot?.Children.Remove(visual);
    }

    // ---------- Overlay (full-window, shared across cameras) ----------

    private GraphicalUiElement? _overlayRoot;

    // OverlayRoot.Width/Height are set by FlatRedBallService.Draw each frame to back-buffer dims.
    // Gum's Width/Height setters gate on equality and trigger their own UpdateLayout when changed,
    // so no explicit UpdateLayout call or external gating is needed here.
    /// <summary>
    /// Lazily-created Gum root for the screen-level overlay. Visuals added via
    /// <see cref="AddOverlay(GraphicalUiElement)"/> are parented here and laid out
    /// against the full back-buffer dimensions, drawn in a single pass after the per-camera loop.
    /// Use this for pause menus, title cards, and other UI that should not be split per viewport.
    /// </summary>
    // HasEvents = false: see comment on Camera.UiRoot. Same rationale applies — a full-buffer
    // overlay root that absorbs the cursor would steal clicks from any UI under it.
    public GraphicalUiElement OverlayRoot => _overlayRoot ??= new ContainerRuntime { Name = "Screen.OverlayRoot", HasEvents = false };

    /// <summary>
    /// Adds a Gum visual to the screen-level overlay layer, drawn full-window after every
    /// camera's draw pass. Use for pause menus, dialog boxes, and other UI that must span
    /// the entire window in split-screen.
    /// </summary>
    public void AddOverlay(GraphicalUiElement visual)
        => OverlayRoot.Children.Add(visual);

    /// <summary>Adds a Gum Forms control to the screen-level overlay. See <see cref="AddOverlay(GraphicalUiElement)"/>.</summary>
    public void AddOverlay(FrameworkElement element)
        => AddOverlay(element.Visual);

    /// <summary>
    /// Registers an existing Gum root as a screen-level overlay without reparenting it. Unlike
    /// <see cref="AddOverlay(GraphicalUiElement)"/> (which parents a leaf visual under
    /// <see cref="OverlayRoot"/>), <paramref name="root"/> is drawn as-is — used for Gum Forms'
    /// global <c>PopupRoot</c>/<c>ModalRoot</c>, which must stay unparented for Gum's own Forms
    /// code to treat them as top-level roots.
    /// </summary>
    internal void AddOverlayRoot(GraphicalUiElement root, Layer? layer = null)
    {
        var renderable = new GumRenderable(root) { Layer = layer ?? Layer, IsOverlay = true };
        _gumRenderables.Add(renderable);
        _gumByVisual[root] = renderable;
        _renderList.Add(renderable);
    }

    /// <summary>
    /// Attaches <paramref name="managers"/> to every Gum root this screen owns — <see cref="OverlayRoot"/>,
    /// <see cref="EntityVisualsRoot"/>, and each camera's <see cref="Camera.UiRoot"/> (via
    /// <see cref="Camera.AttachManagers"/>) — so <c>EffectiveManagers</c> resolves for all UI parented
    /// under them. Called by the engine during screen activation once the managers instance exists;
    /// see <see cref="Camera.AttachManagers"/> for the list of features that silently break without it.
    /// </summary>
    internal void AttachManagers(RenderingLibrary.ISystemManagers managers)
    {
        OverlayRoot.AttachManagersOnly(managers);
        EntityVisualsRoot.AttachManagersOnly(managers);
        for (int i = 0; i < Cameras.Count; i++)
            Cameras[i].AttachManagers(managers);
    }

    /// <summary>
    /// Registers <paramref name="camera"/>'s <see cref="Camera.PopupRoot"/> and <see cref="Camera.ModalRoot"/>
    /// as owning-camera renderables so Forms popups routed to them (via
    /// <see cref="Gum.Wireframe.GraphicalUiElement.ResolvePopupRoots"/>) draw in that camera's pass —
    /// inheriting its zoom/viewport. Modal is registered after popup so it draws on top (modal is
    /// always topmost). Called by the engine after <see cref="CustomInitialize"/> so the roots draw
    /// above any HUD the screen just added.
    /// </summary>
    internal void RegisterCameraPopupRoots(Camera camera)
    {
        RegisterOwningCameraRoot(camera.PopupRoot, camera);
        RegisterOwningCameraRoot(camera.ModalRoot, camera);
    }

    private void RegisterOwningCameraRoot(GraphicalUiElement root, Camera camera)
    {
        var renderable = new GumRenderable(root) { OwningCamera = camera, Layer = Layer };
        _gumRenderables.Add(renderable);
        _gumByVisual[root] = renderable;
        _renderList.Add(renderable);
    }

    // ---------- Entity-attached visuals ----------

    private GraphicalUiElement? _entityVisualsRoot;

    /// <summary>
    /// Lazily-created Gum root that holds every entity-attached visual added via
    /// <see cref="Entity.Add(GraphicalUiElement, Layer?)"/>. Entity visuals must live under
    /// a Gum root so that Forms input dispatch, animation tick, and hot-reload can reach
    /// them — but they are world-projected, not screen-anchored UI, so they need their own
    /// root rather than sharing <see cref="Camera.UiRoot"/> (camera-scoped) or
    /// <see cref="OverlayRoot"/> (carries topmost cursor priority by design). Position-driving
    /// each frame still happens in <see cref="UI.GumRenderable"/>; this root is bookkeeping.
    /// </summary>
    // HasEvents = false: see comment on Camera.UiRoot. A full-canvas root that absorbs the
    // cursor would steal clicks from any entity-attached UI underneath.
    // RaiseChildrenEventsOutsideOfBounds = true: entity visuals sit at arbitrary canvas positions
    // (the visible canvas is OrthogonalWidth / Zoom wide, differs per camera, and is not the
    // root's size), and Gum otherwise skips children the cursor isn't inside the parent's bounds
    // for — which dropped clicks on entity-attached Forms controls once zoomed out (#1500).
    public GraphicalUiElement EntityVisualsRoot
        => _entityVisualsRoot ??= new ContainerRuntime
        {
            Name = "Screen.EntityVisualsRoot",
            HasEvents = false,
            RaiseChildrenEventsOutsideOfBounds = true,
        };

    internal void AddGumForEntity(GraphicalUiElement visual, Entity worldParent, Layer? layer)
    {
        EntityVisualsRoot.Children.Add(visual);
        var renderable = new GumRenderable(visual) { Parent = worldParent, Layer = layer };
        _gumRenderables.Add(renderable);
        _gumByVisual[visual] = renderable;
        _renderList.Add(renderable);
    }

    internal void RemoveGumForEntity(GraphicalUiElement visual)
    {
        EntityVisualsRoot.Children.Remove(visual);
        // GumInputRouting sets this per depth. Left behind, it would misplace clicks if the visual becomes HUD.
        visual.HitTestTransformMatrix = null;
        RemoveGumVisualInternal(visual);
    }

    internal void AddGumForCamera(GraphicalUiElement visual, Camera owningCamera, Layer? layer)
    {
        var batch = layer?.IsScreenSpace == true ? GumRenderBatch.ScreenSpaceInstance : GumRenderBatch.Instance;
        var renderable = new GumRenderable(visual) { OwningCamera = owningCamera, Layer = layer ?? Layer, Batch = batch };
        _gumRenderables.Add(renderable);
        _gumByVisual[visual] = renderable;
        _renderList.Add(renderable);
    }

    internal void RemoveGumForCamera(GraphicalUiElement visual) => RemoveGumVisualInternal(visual);

    private void RemoveGumVisualInternal(GraphicalUiElement visual)
    {
        if (_gumByVisual.TryGetValue(visual, out var renderable))
        {
            _gumRenderables.Remove(renderable);
            _gumByVisual.Remove(visual);
            _renderList.Remove(renderable);
        }
    }

    /// <summary>Gum visuals that need per-frame input updates. Used by FlatRedBallService.</summary>
    internal IReadOnlyList<GumRenderable> GumRenderables => _gumRenderables;

    internal void SetGumRenderableLayer(GraphicalUiElement visual, Layer? layer)
    {
        if (!_gumByVisual.TryGetValue(visual, out var renderable))
            return;
        renderable.Layer = layer;

        // Camera-owned HUD: moving to/from a screen-space Layer must reparent between UiRoot and
        // ScreenSpaceRoot and swap the batch, or the visual would keep the old root's zoom coupling.
        if (renderable.OwningCamera is Camera camera)
        {
            bool screenSpace = layer?.IsScreenSpace == true;
            var newRoot = screenSpace ? camera.ScreenSpaceRoot : camera.UiRoot;
            var oldRoot = screenSpace ? camera.UiRoot : camera.ScreenSpaceRoot;
            if (oldRoot.Children.Remove(visual))
                newRoot.Children.Add(visual);
            renderable.Batch = screenSpace ? GumRenderBatch.ScreenSpaceInstance : GumRenderBatch.Instance;
        }
    }

    // Tween list — advanced each frame, cleared on screen teardown.
    internal readonly Tweening.TweenList _tweens = new();

    /// <summary>
    /// Controls whether this screen's tweens (and its entities' tweens) advance this frame.
    /// Default <c>true</c>. Override for screen-wide tween pausing independent of
    /// <see cref="IsPaused"/> — e.g., freeze tweens during a cinematic while gameplay still runs.
    /// </summary>
    protected virtual bool ShouldAdvanceTweens => true;

    /// <summary>
    /// Cancels every tween currently owned by this screen. Each tween's value is left frozen
    /// wherever its curve was last sampled — no terminal snap to the target value, no
    /// <c>Ended</c> invocation. Matches the no-setter-fired semantics of <see cref="FlatRedBall.Glue.StateInterpolation.Tweener.Stop"/>
    /// and the auto-cleanup that runs during screen teardown. Does not touch tweens owned by
    /// individual entities — call <see cref="Entity.StopAllTweens"/> on those. Safe to call
    /// when no tweens are active.
    /// </summary>
    public void StopAllTweens() => _tweens.Clear();

    // Pause state

    /// <summary>
    /// Whether this screen is currently paused. While <c>true</c>, entity physics, entity
    /// <see cref="Entity.CustomActivity"/>, and collision processing are all suspended.
    /// <see cref="CustomActivity"/>, Gum UI, and input continue to run normally.
    /// </summary>
    /// <seealso cref="PauseThisScreen"/>
    /// <seealso cref="UnpauseThisScreen"/>
    public bool IsPaused { get; private set; }

    /// <summary>
    /// Freezes entity physics, entity <see cref="Entity.CustomActivity"/>, and collision
    /// processing. <see cref="CustomActivity"/>, Gum UI, and input remain active so
    /// pause-menu logic can still respond to player input.
    /// </summary>
    /// <seealso cref="UnpauseThisScreen"/>
    /// <seealso cref="IsPaused"/>
    public void PauseThisScreen() => IsPaused = true;

    /// <summary>
    /// Resumes a paused screen, re-enabling entity physics, entity
    /// <see cref="Entity.CustomActivity"/>, and collision processing.
    /// </summary>
    /// <seealso cref="PauseThisScreen"/>
    /// <seealso cref="IsPaused"/>
    public void UnpauseThisScreen() => IsPaused = false;

    // Display settings

    /// <summary>
    /// Override to declare this screen's preferred display configuration.
    /// <para>
    /// Camera properties (<see cref="DisplaySettings.ResizeMode"/>,
    /// <see cref="DisplaySettings.FixedAspectRatio"/>, etc.) are applied every time this screen activates,
    /// whether via <see cref="FlatRedBallService.Start{T}"/> or <see cref="MoveToScreen{T}"/>.
    /// </para>
    /// <para>
    /// Window properties (<see cref="DisplaySettings.PreferredWindowWidth"/>,
    /// <see cref="DisplaySettings.PreferredWindowHeight"/>, <see cref="DisplaySettings.AllowUserResizing"/>)
    /// are only applied when this screen is the <em>starting</em> screen. They are ignored during
    /// mid-game transitions so the window never pops or resizes while the player is playing.
    /// </para>
    /// <para>
    /// Return <c>null</c> (the default) to inherit the engine's default
    /// <see cref="FlatRedBallService.DisplaySettings"/> unchanged.
    /// </para>
    /// </summary>
    public virtual DisplaySettings? PreferredDisplaySettings => null;

    // Lifecycle

    /// <summary>Raised after <see cref="CustomInitialize"/> completes. Fired by the engine when the screen activates.</summary>
    public event Action? Initialized;

    /// <summary>Raised after each <see cref="CustomActivity"/> call.</summary>
    public event Action? Updated;

    /// <summary>Raised after <see cref="CustomDestroy"/> completes, before entities and content are torn down.</summary>
    public event Action? Destroyed;

    // Called by FlatRedBallService after screen.CustomInitialize().
    internal void InvokeInitialized() => Initialized?.Invoke();

    // Called by FlatRedBallService after CurrentScreen.CustomDestroy().
    internal void InvokeDestroyed() => Destroyed?.Invoke();

    /// <summary>
    /// Override to initialize the screen — create entities, set up factories, configure the camera,
    /// load content. Called by the engine when the screen activates.
    /// Do <b>not</b> call <c>base.CustomInitialize()</c>; the base is empty.
    /// </summary>
    public virtual void CustomInitialize() { }

    /// <summary>
    /// Override to run per-frame screen logic. Called after entity activity, collision, and tween
    /// advancement have completed for this frame. Keeps running while <see cref="IsPaused"/> is
    /// <c>true</c>, so pause-menu logic belongs here.
    /// Do <b>not</b> create entities, factories, or collision relationships here —
    /// use <see cref="CustomInitialize"/> instead.
    /// </summary>
    public virtual void CustomActivity(FrameTime time) { }

    /// <summary>
    /// Override to release screen-specific resources before the screen tears down. Runs before
    /// entities and content are destroyed — engine subsystems are still valid here.
    /// </summary>
    public virtual void CustomDestroy() { }

    /// <summary>
    /// Override to react when the game loses focus: window deactivated on desktop; tab hidden, window
    /// blurred, phone locked or app switched on the web. The usual body is <see cref="PauseThisScreen"/>
    /// plus showing a pause menu. Never called at startup, even when the game starts unfocused. Runs
    /// right after <see cref="FlatRedBallService.FocusLost"/>, possibly between frames, and not in
    /// <c>--frb-auto</c> runs.
    /// </summary>
    public virtual void CustomFocusLost() { }

    /// <summary>
    /// Override to react when the game regains focus after <see cref="CustomFocusLost"/>. Most games
    /// leave the screen paused here and let the player resume from the pause menu.
    /// </summary>
    public virtual void CustomFocusGained() { }

    // Navigation

    /// <summary>
    /// Requests a transition to screen <typeparamref name="T"/> at the start of the next frame.
    /// All entities, collision relationships, Gum UI, and async tasks from the current screen
    /// are destroyed automatically.
    /// </summary>
    /// <param name="configure">
    /// Optional callback invoked on the new screen instance before <see cref="CustomInitialize"/> runs.
    /// Use this to set public properties that <c>CustomInitialize</c> depends on.
    /// <para>
    /// <b>Avoid closing over mutable locals here.</b> The engine retains this callback to replay it
    /// on <see cref="RestartScreen()"/>; because C# closures capture variables by reference, mutating
    /// a captured local after this call will change what restart sees. Pass values directly
    /// (<c>s =&gt; s.LevelIndex = 3</c>) rather than via captured locals.
    /// </para>
    /// <para>
    /// To return data from a sub-screen back to its parent, pass the result through
    /// <paramref name="configure"/> on the return transition:
    /// <c>MoveToScreen&lt;ParentScreen&gt;(s =&gt; s.ReturnedResult = result)</c>.
    /// The parent's <see cref="CustomInitialize"/> then reads the property before building the world.
    /// </para>
    /// <para>
    /// <b>No push/pop screen stack by design.</b> FlatRedBall2 intentionally uses full-screen
    /// transitions only — there is no "freeze parent, activate sub-screen, pop back" stack. The
    /// lifecycle and subsystem-interaction cost of a frozen-parent state (collision, tweens,
    /// timing, content hot-reload all needing to respect it) is not justified by the use cases:
    /// pause menus and HUD overlays belong in Gum as UI layered over the active screen, and
    /// battle / shop / dialog hand-offs fit the <c>MoveToScreen</c> + return-via-configure pattern
    /// above. For full-teardown cases where the parent's type is re-entered fresh (and the return
    /// configure can't be set because the caller doesn't retain a parent reference), store the
    /// payload in a static field on the destination screen and clear it in <c>CustomInitialize</c>.
    /// </para>
    /// </param>
    public void MoveToScreen<T>(Action<T>? configure = null) where T : Screen, new()
        => Engine.RequestScreenChange(configure);

    /// <summary>
    /// Moves to a screen of a loaded Glue project by its Glue name (<c>Screens\Level1</c>).
    /// </summary>
    /// <remarks>
    /// Every loaded screen is a <see cref="Glue.GlueScreen"/>, so <see cref="MoveToScreen{T}"/>
    /// cannot tell two of them apart — the name is what distinguishes them. Either separator is
    /// accepted and case is ignored, but the <c>Screens\</c> prefix is required: a bare leaf name is
    /// ambiguous, since an entity and a screen can share one.
    /// <para>Works in both directions — a hand-written screen can move to a loaded one, and a loaded
    /// screen can call <see cref="MoveToScreen{T}"/> to reach a hand-written one.</para>
    /// </remarks>
    /// <param name="glueName">The screen's Glue name, including its <c>Screens\</c> prefix.</param>
    /// <param name="configure">Runs after the screen's data is assigned and before its objects are
    /// built, so it can change what gets built.</param>
    /// <exception cref="InvalidOperationException">No Glue project is loaded.</exception>
    /// <exception cref="ArgumentException">The project has no screen with that name.</exception>
    public void MoveToScreen(string glueName, Action<Glue.GlueScreen>? configure = null)
    {
        var project = Engine.GlueProject ?? throw new InvalidOperationException(
            $"No Glue project is loaded, so '{glueName}' cannot be resolved. Set " +
            $"{nameof(EngineInitSettings)}.{nameof(EngineInitSettings.GlueProjectFile)} when " +
            "initializing, or assign FlatRedBallService.GlueProject.");

        // Resolved now so an unknown name throws at the call site rather than a frame later, inside
        // the deferred change where the stack no longer says who asked.
        var save = project.FindScreen(glueName) ?? throw Glue.GlueProject.UnknownScreenName(project, glueName);

        // Assignment happens inside the configure callback, not before it: the engine retains this
        // callback and replays it on RestartScreen. Setting Save outside would leave a restarted
        // screen with none — a silently empty screen rather than an error.
        Engine.RequestScreenChange<Glue.GlueScreen>(screen =>
        {
            screen.Save = save;
            screen.Project = project;
            configure?.Invoke(screen);
        });
    }

    /// <summary>
    /// Requests a restart of the current screen at the start of the next frame. The screen is
    /// fully torn down (entities, factories, content, Gum, async tasks) and recreated as a fresh
    /// instance of the same type, replaying the most recently retained configure callback.
    /// <para>
    /// The engine retains a single configure slot per session. <see cref="FlatRedBallService.Start{T}"/>
    /// and <see cref="MoveToScreen{T}"/> set it; the typed extension overload of this method
    /// (<c>screen.RestartScreen(s =&gt; s.X = 7)</c>) replaces it.
    /// </para>
    /// <para>
    /// Use this for death/retry flows. Like <see cref="MoveToScreen{T}"/>, the transition is
    /// deferred — code after <c>RestartScreen()</c> in the same frame still runs.
    /// </para>
    /// <para>
    /// <b>Closure gotcha:</b> the retained callback is replayed against its current closure
    /// environment, not a snapshot. If the callback captured a mutable local that has since
    /// changed, restart will see the new value. Prefer literals to captured locals.
    /// </para>
    /// </summary>
    public void RestartScreen() => Engine.RequestScreenRestart(null, RestartMode.DeathRetry);

    /// <summary>
    /// Restarts the current screen using the specified <paramref name="mode"/>. Pass
    /// <see cref="RestartMode.HotReload"/> to opt into the Save/Restore hook pipeline that
    /// preserves session state (score, position, etc.) across a content-change-driven restart.
    /// </summary>
    public void RestartScreen(RestartMode mode) => Engine.RequestScreenRestart(null, mode);

    /// <summary>
    /// Hot-reload restart hook. Called on the OLD screen instance before teardown, while live
    /// game state is still intact. Stuff anything you want preserved (score, timer, collected
    /// items) into <paramref name="state"/>. The matching <see cref="RestoreHotReloadState"/>
    /// runs on the NEW instance after <c>CustomInitialize</c>.
    /// <para>
    /// Only invoked when restart was requested with <see cref="RestartMode.HotReload"/>. Plain
    /// death/retry restarts never call this — by design, so retry can't accidentally preserve
    /// stale state across a death.
    /// </para>
    /// </summary>
    public virtual void SaveHotReloadState(HotReloadState state) { }

    /// <summary>
    /// Hot-reload restart hook. Called on the NEW screen instance after <c>CustomInitialize</c>
    /// has built the fresh world. Read values back out of <paramref name="state"/> and apply
    /// them — these overwrite whatever the configure callback / <c>CustomInitialize</c> set.
    /// <para>
    /// Restore runs after <c>CustomInitialize</c> intentionally: <c>CustomInitialize</c> spawns
    /// the level from scratch, then restore patches saved values on top. The reverse order
    /// would let <c>CustomInitialize</c> clobber whatever restore set.
    /// </para>
    /// </summary>
    public virtual void RestoreHotReloadState(HotReloadState state) { }

    // Content watching

    private readonly ScreenRegistry<ContentDirectoryWatcher> _contentDirectoryWatchers = new();

    /// <summary>All <see cref="ContentDirectoryWatcher"/>s registered against this screen.</summary>
    public IReadOnlyList<ContentDirectoryWatcher> ContentDirectoryWatchers => _contentDirectoryWatchers.Items;

    /// <summary>
    /// Watches a directory tree for changes. The callback fires once per changed file (after a
    /// global debounce — wait until all writes settle), with the file's path relative to
    /// <paramref name="sourceDirectory"/>. The engine copies each changed file to the matching
    /// path under the build output before invoking the callback.
    /// <para>
    /// Returns <c>null</c> and registers nothing when no entry in
    /// <see cref="FlatRedBallService.SourceContentRoots"/> contains
    /// <paramref name="sourceDirectory"/> — both when the root list is empty (typical of a
    /// shipping build) and when it is not but lacks this directory; see
    /// <see cref="FlatRedBallService.DetectSourceContentRoots"/> for how roots are chosen. When
    /// multiple roots contain <paramref name="sourceDirectory"/>, a watcher is registered for each;
    /// the first one is returned, all are tracked in
    /// <see cref="ContentDirectoryWatchers"/>.
    /// </para>
    /// <para>
    /// For an explicit registration result, call <see cref="TryWatchContentDirectory"/>.
    /// </para>
    /// </summary>
    public ContentDirectoryWatcher? WatchContentDirectory(string sourceDirectory, Action<string> onChanged,
        string? destinationDirectory = null)
    {
        TryWatchContentDirectory(sourceDirectory, onChanged, out var watcher, destinationDirectory);
        return watcher;
    }

    /// <summary>
    /// Attempts to watch a content directory tree and returns a registration status.
    /// Unlike <see cref="WatchContentDirectory(string, Action{string}, string?)"/>, this method
    /// reports when registration is intentionally unavailable because source content paths do
    /// not exist in the current runtime environment.
    /// </summary>
    public ContentWatchRegistrationStatus TryWatchContentDirectory(
        string sourceDirectory,
        Action<string> onChanged,
        out ContentDirectoryWatcher? watcher,
        string? destinationDirectory = null)
    {
        watcher = null;
        if (Engine.SourceContentRoots.Count == 0)
            return ContentWatchRegistrationStatus.SourceContentRootUnavailable;

        var destAbs = Path.Combine(Engine.OutputContentRoot, destinationDirectory ?? sourceDirectory);
        bool registered = false;

        foreach (var root in Engine.SourceContentRoots)
        {
            var srcAbs = Path.Combine(root, sourceDirectory);
            if (!Directory.Exists(srcAbs)) continue;

            var w = WatchContentDirectory(new FileSystemDirectoryWatcher(srcAbs), onChanged,
                sourceAbsoluteRoot: srcAbs, destinationAbsoluteRoot: destAbs);
            watcher ??= w;
            registered = true;

            EnableGumHotReloadIfProjectUnder(srcAbs, w);
            RedirectContentOverrides(w, destinationDirectory ?? sourceDirectory);
        }

        if (!registered)
        {
            // No root contains the directory. Don't guess a path: the watcher throws on a missing
            // directory, and the detected root may be an unrelated ancestor project.
            return ContentWatchRegistrationStatus.SourceContentRootUnavailable;
        }

        return ContentWatchRegistrationStatus.Registered;
    }

    /// <summary>
    /// Starts Gum's own hot-reload pipeline when a Gum project sits under a directory this screen
    /// is watching.
    /// </summary>
    /// <remarks>
    /// Engine-level content watching deliberately leaves Gum file types (<c>.gumx</c>, <c>.gusx</c>,
    /// <c>.gucx</c>, <c>.gutx</c>, <c>.behx</c>, <c>.ganx</c>) alone, because Gum reloads them in
    /// place. That pipeline is opt-in, so without this every <c>WatchContentDirectory</c> call would
    /// have to be followed by a separate <c>Engine.Gum.EnableHotReload</c>.
    /// <para>
    /// Skipping the watcher's ignored folders matters once the watched root sits above
    /// <c>Content/</c> (the Glue project layout): the build output holds a copy of the <c>.gumx</c>,
    /// and enabling reload on that copy would watch a file the user never edits.
    /// </para>
    /// </remarks>
    private void EnableGumHotReloadIfProjectUnder(string sourceAbsoluteRoot, ContentDirectoryWatcher watcher)
    {
        foreach (var gumx in Directory.EnumerateFiles(sourceAbsoluteRoot, "*.gumx", SearchOption.AllDirectories))
        {
            if (watcher.IgnoredDirectories.Overlaps(Path.GetRelativePath(sourceAbsoluteRoot, gumx)
                    .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
                continue;
            Engine.EnableGumHotReload(gumx);
            return; // one project per watched tree is the assumed shape
        }
    }

    /// <summary>
    /// Points <paramref name="watcher"/> at the <c>--frb-content-override</c> file for every
    /// overridden content path under <paramref name="outputDirectory"/> (relative to the executable
    /// folder), so editing the override reloads and editing the original does not.
    /// </summary>
    private void RedirectContentOverrides(ContentDirectoryWatcher watcher, string outputDirectory)
    {
        string prefix = IO.ContentOverrides.Normalize(outputDirectory) + "/";
        foreach (var (contentPath, overrideFile) in Engine.ContentOverrides.FilesByContentPath)
        {
            if (!contentPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            watcher.RedirectTo(contentPath.Substring(prefix.Length),
                new FileSystemDirectoryWatcher(Path.GetDirectoryName(overrideFile)!),
                Path.GetFileName(overrideFile));
        }
    }

    /// <summary>
    /// Watches the one source root that holds <paramref name="anchorFile"/>, rather than every root
    /// containing the directory.
    /// </summary>
    /// <remarks>
    /// For a watch rooted at a project directory rather than at <c>Content/</c>, "every root that
    /// contains this directory" is every root there is — including sibling projects that have
    /// nothing to do with the file being watched. The anchor picks the one that does.
    /// </remarks>
    /// <returns><c>null</c> when no source root holds the anchor (shipping builds included).</returns>
    internal ContentDirectoryWatcher? WatchContentDirectoryContaining(
        string anchorFile, string sourceDirectory, Action<string> onChanged)
    {
        foreach (var root in Engine.SourceContentRoots)
        {
            if (!File.Exists(Path.Combine(root, anchorFile))) continue;

            var srcAbs = Path.Combine(root, sourceDirectory);
            var watcher = WatchContentDirectory(new FileSystemDirectoryWatcher(srcAbs), onChanged,
                sourceAbsoluteRoot: srcAbs,
                destinationAbsoluteRoot: Path.Combine(Engine.OutputContentRoot, sourceDirectory));
            EnableGumHotReloadIfProjectUnder(srcAbs, watcher);
            RedirectContentOverrides(watcher, sourceDirectory);
            return watcher;
        }
        return null;
    }

    /// <summary>
    /// Watches an injected <see cref="IDirectoryWatcher"/> source. Lower-level overload for tests
    /// and custom directory event sources. When <paramref name="sourceAbsoluteRoot"/> /
    /// <paramref name="destinationAbsoluteRoot"/> are both supplied, the engine copies each
    /// changed file before invoking the callback.
    /// </summary>
    public ContentDirectoryWatcher WatchContentDirectory(IDirectoryWatcher source, Action<string> onChanged,
        string? sourceAbsoluteRoot = null, string? destinationAbsoluteRoot = null)
    {
        ContentDirectoryWatcher? watcher = null;
        Func<string, bool> copy;
        if (sourceAbsoluteRoot != null && destinationAbsoluteRoot != null)
            copy = relPath => CopyFileIfNeeded(
                Path.Combine(sourceAbsoluteRoot, relPath),
                Path.Combine(destinationAbsoluteRoot, relPath),
                watcher!.AutoCopyExtensions);
        else
            copy = _ => true;
        watcher = new ContentDirectoryWatcher(source, onChanged, copy);
        // Default auto-reload policy: PNG edits patch the live Texture2D in-place via
        // Engine.Content.TryReload. If the patch succeeds, onChanged is suppressed (the
        // in-place edit was sufficient — running a typical RestartScreen handler would tear
        // down the objects we just patched). Returns false when the texture isn't registered
        // or dimensions differ, in which case onChanged fires as the fallback.
        // Set watcher.AutoReloadAction = null to opt out.
        if (destinationAbsoluteRoot != null)
            watcher.AutoReloadAction = relPath =>
                Engine.Content.TryReload(Path.Combine(destinationAbsoluteRoot, relPath));
        _contentDirectoryWatchers.Register(watcher);
        return watcher;
    }

    /// <returns>
    /// <c>false</c> when the source is missing (deletion) OR the destination doesn't exist yet
    /// AND the extension isn't in <paramref name="autoCopyExtensions"/>. The dest-exists gate
    /// filters out editor temp files (Photoshop scratch files, IDE autosaves, lock files) that
    /// appear in the source folder but were never copied to the build output; the allowlist
    /// reopens the gate for known-safe asset types that can legitimately appear as new files
    /// (e.g. a PNG a TMX now references).
    /// </returns>
    private static bool CopyFileIfNeeded(string src, string dest, HashSet<string>? autoCopyExtensions = null)
    {
        // Same path → nothing to copy. Avoids the IOException File.Copy throws on self-copy.
        if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
            return File.Exists(dest);
        if (!File.Exists(src)) return false;
        if (!File.Exists(dest))
        {
            if (autoCopyExtensions == null || !autoCopyExtensions.Contains(Path.GetExtension(src)))
                return false;
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        }
        File.Copy(src, dest, overwrite: true);
        return true;
    }

    internal void TickContentDirectoryWatchers(DateTime now)
    {
        // Foreach over count: callbacks may dispose / register watchers.
        for (int i = 0; i < _contentDirectoryWatchers.Count; i++)
            _contentDirectoryWatchers[i].Tick(now);
    }

    internal void DisposeContentDirectoryWatchers()
    {
        foreach (var w in _contentDirectoryWatchers) w.Dispose();
        _contentDirectoryWatchers.Clear();
    }

    // Collision relationship overloads
    /// <summary>
    /// Registers a collision relationship between two different collidable groups.
    /// Each entity in <paramref name="listA"/> is tested against each entity in <paramref name="listB"/> each frame.
    /// </summary>
    /// <remarks>
    /// Quick overload guide:
    /// <para>- Two groups: <c>AddCollisionRelationship&lt;A, B&gt;(listA, listB)</c></para>
    /// <para>- Self-collision: <c>AddSelfCollisionRelationship&lt;A&gt;(list)</c></para>
    /// <para>- Tiles: <c>AddCollisionRelationship(entities, tiles)</c> (no explicit type args)</para>
    /// Common mistake: calling <c>AddCollisionRelationship&lt;Enemy&gt;(...)</c> for self-collision.
    /// Self-collision now has an explicit API: <c>AddSelfCollisionRelationship&lt;Enemy&gt;(list)</c>.
    /// </remarks>
    /// <summary>
    /// Registers a collision relationship between a single entity and a group of entities.
    /// </summary>
    public CollisionRelationship<A, B> AddCollisionRelationship<A, B>(
        IReadOnlyList<A> listA, IReadOnlyList<B> listB)
        where A : ICollidable
        where B : ICollidable
    {
        var rel = new CollisionRelationship<A, B>(listA, listB);
        _collisionSystem.Add(rel);
        return rel;
    }

    /// <summary>
    /// Registers a collision relationship between a single entity and a group of entities.
    /// </summary>
    public CollisionRelationship<A, B> AddCollisionRelationship<A, B>(
        A single, IReadOnlyList<B> list)
        where A : ICollidable
        where B : ICollidable
    {
        var rel = new CollisionRelationship<A, B>(new[] { single }, list);
        _collisionSystem.Add(rel);
        return rel;
    }

    /// <summary>
    /// Registers a self-collision check: every unordered pair within <paramref name="list"/>
    /// is tested each frame. Equivalent to passing the same list for both arguments, but
    /// clearer at the call site.
    /// </summary>
    public CollisionRelationship<A, A> AddSelfCollisionRelationship<A>(IReadOnlyList<A> list)
        where A : ICollidable
    {
        var rel = new CollisionRelationship<A, A>(list, list);
        _collisionSystem.Add(rel);
        return rel;
    }

    /// <summary>
    /// Registers a collision relationship between a group of entities and static geometry.
    /// </summary>
    public CollisionRelationship<A, TGeometry> AddCollisionRelationship<A, TGeometry>(
        IReadOnlyList<A> entities, TGeometry staticGeometry)
        where A : ICollidable
        where TGeometry : ICollidable
    {
        var rel = new CollisionRelationship<A, TGeometry>(entities, new[] { staticGeometry });
        _collisionSystem.Add(rel);
        return rel;
    }

    /// <summary>
    /// Registers a collision relationship between a group of entities and a
    /// <see cref="Collision.TileShapes"/>. Type argument <typeparamref name="A"/> is
    /// inferred from <paramref name="entities"/>, so no explicit type arguments are needed:
    /// <code>AddCollisionRelationship(_playerFactory, _tiles).MoveFirstOnCollision();</code>
    /// </summary>
    public CollisionRelationship<A, Collision.TileShapes> AddCollisionRelationship<A>(
        IReadOnlyList<A> entities, Collision.TileShapes tiles)
        where A : ICollidable
    {
        var rel = new CollisionRelationship<A, Collision.TileShapes>(entities, new[] { tiles });
        _collisionSystem.Add(rel);
        return rel;
    }

    /// <summary>
    /// Removes a relationship created by one of the <c>AddCollisionRelationship</c> overloads. It stops
    /// running, <see cref="CollisionRelationship{A,B}.CollisionEnded"/> fires for pairs still overlapping,
    /// and the screen drops every reference to it. Idempotent.
    /// </summary>
    /// <remarks>
    /// Safe to call from a collision handler: the removal takes effect once the current collision
    /// pass ends, and a relationship that has not run yet this frame is skipped.
    /// </remarks>
    public void RemoveCollisionRelationship<A, B>(CollisionRelationship<A, B> relationship)
        where A : ICollidable
        where B : ICollidable
        => _collisionSystem.Remove(relationship);

    // Internal update — called by FlatRedBallService
    internal void Update(FrameTime frameTime)
    {
        var engine = Engine;
        // Reset per-phase fields; UpdateTotalMs / DrawTotalMs / FrameTotalMs are owned by FlatRedBallService.
        if (engine != null)
        {
            engine._frameProfile.PhysicsMs = 0;
            engine._frameProfile.PartitionSortMs = 0;
            engine._frameProfile.LazySpawnMs = 0;
            engine._frameProfile.CollisionMs = 0;
            engine._frameProfile.ActivityMs = 0;
            engine._frameProfile.TweenMs = 0;
        }

        if (IsPaused)
        {
            // While paused: only entities with PauseMode.Always tick physics + CustomActivity.
            // Collision, lazy-spawn, partition sort, and fire-and-forget lifetimes stay frozen.
            // Tweens and sprite animations may opt in via ShouldAdvanceOnPause /
            // ShouldAnimationAdvanceOnPause.
            long tPaused = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = _entityManager.Entities.Count - 1; i >= 0; i--)
            {
                if (i >= _entityManager.Entities.Count) continue;
                var entity = _entityManager.Entities[i];
                if (entity.PauseMode != PauseMode.Always) continue;
                entity.PhysicsUpdate(frameTime);
                if (i >= _entityManager.Entities.Count) continue;
                entity.CustomActivity(frameTime);
                entity.InvokeUpdated();
            }
            if (engine != null)
                engine._frameProfile.ActivityMs = ProfileClock.Ms(tPaused, System.Diagnostics.Stopwatch.GetTimestamp());

            // Opt-in screen tweens — run even while paused when ShouldAdvanceOnPause is true.
            if (ShouldAdvanceTweens && _tweens.ShouldAdvanceOnPause)
                _tweens.Update(frameTime.DeltaSeconds);

            // Opt-in sprite animations — run even while paused per-sprite.
            double animDtPaused = frameTime.DeltaSeconds;
            for (int i = _renderList.Count - 1; i >= 0; i--)
            {
                if (i >= _renderList.Count) continue;
                if (_renderList[i] is Sprite sprite && sprite.ShouldAnimationAdvanceOnPause)
                    sprite.AnimateSelf(animDtPaused);
            }
        }
        else
        {
            // 1. Physics pass
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var entities = _entityManager.Entities;
            for (int i = 0; i < entities.Count; i++)
                entities[i].PhysicsUpdate(frameTime);

            for (int i = 0; i < Cameras.Count; i++)
                Cameras[i].PhysicsUpdate(frameTime.DeltaSeconds);
            if (engine != null)
                engine._frameProfile.PhysicsMs = ProfileClock.Ms(t0, System.Diagnostics.Stopwatch.GetTimestamp());

            // 1.25 Lazy-spawn: tick each enrolled tilemap against every camera's rect so
            //      placements that just scrolled into view (on any camera, for split-screen)
            //      spawn their entities BEFORE the partition sort and collision pass —
            //      entities are visible to broad-phase on the same frame they spawn.
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_lazySpawnRectBuffer is null || _lazySpawnRectBuffer.Length < Cameras.Count)
                _lazySpawnRectBuffer = new SpawnBounds[Cameras.Count];
            for (int c = 0; c < Cameras.Count; c++)
            {
                var cam = Cameras[c];
                _lazySpawnRectBuffer[c] = new SpawnBounds(cam.Left, cam.Right, cam.Bottom, cam.Top);
            }
            var lazySpawnRects = _lazySpawnRectBuffer.AsSpan(0, Cameras.Count);
            for (int i = 0; i < _tileMaps.Count; i++)
            {
                // Spawning runs entity CustomInitialize, which may remove this map (or another).
                var map = _tileMaps[i];
                map.LazySpawner.Update(lazySpawnRects);
                if (i < _tileMaps.Count && !ReferenceEquals(_tileMaps[i], map)) i--;
            }
            if (engine != null)
                engine._frameProfile.LazySpawnMs = ProfileClock.Ms(t1, System.Diagnostics.Stopwatch.GetTimestamp());

            // 1.26 Tiled tile animations — scaled delta, so TimeScale applies; skipped while paused
            //      (this is the unpaused branch). Maps over a shared Tilemap advance only once.
            for (int i = 0; i < _tileMaps.Count; i++)
            {
                var map = _tileMaps[i];
                bool alreadyAdvanced = false;
                for (int j = 0; j < i; j++)
                    if (map.SharesTilemapWith(_tileMaps[j])) { alreadyAdvanced = true; break; }
                if (!alreadyAdvanced)
                    map.AdvanceAnimations(frameTime.DeltaSeconds);
            }

            // 1.5 Sort partitioned factories so broad-phase sweep uses up-to-date order.
            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
            Engine?.SortPartitionedFactories();
            if (engine != null)
                engine._frameProfile.PartitionSortMs = ProfileClock.Ms(t2, System.Diagnostics.Stopwatch.GetTimestamp());

            // 2. Collision phase
            long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
            _collisionSystem.RunAllCollisions();
            if (engine != null)
                engine._frameProfile.CollisionMs = ProfileClock.Ms(t3, System.Diagnostics.Stopwatch.GetTimestamp());

            // Loops 2.5, 3, 4 fire user callbacks (tween Ended, CustomActivity, AnimationFinished)
            // that may Destroy entities — mutating the entity list and _renderList. Reverse-for with a
            // bounds check tolerates mutation without allocating. Forward foreach would throw;
            // snapshot-via-new-List is forbidden here (per-frame hotpath — see engine-tdd skill).

            // 2.5 Tween advancement — entity tweens before CustomActivity so setter-driven
            //     state is visible to user code; screen tweens just before screen CustomActivity.
            long t4 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (ShouldAdvanceTweens)
            {
                float dt = frameTime.DeltaSeconds;
                for (int i = _entityManager.Entities.Count - 1; i >= 0; i--)
                {
                    if (i >= _entityManager.Entities.Count) continue;
                    var entity = _entityManager.Entities[i];
                    if (entity.ShouldAdvanceTweens)
                        entity._tweens.Update(dt);
                }
                _tweens.Update(dt);
            }
            if (engine != null)
                engine._frameProfile.TweenMs = ProfileClock.Ms(t4, System.Diagnostics.Stopwatch.GetTimestamp());

            // 3. Entity CustomActivity — runs first (context-free; works regardless of screen)
            long t5 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = _entityManager.Entities.Count - 1; i >= 0; i--)
            {
                if (i >= _entityManager.Entities.Count) continue;
                var ent = _entityManager.Entities[i];
                ent.CustomActivity(frameTime);
                ent.InvokeUpdated();
            }

            // 4. Animate sprites
            double animDt = frameTime.DeltaSeconds;
            for (int i = _renderList.Count - 1; i >= 0; i--)
            {
                if (i >= _renderList.Count) continue;
                if (_renderList[i] is Sprite sprite)
                    sprite.AnimateSelf(animDt);
            }

            // 4.5 Fire-and-forget texture-overload lifetimes — tick down and destroy when expired.
            // Reverse iteration so removals don't shift unscanned indices.
            for (int i = _fireAndForgetLifetimes.Count - 1; i >= 0; i--)
            {
                var (entity, remaining) = _fireAndForgetLifetimes[i];
                remaining -= frameTime.DeltaSeconds;
                if (remaining <= 0f)
                {
                    _fireAndForgetLifetimes.RemoveAt(i);
                    entity.Destroy();
                }
                else
                {
                    _fireAndForgetLifetimes[i] = (entity, remaining);
                }
            }
            if (engine != null)
                engine._frameProfile.ActivityMs = ProfileClock.Ms(t5, System.Diagnostics.Stopwatch.GetTimestamp());
        }

        // 5. Screen CustomActivity — always runs so pause menu logic can respond to input
        long t6 = System.Diagnostics.Stopwatch.GetTimestamp();
        CustomActivity(frameTime);
        Updated?.Invoke();
        if (engine != null)
            engine._frameProfile.ActivityMs += ProfileClock.Ms(t6, System.Diagnostics.Stopwatch.GetTimestamp());
    }

    // Internal draw — called by FlatRedBallService once per camera in Screen.Cameras. The engine
    // has already cleared the back buffer (LetterboxColor or BackgroundColor) and painted the
    // active camera's BackgroundColor inside its viewport, so do not call GraphicsDevice.Clear
    // here — it would ignore the viewport on MonoGame's OpenGL backend and wipe out gutters.
    internal void Draw(SpriteBatch spriteBatch, RenderDiagnostics diagnostics, Camera activeCamera)
    {
        SortRenderList();

        IRenderBatch? currentBatch = null;
        IRenderable? previousRenderable = null;

        BakeGumRenderTargets(GumRenderablesToBake(activeCamera), activeCamera);

        foreach (var renderable in RenderList)
        {
            if (!IsDrawnForCamera(renderable, activeCamera))
                continue;

            var batch = renderable.Batch;
            if (batch != currentBatch)
            {
                if (diagnostics.IsEnabled && currentBatch != null)
                {
                    diagnostics.RecordBreak(currentBatch, batch, renderable.Layer, renderable.Z,
                        previousRenderable?.Name ?? string.Empty, renderable.Name ?? string.Empty);
                }
                EndBatch(currentBatch, spriteBatch, diagnostics);
                batch.Begin(spriteBatch, activeCamera);
                currentBatch = batch;
            }

            renderable.Draw(spriteBatch, activeCamera);
            previousRenderable = renderable;
        }

        EndBatch(currentBatch, spriteBatch, diagnostics);
    }

    // The per-renderable gates for a camera pass, shared by Draw and the render-target bake so the bake
    // covers exactly the Gum roots Draw is about to draw.
    internal static bool IsDrawnForCamera(IRenderable renderable, Camera activeCamera)
    {
        if (renderable is IAttachable attachable && attachable.Parent != null
            && !attachable.Parent.IsAbsoluteVisible)
            return false;

        // Per-camera HUD ownership: a GumRenderable bound to one camera (or marked as overlay)
        // must not be drawn under any other camera's transform. Overlay renderables are drawn
        // in a separate post-camera pass by FlatRedBallService.
        if (renderable is GumRenderable gum && !gum.ShouldDrawForCamera(activeCamera))
            return false;

        if (HasPerspective(renderable) && activeCamera.IsBehindCamera(GetAbsoluteZ(renderable)))
            return false;

        // Skip entirely — not just the Draw() call — so an invisible renderable (e.g. a
        // collision-only shape with IsVisible=false by default) never forces a batch
        // transition against its visible neighbors. Checking visibility only inside Draw()
        // is too late: the Begin/End decision above already happened by then.
        return renderable.IsVisible;
    }

    // World-space drawing only. FlipsY marks the sprite batches with the camera's world transform; shapes, tile
    // layers and entity-attached Gum apply the camera themselves. HUD, overlays and screen-space sprites have no depth.
    private static bool HasPerspective(IRenderable renderable) =>
        renderable.Batch.FlipsY || renderable.Batch is Rendering.Batches.ShapesBatch or TiledRenderBatch
        || renderable is GumRenderable { Parent: not null };

    // Gum's GumBatch path never bakes IsRenderTarget containers (vchelaru/Gum#6134), so the bake runs
    // here, before the pass's first Begin and outside any open SpriteBatch.
    internal IEnumerable<GumRenderable> GumRenderablesToBake(Camera activeCamera) =>
        RenderList.OfType<GumRenderable>().Where(r => IsDrawnForCamera(r, activeCamera));

    internal IEnumerable<GumRenderable> GumOverlayRenderablesToBake() =>
        _gumRenderables.Where(r => r.IsOverlay && HasOverlayContent(r) && r.IsVisible);

    private readonly GumRenderTargetBaker _gumRenderTargetBaker = new();

    private void BakeGumRenderTargets(IEnumerable<GumRenderable> renderables, Camera camera) =>
        _gumRenderTargetBaker.Bake(renderables, camera);

    // Ends the active batch and, when diagnostics are enabled, records its self-reported
    // IRenderBatch.InternalDrawCallCount as this frame's RenderDiagnostics total — GPU draw
    // calls issued by a foreign renderer (Gum, Apos.Shapes) that FRB's own batch-break tracking
    // above can't see into. RecordInternalDrawCalls overwrites rather than sums, since the
    // reported value is already a running total for the frame (see its doc comment).
    private static void EndBatch(IRenderBatch? batch, SpriteBatch spriteBatch, RenderDiagnostics diagnostics)
    {
        batch?.End(spriteBatch);
        if (diagnostics.IsEnabled && batch != null)
            diagnostics.RecordInternalDrawCalls(batch.InternalDrawCallCount);
    }

    // Internal overlay draw — invoked once per frame by FlatRedBallService AFTER the per-camera
    // loop. Walks _gumRenderables (not _renderList) since overlays are independent of layer/Z
    // sort against world-space content; their order among themselves matches insertion order.
    internal void DrawOverlay(SpriteBatch spriteBatch, RenderDiagnostics diagnostics, Camera overlayCamera)
    {
        BakeGumRenderTargets(GumOverlayRenderablesToBake(), overlayCamera);

        IRenderBatch? currentBatch = null;
        foreach (var renderable in _gumRenderables)
        {
            if (!renderable.IsOverlay) continue;
            if (!HasOverlayContent(renderable)) continue;
            if (!renderable.IsVisible) continue;
            var batch = renderable.Batch;
            if (batch != currentBatch)
            {
                EndBatch(currentBatch, spriteBatch, diagnostics);
                batch.Begin(spriteBatch, overlayCamera);
                currentBatch = batch;
            }
            renderable.Draw(spriteBatch, overlayCamera);
        }
        EndBatch(currentBatch, spriteBatch, diagnostics);
    }

    // OverlayRoot/PopupRoot/ModalRoot are registered as overlay renderables for every screen
    // regardless of whether the game ever populates them. An empty one draws nothing, but Begin()
    // still runs Gum's shared cursor-hit-test camera to overlayCamera's fixed 1:1 zoom — and since
    // the overlay pass always runs last each frame, that permanently clobbers whatever zoom the
    // preceding per-camera pass set (issue #824). Skipping empty overlays avoids the clobber.
    internal static bool HasOverlayContent(GumRenderable renderable) => renderable.Visual.Children.Count > 0;

    // Fire-and-forget timed lifetimes — tracked alongside entities and ticked in Update.
    // Parallel-list (rather than a per-entity field) so the texture-overload helper can attach
    // a duration without touching the Entity API surface or burdening every entity with a timer.
    private readonly List<(Entity entity, float remaining)> _fireAndForgetLifetimes = new();

    /// <summary>
    /// Spawns a one-shot, self-destroying entity that plays <paramref name="animationName"/> from
    /// <paramref name="animations"/> at (<paramref name="x"/>, <paramref name="y"/>) and destroys
    /// itself when the animation finishes. Returned <see cref="Entity"/> is fully wired into the
    /// screen — set <c>Velocity</c>, attach to a parent, or <c>Add</c> shapes for collision before
    /// the next frame.
    /// <para>
    /// <b>Plays once</b> regardless of the animation chain's loop authoring — the helper forces
    /// <see cref="Sprite.IsLooping"/> to <c>false</c> on the spawned sprite. If you want a looping
    /// effect with timed cleanup, author a real entity instead.
    /// </para>
    /// </summary>
    public Entity CreateFireAndForget(AnimationChainList animations, string animationName, float x, float y)
    {
        var entity = new Entity { X = x, Y = y };
        // Add sprite as a child BEFORE Register so Register's child-walk routes the sprite into
        // THIS screen's render list. Calling entity.Add(sprite) after Register would route through
        // entity.Engine.CurrentScreen instead, which may not be this screen during initialization.
        var sprite = new Sprite { AnimationChains = animations };
        entity.Add(sprite);
        Register(entity);
        sprite.PlayAnimation(animationName);
        // Force one-shot AFTER PlayAnimation, which seeds IsLooping from the chain's own
        // authored Loop value — setting it before would just get overwritten.
        sprite.IsLooping = false;
        sprite.IsOneShot = true;
        sprite.AnimationFinished += () => entity.Destroy();
        return entity;
    }

    /// <summary>
    /// Spawns a one-shot, self-destroying entity that displays <paramref name="texture"/> at
    /// (<paramref name="x"/>, <paramref name="y"/>) for <paramref name="duration"/> seconds and
    /// then destroys itself. Returned <see cref="Entity"/> is fully wired into the screen — set
    /// <c>Velocity</c>, attach to a parent, or <c>Add</c> shapes for collision before the next frame.
    /// </summary>
    public Entity CreateFireAndForget(Texture2D texture, float x, float y, float duration)
    {
        var entity = new Entity { X = x, Y = y };
        var sprite = new Sprite { Texture = texture };
        entity.Add(sprite);
        Register(entity);

        _fireAndForgetLifetimes.Add((entity, duration));
        return entity;
    }

    // Internal entity registration used by Factory
    internal void AddEntity(Entity entity) => _entityManager.Register(entity);
    internal void RemoveEntity(Entity entity) => _entityManager.Unregister(entity);

    internal void SortRenderList()
    {
        // Insertion sort — O(N) for nearly-sorted data; stable
        for (int i = 1; i < _renderList.Count; i++)
        {
            var item = _renderList[i];
            int j = i - 1;
            while (j >= 0 && Compare(_renderList[j], item) > 0)
            {
                _renderList[j + 1] = _renderList[j];
                j--;
            }
            _renderList[j + 1] = item;
        }
    }

    private int Compare(IRenderable a, IRenderable b)
    {
        int layerA = a.Layer != null ? Layers.IndexOf(a.Layer) : -1;
        int layerB = b.Layer != null ? Layers.IndexOf(b.Layer) : -1;
        if (layerA != layerB) return layerA.CompareTo(layerB);

        // Use AbsoluteZ for IAttachables so parent-entity Z propagates to the
        // sort. A bare IRenderable's Z is its own; an attached child renders at
        // parent.AbsoluteZ + child.Z, mirroring the AbsoluteY behavior used by
        // ZSecondaryParentY below.
        int zCmp = GetAbsoluteZ(a).CompareTo(GetAbsoluteZ(b));
        if (zCmp != 0) return zCmp;

        if (SortMode == Rendering.SortMode.ZSecondaryParentY)
        {
            // Higher world Y = further away = drawn first (behind).
            // Lower world Y = closer to viewer = drawn last (in front).
            float parentYA = GetParentY(a);
            float parentYB = GetParentY(b);
            return parentYB.CompareTo(parentYA); // descending
        }

        return 0;
    }

    private static float GetAbsoluteZ(IRenderable renderable) =>
        renderable is IAttachable attachable ? attachable.AbsoluteZ : renderable.Z;

    private static float GetParentY(IRenderable renderable) =>
        renderable is IAttachable a ? (a.Parent?.AbsoluteY ?? a.AbsoluteY) : 0f;

}
