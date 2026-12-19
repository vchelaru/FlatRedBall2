using System;
using System.Collections.Generic;
using FlatRedBall2.Animation;

namespace FlatRedBall2.AnimationEditorCommon;

/// <summary>
/// One frame of a texture-based animation, minus the texture handle itself — everything a
/// playback runtime needs (timing, flip flags, per-frame offsets, per-frame color, shapes) without
/// depending on any specific renderer. See <see cref="AnimationFrameBase{TTexture}"/> for the
/// texture-bearing subclass a renderer closes this over.
/// </summary>
public abstract class AnimationFrameBase : IKeyframeFrame
{
    /// <summary>Name of the source texture file, as stored in the .achx.</summary>
    public string TextureName = string.Empty;

    /// <summary>How long this frame is displayed.</summary>
    public TimeSpan FrameLength;

    /// <summary>When <c>true</c>, the source region is mirrored along the X axis.</summary>
    public bool FlipHorizontal;

    /// <summary>When <c>true</c>, the source region is mirrored along the Y axis.</summary>
    public bool FlipVertical;

    /// <summary>
    /// When <c>true</c>, the source region is transposed (flipped along the diagonal). Authored
    /// and round-tripped by the AnimationEditor; a renderer's draw call decides whether to apply
    /// it — MonoGame's <c>SpriteEffects</c> has no diagonal option, for example.
    /// </summary>
    public bool FlipDiagonal;

    /// <summary>Per-frame X offset applied while this frame is displayed. Unscaled source pixels from the .achx; positive shifts right.</summary>
    public float RelativeX;

    /// <summary>
    /// Per-frame Y offset applied while this frame is displayed. Unscaled source pixels from the .achx,
    /// defined in a Y-up coordinate space: positive <c>RelativeY</c> shifts up. A renderer that draws in
    /// Y-down screen space must negate it before applying it.
    /// </summary>
    public float RelativeY;

    /// <summary>
    /// Trimmed-atlas data copied from the file (see <see cref="AnimationFrameSave.OriginalWidth"/>): the untrimmed frame's
    /// width in texels, or <c>null</c> when the frame is not trimmed. The four trim fields are set together or not at all.
    /// Data only: a renderer decides whether to use it.
    /// </summary>
    public int? OriginalWidth;

    /// <summary>The untrimmed frame's height, in texels, or <c>null</c>. See <see cref="OriginalWidth"/>.</summary>
    public int? OriginalHeight;

    /// <summary>Texels from the original frame's left edge to the packed pixels' left edge, or <c>null</c>. See <see cref="OriginalWidth"/>.</summary>
    public int? TrimX;

    /// <summary>Texels from the original frame's top edge to the packed pixels' top edge (Y down), or <c>null</c>. See <see cref="OriginalWidth"/>.</summary>
    public int? TrimY;

    /// <summary>
    /// Per-frame red color channel (0-255), or <c>null</c> if unset. Whether/how a renderer
    /// applies this (e.g. combined with <see cref="ColorOperation"/>) is that renderer's choice.
    /// See <see cref="Green"/>, <see cref="Blue"/>.
    /// </summary>
    public int? Red;

    /// <summary>Per-frame green color channel (0-255), or <c>null</c> if unset. See <see cref="Red"/>.</summary>
    public int? Green;

    /// <summary>Per-frame blue color channel (0-255), or <c>null</c> if unset. See <see cref="Red"/>.</summary>
    public int? Blue;

    /// <summary>Per-frame alpha/transparency channel (0-255), or <c>null</c> if unset. Independent of <see cref="ColorOperation"/>. See <see cref="Red"/>.</summary>
    public int? Alpha;

    /// <summary>How <see cref="Red"/>/<see cref="Green"/>/<see cref="Blue"/> combine with the texture, or <c>null</c> for none.</summary>
    public ColorOperation? ColorOperation;

    /// <summary>When <c>true</c> this frame is not an offset keyframe (see <see cref="AnimationFrameSave.SkipOffsetKeyframe"/>).</summary>
    public bool SkipOffsetKeyframe;

