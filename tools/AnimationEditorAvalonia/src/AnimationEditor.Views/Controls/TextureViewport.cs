using AnimationEditor.App.Theming;
using AnimationEditor.Core.Input;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using AnimationEditor.Views.Services;
using SkiaSharp;
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.App.Controls;

/// <summary>
/// Immutable snapshot of the editing-agnostic viewport state (texture, camera, grid), captured on
/// the UI thread so the render thread can read it safely. Derived viewports add their own overlay
/// data via a subclass and draw it through <see cref="DrawOverlay"/>.
/// </summary>
public class TextureViewportSnapshot
{
    // SKImage (not SKBitmap) — immutable and explicitly safe to read on the
    // Avalonia render thread while the UI thread holds the source bitmap.
    public SKImage? Image;
    public int ImageWidth, ImageHeight;
    public float PanX, PanY, Zoom;
    public bool ShowGrid;
    public TileGrid Grid;
    public double Width, Height;

    /// <summary>
    /// Editing overlay, drawn AFTER the base layers (texture/outline/grid), on the render thread,
    /// from the immutable data captured on this snapshot. Null for a plain viewer.
    /// </summary>
    public Action<SKCanvas, TextureViewportSnapshot>? DrawOverlay;

    /// <summary>
    /// Texture-space rect → screen-space using this snapshot's captured camera (render-thread safe).
    /// Shared by wireframe and PNG-diff overlays so each control doesn't re-wrap
    /// <see cref="CanvasTransform.TextureRectToScreen"/>.
    /// </summary>
    public SKRect TextureRectToScreen(SKRect r)
    {
        var (l, t, rr, b) = CanvasTransform.TextureRectToScreen(
            r.Left, r.Top, r.Right, r.Bottom, PanX, PanY, Zoom);
        return new SKRect(l, t, rr, b);
    }
}

/// <summary>
/// Avalonia + SkiaSharp control that displays a texture under a manual pan/zoom camera, with
/// analytic pan clamping (#422), smooth wheel zoom (#425), middle-mouse / Alt-left panning,
/// an optional grid overlay, canvas-palette theming, and render diagnostics. It owns every
/// editing-agnostic viewport behavior so both the wireframe editor and the read-only PNG viewer
/// share one implementation.
/// <para>
/// Coordinate systems:
///   Texture-space — pixel coords (0,0)→(W,H) inside the loaded bitmap.
///   Screen-space  — pixel coords within the control bounds (origin = top-left of control).
///   Transform: screenX = panX + textureX * zoom
/// </para>
/// <para>
/// Subclasses add editing on top via <see cref="OnTextureLoaded"/>, <see cref="BuildSnapshot"/>,
/// and the <c>OnEditPointer*</c> hooks — the base handles pan/zoom before any of those fire.
/// </para>
/// </summary>
public class TextureViewport : Control, IZoomTarget, IPanScrollTarget, IWheelInputTarget
{
    // ── Inner types ───────────────────────────────────────────────────────────

    // Skia GPU resource-cache budget. The sheet's GPU texture (a 4096² sheet is ~64 MB) must fit
    // in this budget to stay cached across frames; otherwise Skia evicts and re-uploads it every
    // frame, which is what made zoomed-out drawing crawl (#514). Letting Skia own the cache (rather
    // than hand-holding an SKImage.ToTextureImage) also means Skia re-uploads correctly after a
    // context purge — e.g. when a menu popup opens — so the texture never goes dangling/blank.
    private const long GpuResourceCacheBytes = 512L * 1024 * 1024;

    private sealed class DrawOp : ICustomDrawOperation
    {
        private readonly TextureViewportSnapshot _s;
        private readonly CanvasPalette _palette;
        private readonly RollingAverage? _drawTimes;   // non-null only when diagnostics are on
        private readonly GpuCacheReadings _gpuCache;

        public DrawOp(TextureViewportSnapshot s, CanvasPalette palette, RollingAverage? drawTimes,
            GpuCacheReadings gpuCache)
        {
            _s = s; _palette = palette; _drawTimes = drawTimes; _gpuCache = gpuCache;
            Bounds = new Rect(0, 0, s.Width, s.Height);
        }

        public Rect Bounds { get; }
        public bool HitTest(Point p) => true;
        public bool Equals(ICustomDrawOperation? other) => false;
        // _s.Image is the control's shared, cached SKImage — owned by the control, NOT this op —
        // so the op must not dispose it. Its lifetime is managed in LoadTexture via deferred drop.
        public void Dispose() { }

        public void Render(ImmediateDrawingContext ctx)
        {
            var lease = ctx.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease();
            if (lease is null) return;
            using (lease)
            {
                // Raise the GPU cache budget so Skia retains the sheet's texture across frames
                // instead of re-uploading it (#514). Idempotent — the setter just stores the cap.
                if (lease.GrContext is { } gr)
                {
                    if (gr.GetResourceCacheLimit() < GpuResourceCacheBytes)
                        gr.SetResourceCacheLimit(GpuResourceCacheBytes);

                    // #949: publish the cache size so the memory probe can attribute native
                    // growth. Counter reads only — no GPU work, safe to do every frame.
                    gr.GetResourceCacheUsage(out _, out long usedBytes);
                    _gpuCache.Report(usedBytes, gr.GetResourceCacheLimit());
                }

                DrawTimeOverlay.TimeAndDraw(lease, _drawTimes,
                    canvas => RenderSk(canvas, _s, _palette));
            }
        }

        // ── Static rendering logic ────────────────────────────────────────────

        internal static void RenderSk(SKCanvas canvas, TextureViewportSnapshot s, CanvasPalette palette)
        {
            canvas.Clear(palette.Background);

            if (s.Image != null)
            {
                var dest = new SKRect(
                    s.PanX, s.PanY,
                    s.PanX + s.ImageWidth * s.Zoom,
                    s.PanY + s.ImageHeight * s.Zoom);

                // Texture image — point sampling when zoomed ≥ 1× for pixel-art fidelity.
                // s.Image is a GPU-resident texture on the accelerated path (see DrawOp.Render),
                // so sampling this 4096² sheet is constant-time instead of re-uploading the visible
                // slice from CPU memory every frame — the #514 zoom-out cost.
                var sampling = s.Zoom >= 1f
                    ? new SKSamplingOptions(SKFilterMode.Nearest)
                    : new SKSamplingOptions(SKFilterMode.Linear);
                canvas.DrawImage(s.Image, dest, sampling);

                // Outline around whole texture
                using var outlinePaint = new SKPaint
                {
                    Color = palette.TextureOutline,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1f
                };
                canvas.DrawRect(dest, outlinePaint);

                // Grid overlay
                if (s.ShowGrid && s.Grid.IsValid)
                    DrawGrid(canvas, s, dest, palette);
            }

            // Editing overlay (frames, handles, preview, origin) — drawn on top of the base layers
            // from immutable snapshot data, using the same pan/zoom the base layers used.
            s.DrawOverlay?.Invoke(canvas, s);
        }

