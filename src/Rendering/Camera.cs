using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FlatRedBall2.Math;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Gum.GueDeriving;
using NumericsVector2 = System.Numerics.Vector2;

namespace FlatRedBall2.Rendering;

/// <summary>
/// World-space view origin. The camera's <see cref="X"/>/<see cref="Y"/> sit at the center
/// of the visible area; <see cref="Left"/>/<see cref="Right"/>/<see cref="Top"/>/<see cref="Bottom"/>
/// derive from that center plus <see cref="OrthogonalWidth"/>/<see cref="OrthogonalHeight"/> and
/// <see cref="Zoom"/>.
/// <para>
/// Camera velocity and acceleration are integrated each frame by the engine
/// (same second-order kinematic step as <see cref="Entity"/>: <c>pos += vel*dt + acc*dt²/2</c>),
/// so a moving camera can be set up via <see cref="VelocityX"/>/<see cref="VelocityY"/> instead
/// of mutating <see cref="X"/>/<see cref="Y"/> by hand each frame.
/// </para>
/// <para>
/// <b>Y+ is up</b> in world space; the camera transform (see <see cref="GetTransformMatrix"/>)
/// flips Y to screen space (Y+ down) for rendering.
/// </para>
/// <para>
/// The camera owns the pixel grid (<c>1 / <see cref="PixelsPerUnit"/></c>), so it also owns pixel-snapping
/// of sprites: see <see cref="SnappedSprites"/>.
/// </para>
/// </summary>
public class Camera
{
    /// <summary>World-space X of the center of the visible area.</summary>
    public float X { get; set; }

    /// <summary>World-space Y of the center of the visible area (Y+ up).</summary>
    public float Y { get; set; }

    /// <summary>X velocity in world units / second. Integrated each frame by the engine.</summary>
    public float VelocityX { get; set; }

    /// <summary>Y velocity in world units / second (Y+ up). Integrated each frame by the engine.</summary>
    public float VelocityY { get; set; }

    /// <summary>X acceleration in world units / second². Integrated each frame by the engine.</summary>
    public float AccelerationX { get; set; }

    /// <summary>Y acceleration in world units / second² (Y+ up). Integrated each frame by the engine.</summary>
    public float AccelerationY { get; set; }

    /// <summary>Color cleared to the back buffer before any renderable draws. Default <c>Black</c>.</summary>
    public Color BackgroundColor { get; set; } = Color.Black;

    /// <summary>World units visible horizontally at <see cref="Zoom"/> = 1. Managed by the engine from <see cref="DisplaySettings"/>; use <see cref="Zoom"/> for runtime zoom.</summary>
    public int OrthogonalWidth { get; internal set; } = 1280;

    /// <summary>World units visible vertically at <see cref="Zoom"/> = 1. Managed by the engine from <see cref="DisplaySettings"/>; use <see cref="Zoom"/> for runtime zoom.</summary>
    public int OrthogonalHeight { get; internal set; } = 720;

    /// <summary>
    /// This camera's region inside the engine's host viewport, expressed as fractions of the
    /// host rect (0..1). Defaults to the full host rect. Set to <c>(0, 0, 0.5f, 1f)</c> for a
    /// left-half split-screen player, etc. The engine recomputes <see cref="Viewport"/> from
    /// this each frame, so resizing the window keeps the split clean automatically.
    /// <para>
    /// Aspect note: each camera's <see cref="OrthogonalWidth"/> is derived from its viewport's
    /// pixel aspect ratio. If you want a specific world aspect, pick normalized coordinates
    /// that produce that pixel aspect — there is no per-camera letterbox.
    /// </para>
    /// </summary>
    public NormalizedRectangle NormalizedViewport { get; set; } = NormalizedRectangle.FullViewport;

    /// <summary>World-space X coordinate of the left edge of the visible area. Accounts for <see cref="Zoom"/>.</summary>
    public float Left => X - OrthogonalWidth / (2f * Zoom);

