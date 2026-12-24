using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FlatRedBall2.Rendering;
using Gum.GueDeriving;
using Gum.Wireframe;
using NativeGumBatch = RenderingLibrary.Graphics.GumBatch;
using NativeRenderer = RenderingLibrary.Graphics.Renderer;

namespace FlatRedBall2.UI;

/// <summary>
/// <see cref="IRenderBatch"/> implementation for Gum UI elements. Wraps Gum's own
/// <c>RenderingLibrary.Graphics.GumBatch</c> so that Gum draws can be interleaved with
/// world-space game objects via the Screen's Layer/Z sort.
/// </summary>
public class GumRenderBatch : IRenderBatch
{
    /// <summary>Singleton for normal per-camera HUD — zoom-coupled. Every <see cref="GumRenderable"/> on a non-screen-space <see cref="Layer"/> shares this batch.</summary>
    public static readonly GumRenderBatch Instance = new GumRenderBatch(usesCameraZoom: true);

    /// <summary>
    /// Singleton for HUD on a <see cref="Layer"/> with <see cref="Layer.IsScreenSpace"/> — applies the
    /// window-vs-design-resolution scale but ignores <see cref="Camera.Zoom"/> (issue #798).
    /// </summary>
    public static readonly GumRenderBatch ScreenSpaceInstance = new GumRenderBatch(usesCameraZoom: false);

    private readonly bool _usesCameraZoom;
    private NativeGumBatch? _inner;

    // The camera of the open Begin/End pair, and the perspective scale the inner batch is open at (null
    // while it is closed). Gum has one zoom per inner Begin, so each change of scale restarts it.
    private Camera? _camera;
    private float? _openScale;

    private GumRenderBatch(bool usesCameraZoom)
    {
        _usesCameraZoom = usesCameraZoom;
    }

    /// <summary>
    /// Creates the inner <c>RenderingLibrary.Graphics.GumBatch</c>.
    /// Must be called after the engine's <c>GumService</c> has been initialized.
    /// Called automatically by <see cref="FlatRedBallService.Initialize(Microsoft.Xna.Framework.Game, EngineInitSettings)"/>.
    /// </summary>
    internal void Initialize(GumDrawOrder drawOrder = GumDrawOrder.GroupedByBatch)
    {
        _inner = new NativeGumBatch();

        // Static, process-wide — set once. Pairs with GumBatchDrawMode.Deferred in Begin() below:
        // Deferred accumulates this cycle's Draw() calls and, at End, Z-sorts them and runs them
        // through whichever SiblingOrdering is active before submitting once. Without the grouped
        // orderer, that submit walks in Z order and gets none of the same-texture batching.
        NativeRenderer.SiblingOrdering = ResolveOrderer(drawOrder);
    }

    internal static RenderingLibrary.Graphics.IRenderableOrderer ResolveOrderer(GumDrawOrder drawOrder) =>
        drawOrder == GumDrawOrder.Hierarchical
            ? RenderingLibrary.Graphics.HierarchicalOrderer.Instance
            : RenderingLibrary.Graphics.BatchKeyGroupedOrderer.Instance;

    /// <inheritdoc/>
    public bool FlipsY => false; // Gum renders in screen space; no Y-flip transform applied

    /// <summary>
    /// The Gum render-zoom this instance drives from <paramref name="camera"/>: <see cref="Camera.PixelsPerUnit"/>
    /// (window scale × <see cref="Camera.Zoom"/>) for <see cref="Instance"/>, or window scale alone
    /// (<c>Camera.Zoom</c> excluded) for <see cref="ScreenSpaceInstance"/>. Extracted from <see cref="Begin"/>
    /// so it's testable without a <c>GraphicsDevice</c>-backed <c>SystemManagers.Default</c>.
    /// </summary>
    internal float ResolveZoom(Camera camera) =>
        _usesCameraZoom ? camera.PixelsPerUnit : camera.Viewport.Height / (float)camera.OrthogonalHeight;

    /// <inheritdoc/>
    public void Begin(SpriteBatch spriteBatch, Camera camera)
    {
        // We drive Gum rendering and Gum hit-testing from a single source — Renderer.Camera —
        // which Gum's GetZoomAndMatrix bakes into basicEffect.View, and which
        // Cursor.XRespectingGumZoomAndBounds / Camera.ScreenToWorld read directly when converting
        // window pixels into canvas units (ScreenToWorld is what Gum's own cursor hit-testing
        // actually uses for FRB2-hosted UI). Pass null to GumBatch.Begin so we don't double-apply
        // the scale on top of what we just set.
        SyncCursorCamera(RenderingLibrary.SystemManagers.Default.Renderer.Camera, camera);
        // The inner batch opens on the first DrawElement, which knows the scale to open it at.
        _camera = camera;
    }