        // Every 4th line is drawn as a "major" line (brighter/thicker) so distances are
        // easier to eyeball at a glance, like graph paper (#539).
        private const int MajorGridLineInterval = 4;

        private static void DrawGrid(SKCanvas canvas, TextureViewportSnapshot s, SKRect textureDest, CanvasPalette palette)
        {
            // Fine (minor) lines fade out as the camera zooms out — dense minor lines look
            // like noise at low zoom (#720). Major lines always render at full opacity.
            float fineAlphaFactor = GridFadeCalculator.MinorLineAlphaFactor(s.Zoom);
            byte minorAlpha = (byte)Math.Clamp(MathF.Round(palette.GridLineMinor.Alpha * fineAlphaFactor), 0f, 255f);

            using var minorPaint = new SKPaint
            {
                Color        = palette.GridLineMinor.WithAlpha(minorAlpha),
                Style        = SKPaintStyle.Stroke,
                StrokeWidth  = 0.5f,
                IsAntialias  = true
            };
            using var majorPaint = new SKPaint
            {
                Color        = palette.GridLineMajor,
                Style        = SKPaintStyle.Stroke,
                StrokeWidth  = 1f,
                IsAntialias  = true
            };
            // One line per cell start (cell + spacing apart); margin only shifts the origin. The
            // lines stay locked to the texture origin (PanX/PanY) either way.
            float stepX = MathF.Max(1f, s.Grid.StrideX * s.Zoom);
            float stepY = MathF.Max(1f, s.Grid.StrideY * s.Zoom);

            // Full viewport (not just textureDest) so empty canvas around the sheet still shows
            // the grid.
            float viewL = 0f, viewT = 0f, viewR = (float)s.Width, viewB = (float)s.Height;
            float originX = s.PanX + s.Grid.Margin * s.Zoom;
            float originY = s.PanY + s.Grid.Margin * s.Zoom;

            // n = how many grid steps this line sits from the texture origin (PanX/PanY). The
            // major/minor pattern must key off n, not off "which line is first visible" — the
            // latter shifts the pattern's phase every time the camera pans (#701).
            (float pos, int n) FirstLine(float origin, float viewMin, float step)
            {
                int n = (int)MathF.Ceiling((viewMin - origin) / step);
                return (origin + n * step, n);
            }

            // C#'s % can return negative for negative n; fold it into [0, interval).
            bool IsMajor(int n) => ((n % MajorGridLineInterval) + MajorGridLineInterval) % MajorGridLineInterval == 0;

            // n is an exact multiple of MajorGridLineInterval whenever IsMajor(n) is true, so
            // this division is exact regardless of sign.
            bool IsMajorVisible(int n) => GridFadeCalculator.IsMajorLineVisible(n / MajorGridLineInterval, s.Zoom);

            var (xStart, xIndex) = FirstLine(originX, viewL, stepX);
            for (float x = xStart; x <= viewR; x += stepX, xIndex++)
            {
                bool major = IsMajor(xIndex);
                if (major && !IsMajorVisible(xIndex)) continue;
                if (major || minorAlpha > 0)
                    canvas.DrawLine(x, viewT, x, viewB, major ? majorPaint : minorPaint);
            }

            var (yStart, yIndex) = FirstLine(originY, viewT, stepY);
            for (float y = yStart; y <= viewB; y += stepY, yIndex++)
            {
                bool major = IsMajor(yIndex);
                if (major && !IsMajorVisible(yIndex)) continue;
                if (major || minorAlpha > 0)
                    canvas.DrawLine(viewL, y, viewR, y, major ? majorPaint : minorPaint);
            }

            // Keep textureDest referenced so callers/tests that pass it stay valid; the full-
            // viewport pass supersedes the old texture-only clip.
            _ = textureDest;
        }
    }

    // ── Fields ────────────────────────────────────────────────────────────────

    protected SKBitmap? _bitmap;
    // Immutable GPU-uploadable copy of _bitmap, built on the UI thread and
    // safe to draw from the Avalonia render thread.
    private SKImage? _image;
    protected string? _loadedTexturePath;
    // Real on-disk case of _loadedTexturePath (which is lowercased -- see LoadedTexturePath's
    // doc comment). Kept in lockstep with _loadedTexturePath so callers that persist the path
    // (e.g. MainWindow.OnFrameCreatedFromRegion) never write a lowercased texture name (#941).
    private string? _loadedTexturePathCasePreserved;

    private string? _requestedTexturePath;

    // Bumped by every load/swap so an in-flight LoadTextureAsync decode that finishes after a newer
    // load can detect it was superseded and discard its result instead of painting stale pixels.
    private int _textureLoadId;

    protected float _zoom = 1f;
    // Camera pan: the screen position (within the control's viewport) of texture pixel (0,0).
    // screenX = panX + textureX * zoom. Clamped analytically by ClampCamera — there is no
    // ScrollViewer; the control IS the viewport and two ScrollBars are driven from this pan.
    protected float _panX, _panY;

    // ── Smooth (animated) wheel zoom (#425 / #802) ────────────────────────────
    // ZoomAnimator owns target/pivot/timer; this control supplies ZoomToward and a settle-tick
    // snap onto the exact target scalar.
    private readonly ZoomAnimator _zoomAnimator;
    private readonly PanZoomWheelInput _wheelInput;

    protected bool _showGrid;
    protected TileGrid _grid = TileGrid.Uniform(16);

    // Set when LoadTexture/CenterTexture ran before the control had a real viewport
    // (Bounds not yet laid out); the first SizeChanged with valid Bounds re-centers.
    private bool _needsInitialCenter;

    // ── Render diagnostics (#514): one overlay, toggled at runtime by F3 / Help menu ──
    // When enabled the panel shows the rolling-average Skia render time (ms/frame + fps, drawn
    // top-left inside the custom draw op) AND a camera-stats panel stacked below it. This is THE
    // panel to watch for the #514 slowdown — panning/zooming a large sheet redraws it (60fps during
    // smooth-zoom). Toggle via DiagnosticsEnabled; MainWindow wires F3 and the Help menu item.
    private readonly DiagnosticsOverlayHost _diagnostics;
    private static readonly Typeface _dbgTypeface = new("Consolas, Courier New");
    // ImmutableSolidColorBrush has no thread affinity and is safe to use from the compositor thread.
    private static readonly IImmutableBrush _dbgBg = new ImmutableSolidColorBrush(Color.FromArgb(210, 0, 0, 0));
    private static readonly IImmutableBrush _dbgFg = new ImmutableSolidColorBrush(Color.FromRgb(0, 255, 80));