    /// <summary>World-space X coordinate of the right edge of the visible area. Accounts for <see cref="Zoom"/>.</summary>
    public float Right => X + OrthogonalWidth / (2f * Zoom);

    /// <summary>World-space Y coordinate of the bottom edge of the visible area. Accounts for <see cref="Zoom"/> (Y+ up).</summary>
    public float Bottom => Y - OrthogonalHeight / (2f * Zoom);

    /// <summary>World-space Y coordinate of the top edge of the visible area. Accounts for <see cref="Zoom"/> (Y+ up).</summary>
    public float Top => Y + OrthogonalHeight / (2f * Zoom);

    /// <summary>
    /// Runtime zoom factor. Values greater than 1 zoom in (fewer world units visible);
    /// values less than 1 zoom out (more world units visible). Reset to 1 on each screen start —
    /// screens wanting a non-default starting zoom assign in <see cref="Screen.CustomInitialize"/>.
    /// Most games leave this at 1 and express their on-screen scale via the
    /// <see cref="DisplaySettings.PreferredWindowWidth"/>-vs-<see cref="DisplaySettings.ResolutionWidth"/> ratio;
    /// reserve runtime <c>Zoom</c> changes for cinematic effects (boss zoom-in, screen shake, etc.).
    /// </summary>
    public float Zoom { get; set; } = 1f;

    /// <summary>
    /// Turns on perspective: the distance from the camera to the <c>Z = 0</c> plane, in world units.
    /// <c>null</c> (the default) draws every object at the same scale whatever its Z.
    /// <para>
    /// While set, sprites, shapes, paths, tile layers and Gum added to an entity are scaled by
    /// <c>PerspectiveDistance / (PerspectiveDistance - AbsoluteZ)</c>, and their offset from
    /// <see cref="VanishingPoint"/> is scaled by the same amount. Higher Z is closer, matching draw order. <c>Z = 0</c> looks
    /// the same as with this off, and objects at or beyond this distance are behind the camera and are
    /// not drawn. A smaller distance exaggerates the depth effect.
    /// </para>
    /// <para>
    /// Z values picked only for draw order also change size and position while this is set. Keep them
    /// small relative to this distance, or order with <see cref="Layer"/> instead. <c>TileMap</c> spaces
    /// its layers 1 apart, so they get a slight parallax unless their Z is reassigned.
    /// </para>
    /// <para>
    /// Physics, collision, <see cref="Left"/>/<see cref="Right"/>/<see cref="Top"/>/<see cref="Bottom"/>
    /// and Gum added to a camera or screen ignore this.
    /// </para>
    /// </summary>
    public float? PerspectiveDistance { get; set; }

    /// <summary>
    /// The point far objects converge on while <see cref="PerspectiveDistance"/> is set, as fractions of
    /// this camera's viewport from its top-left corner (Y down, like <see cref="NormalizedViewport"/>).
    /// Default <c>(0.5, 0.5)</c>, the center.
    /// <para>
    /// Its Y is where the horizon of flat ground appears: <c>(0.5, 0.33)</c> puts it a third of the way
    /// down. Objects at <c>Z = 0</c> don't move when this changes. Values outside 0..1 are allowed.
    /// </para>
    /// </summary>
    public NumericsVector2 VanishingPoint { get; set; } = new(0.5f, 0.5f);

    /// <summary>
    /// Screen pixels per world unit, accounting for both the viewport size and <see cref="Zoom"/>.
    /// Use this for pixel-perfect calculations such as snapping camera position to the nearest pixel
    /// (<c>snapInterval = 1f / PixelsPerUnit</c>).
    /// </summary>
    public float PixelsPerUnit => _viewport.Height / (float)OrthogonalHeight * Zoom;

    private readonly HashSet<Sprite> _snappedSprites = new();