    private void OpenInner(float perspectiveScale)
    {
        if (_openScale == perspectiveScale) return;
        if (_openScale != null)
            _inner!.End();
        SyncCursorCamera(RenderingLibrary.SystemManagers.Default.Renderer.Camera, _camera!, perspectiveScale);

        // Deferred: Draw(element) calls in this cycle accumulate instead of submitting one at a
        // time, and get Z-sorted + run through SiblingOrdering (set in Initialize above) as one
        // batch at End(). Gum resets its own RenderStateChangeStatistics/LastFrameDrawStates once
        // per host frame internally (Renderer.TryResetPerformanceStatsForHostFrame, keyed off
        // GumService.Update's Activity tick) — FRB2 must NOT reset them here itself, since this
        // Begin runs multiple times per host frame (once per camera, plus the overlay pass), and
        // resetting on each cycle would wipe out the earlier cycles' counts instead of letting
        // them accumulate across the frame.
        _inner!.Begin(null, mode: NativeRenderer.GumBatchDrawMode.Deferred);
        _openScale = perspectiveScale;
    }

    /// <summary>
    /// Syncs <paramref name="gumCamera"/> (Gum's own <c>RenderingLibrary.Camera</c>, a single object
    /// shared by every <see cref="Begin"/> call in a frame) from this frame's FlatRedBall
    /// <paramref name="camera"/>. Gum's cursor hit-testing reads <c>Zoom</c> and
    /// <c>ClientWidth</c>/<c>ClientHeight</c>/<c>ClientLeft</c>/<c>ClientTop</c> off this object, so
    /// all four must track the real viewport — not just <c>Zoom</c> — or hit-testing drifts from the
    /// rendered position whenever window size != design resolution (issue #824).
    /// </summary>
    /// <param name="perspectiveScale">Extra zoom for an entity visual away from <c>Z = 0</c>; see <see cref="GumRenderable.GetPerspectiveScale"/>.</param>
    internal void SyncCursorCamera(RenderingLibrary.Camera gumCamera, Camera camera, float perspectiveScale = 1f)
    {
        gumCamera.Zoom = ResolveZoom(camera) * perspectiveScale;
        gumCamera.ClientWidth = camera.Viewport.Width;
        gumCamera.ClientHeight = camera.Viewport.Height;
        gumCamera.ClientLeft = camera.Viewport.X;
        gumCamera.ClientTop = camera.Viewport.Y;
    }

    /// <inheritdoc/>
    public void End(SpriteBatch spriteBatch)
    {
        if (_openScale == null) return;
        _openScale = null;
        _inner!.End();
        // Leave Gum's shared camera at the camera's own zoom, whatever depth was drawn last.
        SyncCursorCamera(RenderingLibrary.SystemManagers.Default.Renderer.Camera, _camera!);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads <c>Renderer.Self.RenderStateChangeStatistics.DrawCallCount</c> — Gum's own
    /// backend-neutral GPU draw-call count, covering both its <c>SpriteBatch</c> and
    /// Apos.Shapes work, reset once per host frame (see <see cref="Begin"/>) and accumulated
    /// across every camera/overlay cycle in that frame.
    /// </remarks>
    public int InternalDrawCallCount => NativeRenderer.Self.RenderStateChangeStatistics.DrawCallCount;

    /// <summary>
    /// Draws a Gum element within an active Begin/End block. Consecutive elements with the same
    /// <paramref name="perspectiveScale"/> batch together; a different one flushes.
    /// </summary>
    /// <param name="perspectiveScale">Extra zoom for this element; see <see cref="GumRenderable.GetPerspectiveScale"/>.</param>
    /// <param name="allowFontRebuild">False keeps oversampled text on the font it already has.</param>
    internal void DrawElement(GraphicalUiElement element, float perspectiveScale, bool allowFontRebuild)
    {
        OpenInner(perspectiveScale);
        if (allowFontRebuild)
        {
            _inner!.Draw(element);
            return;
        }

        // Gum decides on a rebuild inside Draw.
        float threshold = TextRuntime.OversamplingRegenerateThresholdPixels;
        TextRuntime.OversamplingRegenerateThresholdPixels = float.MaxValue;
        try
        {
            _inner!.Draw(element);
        }
        finally
        {
            TextRuntime.OversamplingRegenerateThresholdPixels = threshold;
        }
    }
}