    // Neutral canvas/grid/outline colors for the active theme variant. Refreshed from
    // ActualThemeVariant on every render and whenever the variant changes.
    private CanvasPalette _palette = CanvasPalette.Dark;

    /// <summary>The canvas colors the base layers are drawn with, for subclasses that draw a second image.</summary>
    private protected CanvasPalette Palette => _palette;

    private uint? _canvasBackgroundOverride;

    private bool _isPanning;
    private Point _panAnchor;
    private float _panAnchorX, _panAnchorY;

    private TextureCameraMemory _cameraMemory = new();
    private bool _memoryRebound;

    // The texture (lowercased) the live camera was set for: the last one that was actually shown.
    private string? _cameraTexturePath;

    /// <summary>
    /// Where this viewport remembers its camera per texture. The host binds it to the active tab's memory, so the
    /// camera for a document is decided in one place. Binding a different memory makes the next texture load
    /// (including a load of the texture already showing) take its camera from it.
    /// </summary>
    public TextureCameraMemory CameraMemory
    {
        get => _cameraMemory;
        set
        {
            if (ReferenceEquals(_cameraMemory, value)) return;
            _cameraMemory = value;
            _memoryRebound = true;
        }
    }

    /// <summary>Remembers the live camera for the texture on screen, before the memory is rebound to another tab.</summary>
    public void RememberLiveCamera()
    {
        if (_loadedTexturePath != null)
            _cameraMemory.Remember(_loadedTexturePath, new TextureCamera(_panX, _panY, _zoom));
    }

    // For the texture already showing. The camera it is showing with stays as it is, inside the clamp band or not: that is
    // a tab that was left and came back with nothing shown in between (the other one's file did not load).
    private void ApplyReboundCamera(string norm)
    {
        if (_cameraMemory.Remembers(norm, new TextureCamera(_panX, _panY, _zoom)))
            _memoryRebound = false;
        else
            ApplyRememberedCamera(norm);
    }

    // Applies the memory's camera for `norm`, or centres the texture when it has none.
    private void ApplyRememberedCamera(string norm)
    {
        _memoryRebound = false;
        _cameraTexturePath = norm;
        if (_cameraMemory.Take(norm, out bool fromSeed) is not { } cam)
        {
            CenterTexture();
            return;
        }

        CancelZoomAnimation();
        (_panX, _panY, _zoom) = (cam.PanX, cam.PanY, Math.Clamp(cam.Zoom, CanvasTransform.MinZoom, CanvasTransform.MaxZoom));
        // A camera remembered in an earlier viewport is re-clamped to this one; a seeded one is applied as saved.
        if (!fromSeed)
            ClampCamera();
        InvalidateVisual();
        RaiseViewChanged();
        RaiseZoomChanged();
    }

    // ── Public properties ─────────────────────────────────────────────────────

    /// <summary>
    /// Lowercased, slash-normalized absolute path of the currently displayed texture, or null.
    /// This is a comparison/cache key only (see <see cref="LoadTexture(string?)"/>'s
    /// <c>norm</c>) -- it does NOT reflect the real on-disk case. Callers that persist the path
    /// (saving a frame's TextureName, displaying it to the user) must use
    /// <see cref="LoadedTexturePathCasePreserved"/> instead, or a case-sensitive filesystem
    /// (Linux) will fail to find the file later (#941).
    /// </summary>
    public string? LoadedTexturePath => _loadedTexturePath;

    /// <summary>Absolute path of the currently displayed texture in its real on-disk case, or null.</summary>
    public string? LoadedTexturePathCasePreserved => _loadedTexturePathCasePreserved;

    /// <summary>
    /// Absolute path (real case) of the texture the view was last asked to show, or null. Unlike
    /// <see cref="LoadedTexturePath"/> it stays when that file could not be decoded, so a later change to it is
    /// recognised as a change to this view's texture.
    /// </summary>
    public string? RequestedTexturePath => _requestedTexturePath;

    /// <summary>Pixel dimensions of the loaded bitmap (0×0 when nothing is loaded).</summary>
    public (int Width, int Height) BitmapSize =>
        _bitmap is null ? (0, 0) : (_bitmap.Width, _bitmap.Height);

    /// <summary>Current zoom factor (1.0 = 100 %).</summary>
    public float Zoom => _zoom;

    /// <summary>
    /// Optional user-chosen canvas background as a packed <c>0xAARRGGBB</c> value; <c>null</c>
    /// follows the theme. Setting it re-resolves the palette and repaints. Chrome (grid, rulers,
    /// outline) stays theme-driven.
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

    private readonly GpuCacheReadings _gpuCache = new();

    /// <summary>
    /// Skia GPU resource-cache readings published by the render thread, for the memory probe
    /// (issue #949). Reads -1 until the first accelerated frame draws.
    /// </summary>
    internal GpuCacheReadings GpuCache => _gpuCache;

    /// <summary>
    /// Shows/hides the render-diagnostics overlay (draw-time readout + camera stats). Toggled at
    /// runtime from MainWindow (F3 and the Help ▸ Show Render Diagnostics menu item).
    /// </summary>
    public bool DiagnosticsEnabled
    {
        get => _diagnostics.Enabled;
        set => _diagnostics.Enabled = value;
    }

    // Camera-stats panel. Sits below the ms/frame box (drawn by the custom op via DrawTimeOverlay),
    // so it starts at TopOffset to avoid overlapping it — both are left-aligned under one toggle.
    private void DrawDebugOverlay(DrawingContext ctx)
    {
        if (!_diagnostics.Enabled) return;
        int bmpW = _bitmap?.Width  ?? 0;
        int bmpH = _bitmap?.Height ?? 0;

        var lines = new[]
        {
            "── WIREFRAME (F3 to hide) ──",
            $"zoom          {_zoom * 100f,7:F1}%",
            $"panXY         X={_panX,7:F1}  Y={_panY:F1}",
            $"viewport      {Bounds.Width:F0} × {Bounds.Height:F0}",
            $"content       {bmpW * _zoom:F0} × {bmpH * _zoom:F0}",
            $"isPanning     {_isPanning}",
        };

        const double fsz  = 12;
        const double lineH = 15;
        const double padX  = 6;
        const double padY  = 4;
        const double topOffset = 28;   // clears the ms/frame box the draw op renders at the top
        double panelW = 310;
        double panelH = lines.Length * lineH + padY * 2;

        ctx.FillRectangle(_dbgBg, new Rect(0, topOffset, panelW, panelH));
        double y = topOffset + padY;
        foreach (var line in lines)
        {
            ctx.DrawText(new FormattedText(
                line, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                _dbgTypeface, fsz, _dbgFg), new Point(padX, y));
            y += lineH;
        }
    }