    /// <summary>
    /// Sprites whose <b>draw</b> position is rounded to this camera's pixel grid, so pixel art does not
    /// shimmer or show uneven texel widths while it moves at sub-pixel positions. The sprite's own
    /// <see cref="Sprite.X"/>/<see cref="Sprite.Y"/> (and physics, collision, attached shapes) are never
    /// changed; only the position handed to the renderer is.
    /// <para>
    /// The grid is this camera's screen pixels (<c>1 / <see cref="PixelsPerUnit"/></c> world units),
    /// measured from the camera's own position, and the sprite's left and bottom edges are the ones
    /// aligned to it. It is per camera: in split-screen each camera rounds on its own grid and zoom.
    /// Only sprites drawn through the world-space batch are snapped; a sprite whose
    /// <see cref="Sprite.Batch"/> is <see cref="Batches.ScreenSpaceBatch"/> is never snapped.
    /// </para>
    /// <para>
    /// <see cref="Screen.Remove(IRenderable)"/> drops a sprite from every camera's set, which entity
    /// destroy and pool return both go through. <b>A pooled entity must therefore re-add its sprites in
    /// <c>Reset()</c></b>: <see cref="Entity.CustomInitialize"/> runs once per instance, not on every
    /// recycle. Compare <see cref="FlatRedBall2.Entities.CameraControllingEntity.SnapToPixel"/>, which
    /// snaps the camera's position, not sprites.
    /// </para>
    /// </summary>
    public ISet<Sprite> SnappedSprites => _snappedSprites;

    internal bool HasSnappedSprites => _snappedSprites.Count > 0;

    private Viewport _viewport;

    internal Viewport Viewport => _viewport;

    internal void SetViewport(Viewport viewport) => _viewport = viewport;

    // ---------- UI root (per-camera Gum tree) ----------

    private GraphicalUiElement? _uiRoot;

    // UiRoot dims are updated by FlatRedBallService.Draw each frame to this camera's
    // OrthogonalWidth/Zoom × OrthogonalHeight/Zoom. Gum's Width/Height setters gate on equality
    // and trigger their own UpdateLayout when changed, so no explicit UpdateLayout call or
    // external gating is needed here.
    /// <summary>
    /// This camera's Gum UI root; visuals added via <see cref="Add(GraphicalUiElement, FlatRedBall2.Rendering.Layer?)"/>
    /// are parented here and laid out against this camera's canvas, drawn only in this camera's pass.
    /// </summary>
    // HasEvents = false: ContainerRuntime's ctor turns it on, which makes the full-canvas
    // root absorb the cursor and steal clicks from authored UI under it. The root is an
    // implementation detail; children opt into events normally.
    public GraphicalUiElement UiRoot => _uiRoot ??= new ContainerRuntime { Name = "Camera.UiRoot", HasEvents = false };

    private GraphicalUiElement? _screenSpaceRoot;

    // Sized (unzoomed) alongside UiRoot in SizeUiRootToOrthogonalExtents and FlatRedBallService.Draw.
    /// <summary>
    /// This camera's screen-space HUD root; visuals added via <see cref="Add(GraphicalUiElement, FlatRedBall2.Rendering.Layer?)"/>
    /// with a <see cref="Layer.IsScreenSpace"/> layer are parented here instead of <see cref="UiRoot"/>.
    /// Sized to this camera's orthogonal extents at all times — unlike <see cref="UiRoot"/>, never
    /// divided by <see cref="Zoom"/> — so its content stays fixed regardless of runtime zoom changes.
    /// </summary>
    // HasEvents = false: see comment on UiRoot. Same rationale — a full-canvas root that absorbs the
    // cursor would steal clicks from any authored UI under it.
    public GraphicalUiElement ScreenSpaceRoot => _screenSpaceRoot ??= new ContainerRuntime { Name = "Camera.ScreenSpaceRoot", HasEvents = false };

    private InteractiveGue? _popupRoot;
    private InteractiveGue? _modalRoot;