    /// <summary>When <c>true</c> this frame is not a color keyframe (see <see cref="AnimationFrameSave.SkipColorKeyframe"/>).</summary>
    public bool SkipColorKeyframe;

    /// <summary>
    /// The curve from this frame's <see cref="RelativeX"/>/<see cref="RelativeY"/> to the next offset keyframe's.
    /// Default is snap (today's behavior). Read through <see cref="AnimationPlayer{TFrame}.CurrentOffset"/>;
    /// a renderer that ignores it keeps snapping.
    /// </summary>
    public KeyframeCurve OffsetCurve;

    /// <summary>
    /// The curve from this frame's color to the next color keyframe's. Default is snap. Read through
    /// <see cref="AnimationPlayer{TFrame}.CurrentColor"/>.
    /// </summary>
    public KeyframeCurve ColorCurve;

    /// <summary>
    /// Horizontal scale multiplier, around the frame's center (1 is unscaled). Does not resize <see cref="Shapes"/>.
    /// Read the glided value through <see cref="AnimationPlayer{TFrame}.CurrentScale"/>.
    /// </summary>
    public float ScaleX = 1f;

    /// <summary>Vertical scale multiplier, around the frame's center. See <see cref="ScaleX"/>.</summary>
    public float ScaleY = 1f;

    /// <summary>When <c>true</c> this frame is not a scale keyframe (see <see cref="AnimationFrameSave.SkipScaleKeyframe"/>).</summary>
    public bool SkipScaleKeyframe;

    /// <summary>The curve from this frame's scale to the next scale keyframe's. Default is snap.</summary>
    public KeyframeCurve ScaleCurve;

    float IKeyframeFrame.ScaleX => ScaleX;
    float IKeyframeFrame.ScaleY => ScaleY;
    bool IKeyframeFrame.SkipScaleKeyframe => SkipScaleKeyframe;
    KeyframeCurve IKeyframeFrame.ScaleCurve => ScaleCurve;
    double IKeyframeFrame.DurationSeconds => FrameLength.TotalSeconds;
    float IKeyframeFrame.RelativeX => RelativeX;
    float IKeyframeFrame.RelativeY => RelativeY;
    int? IKeyframeFrame.Red => Red;
    int? IKeyframeFrame.Green => Green;
    int? IKeyframeFrame.Blue => Blue;
    int? IKeyframeFrame.Alpha => Alpha;
    ColorOperation? IKeyframeFrame.ColorOperation => ColorOperation;
    bool IKeyframeFrame.SkipOffsetKeyframe => SkipOffsetKeyframe;
    bool IKeyframeFrame.SkipColorKeyframe => SkipColorKeyframe;
    KeyframeCurve IKeyframeFrame.OffsetCurve => OffsetCurve;
    KeyframeCurve IKeyframeFrame.ColorCurve => ColorCurve;
    IReadOnlyList<IKeyframeShape> IKeyframeFrame.KeyframeShapes => Shapes;

    /// <summary>
    /// Per-frame shape definitions. Present as data only — the caller is responsible for applying
    /// these to real collision shapes.
    /// </summary>
    public List<AnimationShapeFrame> Shapes { get; } = new();

    /// <summary>
    /// Named events raised through <see cref="AnimationPlayer{TFrame}.FrameEventRaised"/> when playback
    /// enters this frame. See that event for skipped-frame, loop, and frame-0 semantics.
    /// </summary>
    public List<AnimationFrameEvent> Events { get; } = new();

    /// <summary>The pixel-coordinate region of the texture to render. <c>null</c> means the entire texture.</summary>
    public PixelRectangle? SourceRectangle;
}

/// <summary>
/// <see cref="AnimationFrameBase"/> plus the texture handle itself — the only part that varies by
/// renderer. A renderer closes this generic over its own texture type, e.g.
/// <c>class AnimationFrame : AnimationFrameBase&lt;Texture2D&gt; { }</c>.
/// </summary>
public abstract class AnimationFrameBase<TTexture> : AnimationFrameBase
{
    /// <summary>The texture to display for this frame. May be <c>null</c> if the texture failed to load.</summary>
    public TTexture? Texture;
}