    // ── Events ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Fired after every zoom change. Payload is the new zoom as a percentage (e.g. 100f = 100 %).
    /// </summary>
    public event Action<float>? ZoomChanged;

    /// <summary>
    /// Raised with a user-facing message when an image file could not be shown for a reason the
    /// user can act on, such as being too large to decode (#1552). Not raised for a missing or
    /// corrupt file, which callers report their own way.
    /// </summary>
    public event Action<string>? TextureLoadError;

    /// <summary>Fired when the user finishes a pan gesture (pointer released after drag).</summary>
    public event Action<float, float>? PanChanged;

    /// <summary>
    /// Fired whenever the camera (pan, zoom) or the viewport size changes, so the host can
    /// refresh the two <c>ScrollBar</c>s from <see cref="GetScrollBarRanges"/>. Distinct from
    /// <see cref="PanChanged"/>, which fires only on pan-gesture completion for persistence.
    /// </summary>
    public event Action? ViewChanged;

    protected void RaiseViewChanged() => ViewChanged?.Invoke();

    /// <summary>Raises <see cref="ZoomChanged"/> with the current zoom as a percentage, so a bound
    /// zoom combo re-syncs. Subclasses call this after changing <see cref="_zoom"/> directly.</summary>
    protected void RaiseZoomChanged() => ZoomChanged?.Invoke(_zoom * 100f);

    /// <summary>
    /// When non-null, mouse-wheel zoom steps through these preset percentages instead of
    /// applying a raw ×1.25 / ÷1.25 multiplier.  Set by <c>MainWindow</c> on startup.
    /// <para>
    /// Standalone controls (no <c>MainWindow</c>) leave this null and retain the legacy
    /// multiplier behaviour, which is still useful in precision-zoom tests.
    /// </para>
    /// </summary>
    public int[]? WheelZoomPresets { get; set; }

    // ── Constructor ───────────────────────────────────────────────────────────

    public TextureViewport()
    {
        ClipToBounds = true;
        Focusable = true;
        _diagnostics = new DiagnosticsOverlayHost(InvalidateVisual);
        _zoomAnimator = new ZoomAnimator(
            () => _zoom,
            (px, py, factor) => ZoomToward(px, py, factor),
            z => _zoom = z,
            () => WheelZoomPresets);
        _wheelInput = new PanZoomWheelInput(
            PanBy,
            (px, py, notches) => _zoomAnimator.Wheel(px, py, notches),
            () => PanChanged?.Invoke(_panX, _panY));
        _wheelInput.AttachPinch(this, this);

        // Repaint when the app theme variant changes so the canvas/grid/outline colors update.
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();

        // A resize changes the viewport, hence the pan clamp and scrollbar range — re-clamp the
        // camera and refresh the host's scrollbars. If centering was deferred because the control
        // had no real viewport yet (Bounds not laid out), do it now.
        SizeChanged += (_, _) =>
        {
            if (_needsInitialCenter && Bounds.Width > 1 && _bitmap != null)
                CenterTexture();
            else
                ClampCamera();
            RaiseViewChanged();
        };

        // Stop the smooth-zoom and diagnostics timers if the control leaves the tree.
        DetachedFromVisualTree += (_, _) => { _zoomAnimator.StopTimer(); _diagnostics.Stop(); };
    }

    // ── Camera clamping + scrollbar integration ───────────────────────────────

    /// <summary>
    /// Clamps the camera pan so the texture's far edge can reach the viewport centre but no
    /// further — the texture is never scrolled fully out of view, yet any texture point can be
    /// brought to the centre. Pure analytic clamp (<see cref="CanvasTransform.ClampWireframePan"/>)
    /// — no ScrollViewer extent dependency, which is what makes a symmetric zoom in/out an exact
    /// round-trip (#422). No-op until layout has produced a real viewport (<c>Bounds.Width &gt; 1</c>)
    /// or with no texture.
    /// </summary>
    protected void ClampCamera()
    {
        if (_bitmap == null || Bounds.Width <= 1) return;
        (_panX, _panY) = CanvasTransform.ClampWireframePan(
            _panX, _panY, (float)Bounds.Width, (float)Bounds.Height,
            _bitmap.Width, _bitmap.Height, _zoom);
    }

    /// <summary>
    /// Scrollbar (Minimum, Maximum, Value, ViewportSize) for each axis, derived from the
    /// current pan, viewport, and texture size. <c>MainWindow</c> applies these to the two
    /// <c>ScrollBar</c>s; the value axis is the negation of the pan axis (see
    /// <see cref="PanScrollBar"/>). Returns a degenerate (zero) range before layout has run
    /// or with no texture loaded.
    /// </summary>
    public (ScrollBarRange Horizontal, ScrollBarRange Vertical) GetScrollBarRanges()
    {
        float viewW = (float)Bounds.Width;
        float viewH = (float)Bounds.Height;
        if (_bitmap == null || viewW <= 1 || viewH <= 1)
            return (new ScrollBarRange(0f, 0f, 0f, 1f), new ScrollBarRange(0f, 0f, 0f, 1f));

        // Centre-relative pan: pan_c = panX − viewW/2; content extent (origin = texture
        // top-left) is [0, bitmap × zoom]; padding −viewport/2 matches ClampWireframePan's band.
        return (
            PanScrollBar.FromPan(_panX - viewW / 2f, viewW, 0f, _bitmap.Width  * _zoom, -viewW / 2f),
            PanScrollBar.FromPan(_panY - viewH / 2f, viewH, 0f, _bitmap.Height * _zoom, -viewH / 2f));
    }