    /// <summary>
    /// This camera's Gum Forms popup root — where a ComboBox dropdown / MenuItem submenu opened by a
    /// control on this camera is parented (via <see cref="GraphicalUiElement.ResolvePopupRoots"/>).
    /// Drawn in this camera's own pass so popups inherit its <see cref="Zoom"/> and viewport, rather
    /// than Gum's global full-window popup root. Input-transparent (<c>HasEvents=false</c>) like
    /// <see cref="UiRoot"/> — the popup content parented under it receives cursor events, not the root.
    /// </summary>
    public InteractiveGue PopupRoot => _popupRoot ??= new ContainerRuntime { Name = "Camera.PopupRoot", HasEvents = false };

    /// <summary>
    /// This camera's Gum Forms modal root — the modal-dialog counterpart to <see cref="PopupRoot"/>,
    /// drawn above it in this camera's pass. See <see cref="PopupRoot"/> for the per-camera rationale.
    /// </summary>
    public InteractiveGue ModalRoot => _modalRoot ??= new ContainerRuntime { Name = "Camera.ModalRoot", HasEvents = false };

    /// <summary>
    /// The screen this camera is associated with. Set by <see cref="Screen"/> when this camera is
    /// part of <see cref="Screen.Cameras"/>; required by <see cref="Add(GraphicalUiElement, FlatRedBall2.Rendering.Layer?)"/>
    /// to register the GumRenderable on the correct render list.
    /// </summary>
    internal FlatRedBall2.Screen? Screen { get; set; }

    /// <summary>
    /// Adds <paramref name="visual"/> to this camera's UI. The visual is parented under
    /// <see cref="UiRoot"/> (so its layout is computed against this camera's canvas dimensions),
    /// or under <see cref="ScreenSpaceRoot"/> when <paramref name="layer"/>'s
    /// <see cref="Layer.IsScreenSpace"/> is <c>true</c> — and registered on <see cref="Screen"/>'s
    /// render list with this camera as the owner — only this camera's draw pass will render it.
    /// </summary>
    public void Add(GraphicalUiElement visual, Layer? layer = null)
    {
        if (Screen == null)
            throw new System.InvalidOperationException(
                "Camera.Add requires the camera to be part of a Screen. Add the camera to Screen.Cameras first.");
        var root = layer?.IsScreenSpace == true ? ScreenSpaceRoot : UiRoot;
        root.Children.Add(visual);
        Screen.AddGumForCamera(visual, this, layer);
    }

    /// <summary>Adds a Gum Forms control to this camera's UI. See <see cref="Add(GraphicalUiElement, Layer?)"/>.</summary>
    public void Add(FrameworkElement element, Layer? layer = null) => Add(element.Visual, layer);

    /// <summary>Removes a Gum visual previously added with <see cref="Add(GraphicalUiElement, Layer?)"/>.</summary>
    public void Remove(GraphicalUiElement visual)
    {
        // Caller doesn't know which root it landed in (depends on the Layer passed at Add time) —
        // removing from both is cheap and one is always a no-op.
        UiRoot.Children.Remove(visual);
        ScreenSpaceRoot.Children.Remove(visual);
        Screen?.RemoveGumForCamera(visual);
    }

    /// <summary>Removes a Gum Forms control previously added with <see cref="Add(FrameworkElement, Layer?)"/>.</summary>
    public void Remove(FrameworkElement element) => Remove(element.Visual);

    /// <summary>
    /// Attaches <paramref name="managers"/> to this camera's Gum roots (<see cref="UiRoot"/>)
    /// so that <c>EffectiveManagers</c> resolves for everything parented under them. Without this,
    /// Gum silently no-ops features gated on <c>EffectiveManagers</c> (Forms <c>Loaded</c>,
    /// TextBox hover state, ScreenPixel corner-radius zoom compensation, popup close-on-outside-
    /// click). Called by the engine once <c>RenderingLibrary.SystemManagers.Default</c> exists.
    /// </summary>
    internal void AttachManagers(RenderingLibrary.ISystemManagers managers)
    {
        UiRoot.AttachManagersOnly(managers);
        ScreenSpaceRoot.AttachManagersOnly(managers);
        PopupRoot.AttachManagersOnly(managers);
        ModalRoot.AttachManagersOnly(managers);
    }

