using Microsoft.Xna.Framework.Graphics;
using FlatRedBall2.Rendering;
using Gum.Wireframe;

namespace FlatRedBall2.UI;

/// <summary>
/// Wraps a Gum <see cref="GraphicalUiElement"/> as an <see cref="IRenderable"/> so it can be
/// sorted by Layer and Z alongside sprites and shapes in the Screen's render list.
/// </summary>
/// <remarks>
/// This type is an internal implementation detail. Use <c>screen.Add(element)</c> for screen-space
/// elements or <c>entity.Add(element)</c> for world-space elements — both handle wrapping internally.
/// </remarks>
public class GumRenderable : IRenderable, IAttachable
{
    /// <summary>The root Gum element rendered by this object.</summary>
    public GraphicalUiElement Visual { get; }

    /// <param name="visual">
    /// The Gum visual to render. Pass the <c>.Visual</c> property of a Forms control
    /// (e.g. <c>button.Visual</c>), a raw <c>ContainerRuntime</c>, or any
    /// <see cref="GraphicalUiElement"/>.
    /// </param>
    public GumRenderable(GraphicalUiElement visual)
    {
        Visual = visual;
    }

    /// <summary>
    /// When non-null, this renderable belongs to a specific camera's HUD and is drawn only on
    /// that camera's pass. When null, it is either world-space (parented via <see cref="Parent"/>)
    /// or — combined with <see cref="IsOverlay"/> — a screen-level overlay drawn after the camera loop.
    /// </summary>
    internal Camera? OwningCamera { get; set; }

    /// <summary>When true, this renderable is drawn only in the post-camera-loop overlay pass.</summary>
    internal bool IsOverlay { get; set; }

    /// <summary>
    /// True when this renderable should draw for <paramref name="activeCamera"/>'s pass:
    /// world-space (no owner, not overlay), or HUD owned by exactly this camera.
    /// Overlay renderables always return false — they are handled by the post-camera pass.
    /// </summary>
    internal bool ShouldDrawForCamera(Camera activeCamera)
    {
        if (IsOverlay) return false;
        if (OwningCamera == null) return true;
        return ReferenceEquals(OwningCamera, activeCamera);
    }

    // IAttachable
    /// <summary>
    /// When set, the visual is positioned in world space at this entity's location each frame.
    /// <c>AbsoluteX/Y</c> are converted through the camera to screen pixels before drawing.
    /// Leave null (default) for screen-space rendering.
    /// </summary>
    public Entity? Parent { get; set; }
    /// <inheritdoc/>
    public float X { get; set; }
    /// <inheritdoc/>
    public float Y { get; set; }
    /// <inheritdoc/>
    public float AbsoluteX => Parent != null ? Parent.AbsoluteX + X : X;
    /// <inheritdoc/>
    public float AbsoluteY => Parent != null ? Parent.AbsoluteY + Y : Y;
    /// <inheritdoc/>
    public float AbsoluteZ => Parent != null ? Parent.AbsoluteZ + Z : Z;
    /// <inheritdoc/>
    public void Destroy() { } // lifecycle managed through Screen

    // IRenderable
    /// <inheritdoc/>
    public float Z { get; set; }
    /// <inheritdoc/>
    public Layer? Layer { get; set; }
    /// <inheritdoc/>
    public IRenderBatch Batch { get; set; } = GumRenderBatch.Instance;
    /// <inheritdoc/>
    public string? Name { get; set; }

    /// <inheritdoc/>
    public bool IsVisible => Visual.Visible;

    /// <inheritdoc/>
    public void Draw(SpriteBatch spriteBatch, Camera camera)
    {
        if (!Visual.Visible) return;
        PositionForCamera(camera);
        float perspective = GetPerspectiveScale(camera);
        ((GumRenderBatch)Batch).DrawElement(Visual, perspective, allowFontRebuild: UpdateFontSettled(perspective));
    }

    /// <summary>
    /// The camera's perspective scale at this visual's depth. Only entity-attached visuals have a depth;
    /// camera HUD and overlay visuals are always 1.
    /// </summary>
    internal float GetPerspectiveScale(Camera camera) =>
        Parent == null ? 1f : camera.GetPerspectiveScale(AbsoluteZ);

    private float _lastPerspectiveScale = 1f;
    private int _unchangedScaleDraws = FontOversamplingZoomFreeze.SettleFrames;

    /// <summary>
    /// Records the scale this draw uses and returns whether oversampled text may rebuild its font for it.
    /// A rebuild stalls the frame, so an entity moving in Z keeps its current font until its scale has held
    /// for <see cref="FontOversamplingZoomFreeze.SettleFrames"/> draws.
    /// </summary>
    internal bool UpdateFontSettled(float perspectiveScale)
    {
        if (perspectiveScale != _lastPerspectiveScale)
            _unchangedScaleDraws = 0;
        else if (_unchangedScaleDraws < FontOversamplingZoomFreeze.SettleFrames)
            _unchangedScaleDraws++;
        _lastPerspectiveScale = perspectiveScale;
        return _unchangedScaleDraws >= FontOversamplingZoomFreeze.SettleFrames;
    }

    /// <summary>
    /// For an entity-attached visual, writes the canvas position and rotation it draws at under
    /// <paramref name="camera"/>. No-op for camera HUD and overlay visuals. Draw runs this on every
    /// camera pass, so between frames the position is the last drawn camera's; input re-runs it for
    /// the camera under the cursor (see <see cref="GumInputRouting"/>).
    /// </summary>
    internal void PositionForCamera(Camera camera)
    {
        if (Parent == null) return;
        // Canvas-space, not viewport pixels: GumRenderBatch's Begin matrix already scales
        // canvas units to viewport pixels via Camera.PixelsPerUnit. Setting Visual.X/Y in
        // pixels would double-scale and drift on horizontal resize.
        float perspective = GetPerspectiveScale(camera);
        var projected = camera.ProjectToZeroPlane(new Microsoft.Xna.Framework.Vector2(AbsoluteX, AbsoluteY), perspective);
        var canvasPos = camera.WorldToCanvas(new System.Numerics.Vector2(projected.X, projected.Y));
        // The batch draws this visual with its zoom multiplied by the perspective scale, which also
        // multiplies the position.
        Visual.X = canvasPos.X / perspective;
        Visual.Y = canvasPos.Y / perspective;
        ApplyParentRotation();
    }

    /// <summary>
    /// Rotates the visual with its parent entity, like a Sprite or shape. Gum's <c>Rotation</c> is
    /// degrees, counter-clockwise-positive, about the visual's origin — the same sign as
    /// <see cref="Entity.Rotation"/>.
    /// </summary>
    internal void ApplyParentRotation()
    {
        if (Parent != null)
            Visual.Rotation = Parent.AbsoluteRotation.Degrees;
    }

    /// <inheritdoc/>
    public override string ToString() => Visual?.ToString() ?? "No Gum Object";
}