    /// <summary>Sets the horizontal pan from a scrollbar value (see <see cref="PanScrollBar"/>)
    /// and repaints. Clamped defensively to the pan band.</summary>
    public void SetPanX(float scrollValue)
    {
        _panX = PanScrollBar.PanFromValue(scrollValue) + (float)Bounds.Width / 2f;
        ClampCamera();
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>Sets the vertical pan from a scrollbar value (see <see cref="PanScrollBar"/>)
    /// and repaints. Clamped defensively to the pan band.</summary>
    public void SetPanY(float scrollValue)
    {
        _panY = PanScrollBar.PanFromValue(scrollValue) + (float)Bounds.Height / 2f;
        ClampCamera();
        InvalidateVisual();
        RaiseViewChanged();
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Loads <paramref name="filePath"/> as the displayed texture. Returns <c>true</c> when the
    /// texture is shown (or when <paramref name="filePath"/> is empty, an intentional clear);
    /// returns <c>false</c> when a non-empty path could not be displayed — the file is missing,
    /// or it exists but cannot be decoded as an image (corrupt/truncated/mislabeled/locked).
    /// On failure the control is left in a coherent unloaded state. Callers that persist the
    /// texture name should commit it only when this returns <c>true</c>, so a file the editor
    /// can't display never gets saved into the .achx (issue #479).
    /// <para>
    /// Saves the camera position for the old texture and restores it for the new one. Fires
    /// <see cref="OnTextureLoaded"/> at the end of every path so subclasses can rebuild their
    /// editing state.
    /// </para>
    /// </summary>
    public bool LoadTexture(string? filePath)
    {
        // Lowercased + slash-normalized form used only for cache-key comparison and the
        // _loadedTexturePath identity that downstream filter code keys on. The case-preserving
        // form is what actually goes to the filesystem (Linux is case-sensitive).
        string? norm = string.IsNullOrEmpty(filePath) ? null : new FilePath(filePath).Standardized;
        string? casePreserved = string.IsNullOrEmpty(filePath) ? null : new FilePath(filePath).StandardizedCaseSensitive;
        _requestedTexturePath = casePreserved;

        // Any load supersedes an in-flight async decode (LoadTextureAsync) so it can't paint late.
        _textureLoadId++;

        if (_loadedTexturePath == norm)
        {
            // A newly bound memory (another tab showing the same texture) still decides the camera.
            if (_memoryRebound && norm != null && _bitmap != null)
                ApplyReboundCamera(norm);
            // Texture hasn't changed, but the selected frame may have, so update frame rects.
            OnTextureLoaded(_bitmap);
            return true;
        }

        BeginTextureSwap(norm, casePreserved);

        if (casePreserved != null && File.Exists(casePreserved))
        {
            var decodedSync = SkiaFileDecoder.DecodeFile(casePreserved, out string? decodeError);
            return InstallDecodedTexture(decodedSync, norm!, decodeError);
        }

        // casePreserved == null means filePath was empty: an intentional clear (success).
        // A non-empty path that isn't on disk is a load failure.
        OnTextureLoaded(_bitmap);
        return casePreserved == null;
    }

    /// <summary>
    /// Like <see cref="LoadTexture(string?)"/>, but decodes the file off the UI thread so opening a
    /// large image doesn't block. The view blanks immediately (fires <see cref="OnTextureLoaded"/>
    /// with null so a subclass can show a loading state); the decoded image appears when ready. A
    /// newer <see cref="LoadTexture(string?)"/> / <see cref="LoadTextureAsync"/> / <see cref="ShowDecodedTexture"/>
    /// supersedes an in-flight decode so it never paints late. Returns true when the image is shown,
    /// false on decode failure, supersession, or a clear-to-missing.
    /// </summary>
    public async Task<bool> LoadTextureAsync(string? filePath)
    {
        string? norm = string.IsNullOrEmpty(filePath) ? null : new FilePath(filePath).Standardized;
        string? casePreserved = string.IsNullOrEmpty(filePath) ? null : new FilePath(filePath).StandardizedCaseSensitive;
        _requestedTexturePath = casePreserved;

        int loadId = ++_textureLoadId;

        if (_loadedTexturePath == norm && _bitmap != null)
        {
            if (_memoryRebound && norm != null)
                ApplyReboundCamera(norm);
            OnTextureLoaded(_bitmap);
            return true;
        }

        BeginTextureSwap(norm, casePreserved);
        OnTextureLoaded(null);   // blank now; a subclass can show "Loading…"
        InvalidateVisual();

        if (casePreserved == null || !File.Exists(casePreserved))
            return casePreserved == null;   // empty path = intentional clear (success); missing = failure

        // Read + decode off the UI thread: the file read for a large sheet is itself worth moving
        // off the UI thread.
        var (decoded, decodeError) = await Task.Run(() =>
        {
            var bitmap = SkiaFileDecoder.DecodeFile(casePreserved, out string? error);
            return (bitmap, error);
        });

        if (loadId != _textureLoadId)
        {
            // Superseded by a newer load while we were decoding — drop this now-unwanted result.
            decoded?.Dispose();
            return false;
        }

        return InstallDecodedTexture(decoded, norm!, decodeError);
    }

    // Saves the leaving texture's camera, sets the new identity, and blanks the current image so the
    // view is empty until the (possibly async) decode installs the new one.
    private void BeginTextureSwap(string? norm, string? casePreserved)
    {
        RememberLiveCamera();

        _loadedTexturePath = norm;
        _loadedTexturePathCasePreserved = casePreserved;
        // Drop (don't Dispose) the previous image: a render op on the compositor thread may still be
        // drawing it (BuildSnapshot shares _image directly). Releasing the reference lets GC reclaim
        // it once no in-flight draw holds it — deferred drop, mirroring ThumbnailService (#514).
        // The bitmap, by contrast, is never handed to a render op (the image carries its own pixel
        // copy from FromBitmap), so disposing it here stays safe.
        _image = null;
        _bitmap?.Dispose();
        _bitmap = null;
    }

    // Installs an already-decoded bitmap as the current texture and restores/centers the camera for
    // `norm`. Assumes BeginTextureSwap already set the identity and blanked the old image. Returns
    // false (clearing identity) when `decoded` is null — a decode failure (#479).
    private bool InstallDecodedTexture(SKBitmap? decoded, string norm, string? decodeError = null)
    {
        if (decoded == null)
        {
            // SKBitmap.Decode returns null (it does NOT throw) when the file exists but can't be
            // decoded — corrupt/truncated/mislabeled PNG, zero-byte file, or a locked file. Handing
            // null to SKImage.FromBitmap would crash the dispatcher (#479); stay unloaded instead.
            _loadedTexturePath = null;
            _loadedTexturePathCasePreserved = null;
            OnTextureLoaded(_bitmap);
            if (decodeError != null) TextureLoadError?.Invoke(decodeError);
            return false;
        }

        _bitmap = decoded;
        // Upload pixels into an immutable SKImage on the UI thread so the render thread never touches
        // the SKBitmap directly (SKCanvas.DrawBitmap on the render thread would AV).
        _image = SKImage.FromBitmap(decoded);

        ApplyRememberedCamera(norm);

        OnTextureLoaded(_bitmap);
        return true;
    }

    /// <summary>
    /// Replaces the displayed texture with an already-decoded in-memory <paramref name="bitmap"/>,
    /// taking ownership of it. Unlike <see cref="LoadTexture(string?)"/> this leaves the file-path
    /// identity and the saved-camera cache untouched and does not move the camera — used to show a
    /// historical git revision of the current PNG (#606) while the caller frames the change itself.
    /// Call <see cref="ForceReloadTexture"/> to return to the current on-disk file.
    /// </summary>
    public void ShowDecodedTexture(SKBitmap bitmap)
    {
        _textureLoadId++;   // supersede any in-flight async decode so it can't overwrite this
        // Deferred drop of the old image (a compositor draw may still hold it); the old bitmap is
        // never handed to a render op, so disposing it here is safe — mirrors LoadTexture.
        _image = null;
        _bitmap?.Dispose();
        _bitmap = bitmap;
        _image = SKImage.FromBitmap(bitmap);
        OnTextureLoaded(_bitmap);
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>
    /// Called at the end of every <see cref="LoadTexture"/> path (success, unchanged, clear, or
    /// decode failure) with the newly-loaded bitmap (null when the view is cleared or the decode
    /// failed). The base implementation does nothing; editing subclasses rebuild their per-texture
    /// state here (frame rects, magic-wand image) and repaint.
    /// </summary>
    protected virtual void OnTextureLoaded(SKBitmap? bitmap) { }

    /// <summary>
    /// Force-reload <see cref="RequestedTexturePath"/> from disk, bypassing the identity check, whether or not the
    /// last load of it worked. Use for PNG hot-reload when the file content changed but the path did not.
    /// Must be called on the UI thread.
    /// </summary>
    public void ForceReloadTexture()
    {
        // Reload by the case-preserved path: the lowercased identity only resolves on a
        // case-insensitive filesystem, and on Linux a hot reload found no file and went blank.
        var path = _requestedTexturePath;
        if (path == null) return;
        // LoadTexture only restores a saved camera when the camera memory has an entry for this
        // path, which is populated on cross-texture switches, not on the very first load of a
        // texture. Without saving/restoring here, a hot-reload of the only texture ever opened
        // would find no entry and fall through to CenterTexture(), resetting pan/zoom (#584).
        var savedCamera = (_panX, _panY, _zoom);
        _loadedTexturePath = null;   // clear identity so LoadTexture doesn't short-circuit
        bool hasCamera = _cameraTexturePath == new FilePath(path).Standardized;
        LoadTexture(path);
        // A texture that was missing or unreadable until now has no camera to keep; the load just gave it its first.
        if (!hasCamera) return;
        (_panX, _panY, _zoom) = savedCamera;
        ClampCamera();
        RaiseViewChanged();
        InvalidateVisual();
    }

    /// <summary>Set zoom by whole-number percentage (e.g. 100 = 1× fit). Zooms toward the
    /// centre of the viewport.</summary>
    public void SetZoomPercent(int percent)
    {
        CancelZoomAnimation();   // an explicit zoom overrides any in-flight wheel ease
        float newZoom = Math.Clamp(percent / 100f, CanvasTransform.MinZoom, CanvasTransform.MaxZoom);
        ZoomToward((float)Bounds.Width / 2f, (float)Bounds.Height / 2f, newZoom / _zoom);
    }

    /// <summary>Toggle the grid overlay and set a plain square grid of <paramref name="cellSize"/>.</summary>
    public void SetGrid(bool show, int cellSize) => SetGrid(show, TileGrid.Uniform(cellSize));

    /// <summary>Toggle the grid overlay and set its full geometry -- a native tsx project's tile
    /// grid carries the tileset's margin and spacing, which also drive snapping.</summary>
    public void SetGrid(bool show, TileGrid grid)
    {
        _showGrid = show;
        _grid = grid;
        InvalidateVisual();
    }

    /// <summary>
    /// Directly sets the camera state (pan and zoom) exactly, without clamping — for tests that
    /// need a predictable, axis-aligned view and for restoring a persisted camera. A persisted
    /// camera that lands out of band is re-clamped on the next layout pass (SizeChanged).
    /// </summary>
    public void SetCamera(float panX, float panY, float zoom)
    {
        CancelZoomAnimation();
        _panX = panX;
        _panY = panY;
        _zoom = zoom;
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>Current grid show/size state. For tests.</summary>
    public (bool ShowGrid, int GridSize) GridState => (_showGrid, _grid.CellWidth);

    /// <summary>Full grid geometry, including a tsx tileset's margin/spacing. For tests.</summary>
    public TileGrid Grid => _grid;

    /// <summary>Camera state (panX, panY, zoom). panX/panY are the screen position of texture
    /// pixel (0,0): screenX = panX + textureX × zoom.</summary>
    public (float PanX, float PanY, float Zoom) CameraState => (_panX, _panY, _zoom);

    // ── Viewport test API ─────────────────────────────────────────────────────

    /// <summary>
    /// Test-only: starts a middle-mouse pan gesture with the anchor at the given
    /// <b>viewport-space</b> position. Call <see cref="SimulatePanMove"/> one or more
    /// times to continue the drag, then <see cref="SimulatePanEnd"/> when done.
    /// No-op when no bitmap is loaded.
    /// </summary>
    public void SimulatePanStart(float vpX, float vpY)
    {
        if (_bitmap is null) return;
        StartPan(new Point(vpX, vpY));
    }

    /// <summary>
    /// Test-only: continues an active pan gesture by supplying the current
    /// <b>viewport-space</b> mouse position. Drives the same pan-delta code path
    /// as <see cref="OnPointerMoved"/>. No-op when no pan is in progress.
    /// </summary>
    public void SimulatePanMove(float vpX, float vpY)
    {
        if (!_isPanning || _bitmap is null) return;
        UpdatePan(vpX, vpY);
    }

    /// <summary>Test-only: ends the pan gesture started by <see cref="SimulatePanStart"/>.</summary>
    public void SimulatePanEnd() => _isPanning = false;

    /// <summary>
    /// Test-only: simulates a single mouse-wheel zoom event toward the given
    /// <b>viewport-space</b> point. Mirrors <see cref="OnPointerWheelChanged"/>.
    /// <para><paramref name="factor"/> is the zoom scale factor (e.g. 1.25 to zoom in by one
    /// wheel notch, 1/1.25 to zoom out). This overload always applies the raw factor regardless
    /// of <see cref="WheelZoomPresets"/> — use it in tests that need deterministic pivot math.</para>
    /// </summary>
    public void SimulateWheelZoom(float vpX, float vpY, float factor) => ZoomToward(vpX, vpY, factor);

    /// <summary>
    /// Test-only: simulates one mouse-wheel notch toward the given <b>viewport-space</b> point
    /// using preset stepping (<see cref="WheelZoomPresets"/>) and runs the resulting smooth-zoom
    /// animation to completion synchronously, so the camera lands on its settled state. Use
    /// <see cref="SimulateWheelZoomBegin"/> instead to observe the animation mid-flight.
    /// </summary>
    public void SimulateWheelZoom(float vpX, float vpY, bool zoomIn)
    {
        _zoomAnimator.Begin(vpX, vpY, zoomIn);
        SettleZoomAnimation();
    }

    /// <summary>
    /// Test-only: begins a smooth wheel-zoom toward the <b>viewport-space</b> pivot WITHOUT
    /// settling, so a test can drive <see cref="StepZoomAnimation"/> tick-by-tick and observe the
    /// ease and retargeting. Mirrors the live <see cref="OnPointerWheelChanged"/> path.
    /// </summary>
    public void SimulateWheelZoomBegin(float vpX, float vpY, bool zoomIn) =>
        _zoomAnimator.Begin(vpX, vpY, zoomIn);

    /// <summary>True while a smooth wheel-zoom (#425) is easing toward its target. The host gates
    /// per-frame companion-file persistence on this so only the settled state is saved, not every
    /// intermediate tick.</summary>
    public bool IsZoomAnimating => _zoomAnimator.IsAnimating;

    /// <summary>Test-only: the zoom factor the in-flight animation is easing toward (1.0 = 100 %).</summary>
    public float TargetZoom => _zoomAnimator.Target;

    /// <summary>
    /// Advances the in-flight smooth zoom by <paramref name="dtSeconds"/>, easing toward the
    /// target via <see cref="ZoomChase"/> and applying each step through the pivot-preserving
    /// <see cref="ZoomToward"/>. Returns <c>true</c> while still animating, <c>false</c> once
    /// settled (at which point the timer is stopped). The live 60 fps timer calls this; tests
    /// call it directly for deterministic stepping.
    /// </summary>
    public bool StepZoomAnimation(float dtSeconds) => _zoomAnimator.Step(dtSeconds);

    /// <summary>Runs <see cref="StepZoomAnimation"/> to completion synchronously. Used by the
    /// instant test overloads and available to any caller that must force the settled state.</summary>
    public void SettleZoomAnimation() => _zoomAnimator.Settle();

    /// <summary>Test-only: current camera pan (screen position of texture pixel (0,0)).</summary>
    public (float X, float Y) PanOffset => (_panX, _panY);

    // ── Rendering ─────────────────────────────────────────────────────────────

    public override void Render(DrawingContext ctx)
    {
        UpdatePalette();
        var snap = BuildSnapshot(Bounds.Width, Bounds.Height);
        ctx.Custom(new DrawOp(snap, _palette, _diagnostics.ActiveSampler, _gpuCache));
        DrawDebugOverlay(ctx);
    }

    // ActualThemeVariant resolves Default to the concrete platform variant, so a simple
    // "is it Light?" check correctly handles the follow-system case.
    private void UpdatePalette() =>
        _palette = CanvasPalette.Resolve(ActualThemeVariant != ThemeVariant.Light, _canvasBackgroundOverride);

    /// <summary>
    /// Renders the current viewport state to an off-screen bitmap of the given size.
    /// The current camera (pan/zoom) is used exactly as-is, so call
    /// <see cref="LoadTexture"/> and optionally <see cref="CenterFitForSize"/> first.
    /// <para>
    /// Must be called on the UI thread (same thread that owns <see cref="LoadTexture"/>).
    /// Caller is responsible for disposing the returned bitmap.
    /// </para>
    /// </summary>
    public SKBitmap RenderToBitmap(int width, int height)
    {
        UpdatePalette();
        var snap   = BuildSnapshot(width, height);
        // snap.Image is the shared, control-owned _image (not a per-call clone) — must NOT be
        // disposed here, or the next live render would draw a disposed image (#514).
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        DrawOp.RenderSk(canvas, snap, _palette);
        return bitmap;
    }

    /// <summary>
    /// Sets the camera so the loaded texture is centered and 85 %-fitted inside
    /// a virtual viewport of <paramref name="width"/> × <paramref name="height"/> pixels.
    /// Use this before <see cref="RenderToBitmap"/> in tests that need a predictable view.
    /// </summary>
    public void CenterFitForSize(int width, int height)
    {
        if (_bitmap is null) return;
        CancelZoomAnimation();
        (_panX, _panY, _zoom) = CanvasTransform.CenterFit(
            _bitmap.Width, _bitmap.Height, width, height);
        InvalidateVisual();
    }

    /// <summary>
    /// Populates the editing-agnostic fields (texture, camera, grid, size) of
    /// <paramref name="snap"/>. Subclasses call this from their <see cref="BuildSnapshot"/>
    /// override, then add their own overlay data.
    /// </summary>
    protected void PopulateBaseSnapshot(TextureViewportSnapshot snap, double width, double height)
    {
        // Reuse the immutable image built once per load (issue #514). SKImage is safe to read on
        // the render thread, so a single instance serves every frame — NO per-op atlas copy.
        // 1665108 regressed this to a full bitmap.Copy() per op (67 MB/render on a 4096² sheet);
        // LoadTexture now drops (never synchronously disposes) the old image, so sharing it here
        // can't race a render op mid-draw.
        snap.Image       = _image;
        snap.ImageWidth  = _bitmap?.Width ?? 0;
        snap.ImageHeight = _bitmap?.Height ?? 0;
        // Snapped to device pixels + a tie-break bias for render (issue #1140 follow-up) -- the live _panX/_panY stay full precision
        // so repeated fit/clamp/zoom math never accumulates rounding error; only what's actually
        // drawn (and the frame-box overlay, via TextureRectToScreen using this same snapshot) is
        // snapped, so the image, grid, outline, and overlay all move together.
        float renderScaling = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0);
        (snap.PanX, snap.PanY) = CanvasTransform.SnapPanForPointSampling(_panX, _panY, _zoom, renderScaling);
        snap.Zoom        = _zoom;
        snap.ShowGrid    = _showGrid;
        snap.Grid        = _grid;
        snap.Width       = width;
        snap.Height      = height;
    }

    /// <summary>
    /// Builds the immutable snapshot the render thread draws from. The base builds only the
    /// editing-agnostic layers (texture/outline/grid); editing subclasses override to return a
    /// snapshot subclass with an overlay (frames, handles, preview).
    /// </summary>
    protected virtual TextureViewportSnapshot BuildSnapshot(double width, double height)
    {
        var snap = new TextureViewportSnapshot();
        PopulateBaseSnapshot(snap, width, height);
        return snap;
    }

    // ── Mouse input ───────────────────────────────────────────────────────────

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        // The control IS the viewport now (no ScrollViewer), so e.GetPosition(this) is the
        // viewport-space pivot. A mouse wheel smooth-zooms toward the next preset (#425); a touchpad
        // scroll pans (#1237, #1238).
        _wheelInput.HandleWheel(e, this);
    }

    /// <inheritdoc/>
    public IWheelSourceDetector WheelSourceDetector
    {
        get => _wheelInput.Detector;
        set => _wheelInput.Detector = value;
    }

    /// <summary>How long a scroll pan must be quiet before <see cref="PanChanged"/> fires.</summary>
    internal TimeSpan PanSettleDelay
    {
        get => _wheelInput.SettleDelay;
        set => _wheelInput.SettleDelay = value;
    }

    /// <summary>Moves the content by (<paramref name="dx"/>, <paramref name="dy"/>) viewport pixels,
    /// clamped to the pan band, as a touchpad scroll does.</summary>
    public void PanBy(float dx, float dy)
    {
        CancelZoomAnimation();   // a scroll pan takes over from any in-flight wheel ease
        _panX += dx;
        _panY += dy;
        ClampCamera();
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>Stops any in-flight wheel-zoom animation, holding the camera at its current value.
    /// Competing camera actions (pan, combo zoom, centre-on-frame, load) call this so they don't
    /// fight the easing timer.</summary>
    protected void CancelZoomAnimation() => _zoomAnimator.Cancel();

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();

        var props = e.GetCurrentPoint(this).Properties;
        var pos = e.GetPosition(this);

        if (PointerGestures.IsPanGesture(props.IsMiddleButtonPressed, props.IsLeftButtonPressed, e.KeyModifiers))
        {
            StartPan(pos);
            e.Pointer.Capture(this);
            return;
        }

        OnEditPointerPressed(e);
    }

    /// <summary>
    /// Editing hook fired from <see cref="OnPointerPressed"/> after the pan gesture is ruled out
    /// (not middle-mouse, not Alt+left). The base does nothing; editing subclasses implement
    /// selection / handle / create behavior here.
    /// </summary>
    protected virtual void OnEditPointerPressed(PointerPressedEventArgs e) { }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pos = e.GetPosition(this);

        if (_isPanning)
        {
            UpdatePan((float)pos.X, (float)pos.Y);
            return;
        }

        OnEditPointerMoved(e);
    }

    /// <summary>
    /// Editing hook fired from <see cref="OnPointerMoved"/> when no pan is in progress. The base
    /// does nothing; editing subclasses implement drag / hover behavior here.
    /// </summary>
    protected virtual void OnEditPointerMoved(PointerEventArgs e) { }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_isPanning)
        {
            _isPanning = false;
            PanChanged?.Invoke(_panX, _panY);
            e.Pointer.Capture(null);
        }