    /// <summary>
    /// Resolves <see cref="NormalizedViewport"/> against <paramref name="hostRect"/> to produce
    /// this camera's pixel <see cref="Viewport"/>, then sets <see cref="OrthogonalHeight"/> from
    /// <paramref name="orthogonalHeight"/> and derives <see cref="OrthogonalWidth"/> from the
    /// resulting pixel aspect. Called by the engine each frame and on resize.
    /// </summary>
    internal void ApplyToHostRect(Viewport hostRect, int orthogonalHeight)
    {
        int x = hostRect.X + (int)(NormalizedViewport.X * hostRect.Width);
        int y = hostRect.Y + (int)(NormalizedViewport.Y * hostRect.Height);
        int w = (int)(NormalizedViewport.Width * hostRect.Width);
        int h = (int)(NormalizedViewport.Height * hostRect.Height);
        _viewport = new Viewport(x, y, w, h);

        OrthogonalHeight = orthogonalHeight;
        OrthogonalWidth = h > 0 ? (int)(orthogonalHeight * (w / (float)h)) : orthogonalHeight;
        SizeUiRootToOrthogonalExtents();
    }

    /// <summary>
    /// Sizes <see cref="UiRoot"/> to match the camera's current orthogonal extents,
    /// scaled by <see cref="Zoom"/>. Called any time the orthogonal extents change so
    /// that Gum elements added in <see cref="Screen.CustomInitialize"/> resolve their
    /// PixelsFromCenter / PixelsFromTop coordinates against the correct parent size,
    /// not the <c>ContainerRuntime</c> default of 150x150.
    /// </summary>
    internal void SizeUiRootToOrthogonalExtents()
    {
        UiRoot.Width  = OrthogonalWidth  / Zoom;
        UiRoot.Height = OrthogonalHeight / Zoom;
        // Deliberately NOT divided by Zoom — this is what keeps ScreenSpaceRoot content immune
        // to runtime Camera.Zoom changes (issue #798).
        ScreenSpaceRoot.Width  = OrthogonalWidth;
        ScreenSpaceRoot.Height = OrthogonalHeight;
    }

    internal void PhysicsUpdate(float dt)
    {
        var pos = new NumericsVector2(X, Y);
        var vel = new NumericsVector2(VelocityX, VelocityY);
        var acc = new NumericsVector2(AccelerationX, AccelerationY);
        KinematicIntegrator.Integrate(ref pos, ref vel, acc, drag: 0f, dt);
        X = pos.X; Y = pos.Y;
        VelocityX = vel.X; VelocityY = vel.Y;
    }

    /// <summary>
    /// Projects a world-space position to screen-space pixels (origin top-left, Y+ down).
    /// Accounts for camera position, viewport size, and <see cref="Zoom"/>. Inverse of
    /// <see cref="ScreenToWorld"/>.
    /// </summary>
    /// <param name="worldPosition">The world-space X and Y.</param>
    /// <param name="z">
    /// The absolute Z of the point. Only matters while <see cref="PerspectiveDistance"/> is set, and must
    /// then be less than it: a point at or behind the camera has no screen position.
    /// </param>
    public NumericsVector2 WorldToScreen(NumericsVector2 worldPosition, float z = 0f)
    {
        var vpW = (float)_viewport.Width;
        var vpH = (float)_viewport.Height;
        var perspective = GetPerspectiveScale(z);
        var center = GetPerspectiveCenter(perspective);
        var scaleX = vpW / OrthogonalWidth * Zoom * perspective;
        var scaleY = vpH / OrthogonalHeight * Zoom * perspective;
        return new NumericsVector2(
            (worldPosition.X - center.X) * scaleX + vpW / 2f,
            -(worldPosition.Y - center.Y) * scaleY + vpH / 2f);
    }