        OnEditPointerReleased(e);
    }

    /// <summary>
    /// Ends an in-progress pan when capture is stolen (another control taking capture fires this
    /// without a matching <c>PointerReleased</c>). Subclasses that track their own drag state should
    /// override and clear that state too — see <c>WireframeControl</c>.
    /// </summary>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_isPanning)
        {
            _isPanning = false;
            PanChanged?.Invoke(_panX, _panY);
        }
    }

    /// <summary>
    /// Editing hook fired from <see cref="OnPointerReleased"/> after the pan gesture (if any) is
    /// ended. The base does nothing; editing subclasses commit drags / record undo here.
    /// </summary>
    protected virtual void OnEditPointerReleased(PointerReleasedEventArgs e) { }

    // ── Pan gesture ───────────────────────────────────────────────────────────

    private void StartPan(Point pos)
    {
        CancelZoomAnimation();   // panning takes over from any in-flight wheel ease
        _isPanning = true;
        _panAnchor = pos;
        _panAnchorX = _panX;   // camera pan at drag start
        _panAnchorY = _panY;
    }

    /// <summary>
    /// Free-pan: shifts the camera by the pointer displacement since the drag started, then
    /// clamps to the valid pan band. <paramref name="vpX"/>/<paramref name="vpY"/> are
    /// viewport-space (the control IS the viewport — no ScrollViewer offset to compensate).
    /// </summary>
    private void UpdatePan(float vpX, float vpY)
    {
        _panX = _panAnchorX + (vpX - (float)_panAnchor.X);
        _panY = _panAnchorY + (vpY - (float)_panAnchor.Y);
        ClampCamera();
        InvalidateVisual();
        RaiseViewChanged();
    }

    /// <summary>
    /// Zooms toward the viewport-space pivot (<paramref name="sx"/>, <paramref name="sy"/>) by
    /// <paramref name="factor"/>, preserving the texture coordinate under the pivot, then clamps
    /// the camera to the valid pan band. The clamp is the pure analytic
    /// <see cref="CanvasTransform.ZoomWireframe"/> — no dependency on a layout-resolved extent,
    /// so a symmetric zoom in/out round-trips and the reachable bounds at a given zoom are
    /// identical regardless of zoom direction (#422). Subsumes the old #138/#319/#341 point
    /// fixes: the texture is never pushed off-edge and is always pannable to the viewport centre.
    /// </summary>
    private void ZoomToward(float sx, float sy, float factor)
    {
        if (_bitmap == null || Bounds.Width <= 1)
        {
            (_panX, _panY, _zoom) = CanvasTransform.ZoomToward(sx, sy, factor, _panX, _panY, _zoom);
        }
        else
        {
            (_panX, _panY, _zoom) = CanvasTransform.ZoomWireframe(
                sx, sy, factor, _panX, _panY, _zoom,
                (float)Bounds.Width, (float)Bounds.Height,
                _bitmap.Width, _bitmap.Height);
        }

        InvalidateVisual();
        RaiseZoomChanged();
        RaiseViewChanged();
    }

    // ── Coordinate transforms ─────────────────────────────────────────────────

    protected SKPoint ScreenToTexture(float sx, float sy)
    {
        var (tx, ty) = CanvasTransform.ScreenToTexture(sx, sy, _panX, _panY, _zoom);
        return new SKPoint(tx, ty);
    }

    protected SKRect ToScreen(SKRect r)
    {
        var (l, t, rr, b) = CanvasTransform.TextureRectToScreen(
            r.Left, r.Top, r.Right, r.Bottom, _panX, _panY, _zoom);
        return new SKRect(l, t, rr, b);
    }

    // ── Centering ─────────────────────────────────────────────────────────────

    private void CenterTexture()
    {
        if (_bitmap is null) return;
        CancelZoomAnimation();   // a fresh texture/centre overrides any in-flight wheel ease

        // Defer until layout has produced a real viewport; the first SizeChanged re-centers.
        if (Bounds.Width <= 1)
        {
            _needsInitialCenter = true;
            return;
        }
        _needsInitialCenter = false;

        // CenterFit returns the top-left pan that centres the bitmap inside the viewport at
        // 85 % fit — exactly the wireframe's pan convention, so it can be used directly.
        (_panX, _panY, _zoom) = CanvasTransform.CenterFit(
            _bitmap.Width, _bitmap.Height, (float)Bounds.Width, (float)Bounds.Height);
        ClampCamera();

        InvalidateVisual();
        RaiseViewChanged();
    }
}