    /// <summary>
    /// Projects a world-space position to Gum-canvas (design unit) coordinates with origin
    /// top-left and Y+ down. Use this — not <see cref="WorldToScreen"/> — when assigning
    /// <c>GraphicalUiElement.X/Y</c> for a Gum visual rendered through the engine's GumBatch:
    /// the batch already scales canvas units to viewport pixels, so passing pixels here would
    /// double-scale and drift on horizontal window resize.
    /// <para>
    /// Does not apply <see cref="Zoom"/> to the world offset: the batch's scale is
    /// <see cref="PixelsPerUnit"/>, which already includes it, so the visible canvas is
    /// <c>OrthogonalWidth / Zoom</c> units wide (matching <c>UiRoot</c>).
    /// </para>
    /// </summary>
    public NumericsVector2 WorldToCanvas(NumericsVector2 worldPosition)
    {
        return new NumericsVector2(
             (worldPosition.X - X) + OrthogonalWidth  / (2f * Zoom),
            -(worldPosition.Y - Y) + OrthogonalHeight / (2f * Zoom));
    }

    /// <summary>
    /// Unprojects a screen-space pixel position (origin top-left, Y+ down) to a world-space
    /// position (Y+ up). Useful for picking, mouse-to-world, etc. Inverse of <see cref="WorldToScreen"/>.
    /// </summary>
    /// <param name="screenPosition">The screen-space pixel position.</param>
    /// <param name="z">
    /// The Z plane to find the world position on. While <see cref="PerspectiveDistance"/> is set, the same
    /// pixel covers a different world position on each plane, so pass the picked object's absolute Z. Must
    /// then be less than <see cref="PerspectiveDistance"/>.
    /// </param>
    public NumericsVector2 ScreenToWorld(NumericsVector2 screenPosition, float z = 0f)
    {
        var vpW = (float)_viewport.Width;
        var vpH = (float)_viewport.Height;
        var perspective = GetPerspectiveScale(z);
        var center = GetPerspectiveCenter(perspective);
        var scaleX = vpW / OrthogonalWidth * Zoom * perspective;
        var scaleY = vpH / OrthogonalHeight * Zoom * perspective;
        return new NumericsVector2(
            (screenPosition.X - vpW / 2f) / scaleX + center.X,
            -(screenPosition.Y - vpH / 2f) / scaleY + center.Y);
    }

    // Size and offset multiplier for an object at absolute Z. Only meaningful in front of the camera.
    internal float GetPerspectiveScale(float z) =>
        PerspectiveDistance is { } distance ? distance / (distance - z) : 1f;

    // Whether an object at absolute Z is at or behind the camera, and so has no perspective projection.
    internal bool IsBehindCamera(float z) => z >= PerspectiveDistance;

    // The world position that appears at the middle of the viewport on the plane with this perspective
    // scale. It is the camera's own position unless VanishingPoint is off-center, which shifts each plane
    // so that the vanishing point stays put while the plane scales.
    internal Vector2 GetPerspectiveCenter(float perspectiveScale)
    {
        float shift = 1f - 1f / perspectiveScale;
        return new Vector2(
            X + (VanishingPoint.X - 0.5f) * OrthogonalWidth / Zoom * shift,
            Y + (0.5f - VanishingPoint.Y) * OrthogonalHeight / Zoom * shift);
    }

    // The Z = 0 position that GetTransformMatrix puts where a point at absolute Z belongs. World-space
    // batches share one matrix, so perspective is applied to each sprite's position instead.
    internal Vector2 ProjectToZeroPlane(Vector2 worldPosition, float perspectiveScale)
    {
        // Skipping scale 1 keeps the position bit-identical to the input.
        if (perspectiveScale == 1f) return worldPosition;
        var center = GetPerspectiveCenter(perspectiveScale);
        return new Vector2(X + (worldPosition.X - center.X) * perspectiveScale, Y + (worldPosition.Y - center.Y) * perspectiveScale);
    }

    /// <summary>
    /// Rounds the center of a <paramref name="width"/> x <paramref name="height"/> world-unit rectangle
    /// (rotated by <paramref name="rotationRadians"/>) so the left and bottom edges of its bounding box land
    /// on whole screen pixels of this camera. Returns <paramref name="worldPosition"/> unchanged when the
    /// camera has no viewport yet. Used by <see cref="Sprite.Draw"/> for <see cref="SnappedSprites"/>.
    /// </summary>
    internal Vector2 SnapWorldPosition(Vector2 worldPosition, float width, float height, float rotationRadians)
    {
        // Use the same per-axis scale GetTransformMatrix applies. OrthogonalWidth is truncated to an
        // int, so the X scale can differ slightly from PixelsPerUnit (which is derived from height).
        float scaleX = _viewport.Width / (float)OrthogonalWidth * Zoom;
        float scaleY = _viewport.Height / (float)OrthogonalHeight * Zoom;
        if (scaleX <= 0f || scaleY <= 0f) return worldPosition;

        float cos = MathF.Abs(MathF.Cos(rotationRadians));
        float sin = MathF.Abs(MathF.Sin(rotationRadians));
        float halfWidthPixels = (width * cos + height * sin) / 2f * scaleX;
        float halfHeightPixels = (width * sin + height * cos) / 2f * scaleY;

        return new Vector2(
            SnapAxis(worldPosition.X, X, scaleX, _viewport.Width / 2f, halfWidthPixels, flipped: false),
            SnapAxis(worldPosition.Y, Y, scaleY, _viewport.Height / 2f, halfHeightPixels, flipped: true));
    }

    // One axis of SnapWorldPosition. The edge of the sprite that faces the screen origin (left, or
    // top on the flipped Y axis) is rounded half-up in screen pixels, then converted back to world
    // units. Ties round toward +screen, so in world Y (flipped) a tie rounds down.
    internal static float SnapAxis(float world, float cameraPosition, float pixelsPerUnit,
        float viewportHalfPixels, float halfExtentPixels, bool flipped)
    {
        float sign = flipped ? -1f : 1f;
        float edge = viewportHalfPixels + sign * (world - cameraPosition) * pixelsPerUnit - halfExtentPixels;
        float snappedEdge = MathF.Floor(edge + 0.5f);
        return cameraPosition + sign * (snappedEdge + halfExtentPixels - viewportHalfPixels) / pixelsPerUnit;
    }

    /// <summary>
    /// Builds the world-to-screen transform passed to <c>SpriteBatch.Begin</c> by
    /// world-space batches. Translates by <c>-Camera.Position</c>, scales by viewport-vs-target
    /// ratio times <see cref="Zoom"/>, flips Y (world Y+ up → screen Y+ down), and recenters
    /// in the viewport. <see cref="Sprite.Draw"/> compensates for the Y-flip via
    /// <see cref="IRenderBatch.FlipsY"/> so texture pixels remain upright.
    /// Does not include <see cref="PerspectiveDistance"/>, which differs per object: a custom
    /// <see cref="IRenderable"/> gets it by drawing through <see cref="WorldToScreen"/> with its Z.
    /// </summary>
    public Matrix GetTransformMatrix()
    {
        var vpW = (float)_viewport.Width;
        var vpH = (float)_viewport.Height;
        return Matrix.CreateTranslation(-X, -Y, 0)
            * Matrix.CreateScale(vpW / OrthogonalWidth * Zoom, -(vpH / OrthogonalHeight * Zoom), 1f)
            * Matrix.CreateTranslation(vpW / 2f, vpH / 2f, 0f);
    }
}
