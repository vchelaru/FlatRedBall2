using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FlatRedBall.AnimationChain;

/// <summary>
/// Extension methods on <see cref="SpriteBatch"/> for drawing an <see cref="AnimationPlayer{TFrame}"/>.
/// </summary>
public static class SpriteBatchExtensions
{
    /// <summary>
    /// Draws the current frame of <paramref name="player"/> at <paramref name="position"/>.
    /// <paramref name="position"/> is where <paramref name="origin"/> lands in screen pixels (Y down),
    /// before per-frame offset; with the default origin that is the frame center.
    /// Frame <see cref="AnimationFrameBase.ScaleX"/>/<see cref="AnimationFrameBase.ScaleY"/> multiply
    /// <paramref name="scale"/> around the frame center, read through
    /// <see cref="AnimationPlayer{TFrame}.CurrentScale"/> so a <see cref="AnimationFrameBase.ScaleCurve"/> glides.
    /// Per-frame <see cref="AnimationFrameBase.RelativeX"/> and <see cref="AnimationFrameBase.RelativeY"/>
    /// are unscaled source pixels from the .achx; they are added as <c>offset * scale</c>
    /// (e.g. a kick frame that shifts the character forward). Offset and color are read through
    /// <see cref="AnimationPlayer{TFrame}.CurrentOffset"/> and <see cref="AnimationPlayer{TFrame}.CurrentColor"/>,
    /// so their curves glide too.
    /// <para>
    /// <b>Coordinate convention:</b> positive <c>RelativeY</c> moves the sprite down,
    /// matching standard MonoGame <see cref="SpriteBatch"/> coordinates. If your .achx was
    /// authored in a Y-up world, negate <c>RelativeY</c> manually or flip the Y axis in your
    /// camera transform. Empty pixels inside <see cref="AnimationFrameBase.SourceRectangle"/> still
    /// count toward height — offset those frames in the editor if shoes do not sit on the
    /// last row of the cell.
    /// </para>
    /// <para>
    /// <b>Diagonal flip:</b> <see cref="AnimationFrameBase.FlipDiagonal"/> is drawn as a quarter-turn
    /// about <paramref name="origin"/> plus a mirror, so the frame's footprint swaps width and height
    /// around that pivot. <c>RelativeX</c>/<c>RelativeY</c> remain screen-space offsets.
    /// </para>
    /// </summary>
    /// <param name="spriteBatch">Must be between <see cref="SpriteBatch.Begin"/> and <see cref="SpriteBatch.End"/>.</param>
    /// <param name="player">The player whose <see cref="AnimationPlayer{TFrame}.CurrentFrame"/> will be drawn.</param>
    /// <param name="position">Screen position of <paramref name="origin"/> (before per-frame offset).</param>
    /// <param name="color">
    /// Base tint color. Defaults to <see cref="Color.White"/> (no tint) when omitted. The frame's authored
    /// <see cref="AnimationFrameBase.Red"/>/<see cref="AnimationFrameBase.Green"/>/<see cref="AnimationFrameBase.Blue"/>
    /// are multiplied into this when <see cref="AnimationFrameBase.ColorOperation"/> is
    /// <see cref="ColorOperation.Multiply"/>, and <see cref="AnimationFrameBase.Alpha"/> is always
    /// multiplied into this color's alpha when set. See <see cref="AnimationFrameColor.Apply(KeyframeColor, ColorOperation?, Color)"/>.
    /// <see cref="ColorOperation.Add"/> is applied via a pixel shader instead — see the remarks below.
    /// </param>
    /// <param name="origin">
    /// Pivot point within the source rectangle, in pixels. Defaults to <c>null</c>, which centers
    /// on the frame (matching the AnimationEditor's default preview alignment and classic
    /// FlatRedBall's centered <c>Sprite</c>). Pass <see cref="Vector2.Zero"/> explicitly for
    /// top-left-origin drawing.
    /// </param>
    /// <param name="scale">Uniform scale factor, multiplied by the frame's scale. 1.0 = original size.</param>
    /// <param name="layerDepth">Depth value for layered sprites (0 = front, 1 = back).</param>
    /// <remarks>
    /// <b>Add frames break the batch.</b> <see cref="ColorOperation.Add"/> needs a custom
    /// <see cref="Effect"/> (<see cref="SpriteBatch"/> can only multiply, not offset, texture color),
    /// and an effect can only be set at <c>SpriteBatch.Begin</c> time. So for an
    /// <c>Add</c> frame this method ends whatever batch is currently open, draws this one sprite in
    /// its own effect-scoped batch, then resumes with a plain <c>spriteBatch.Begin()</c> — losing any
    /// custom transform/sampler/blend state the caller's original <c>Begin</c> set. If you rely on a
    /// custom transform (e.g. a camera matrix) and play <c>Add</c> frames, re-<c>Begin</c> with your
    /// own settings immediately after this call returns.
    /// </remarks>
    public static void DrawAnimation(
        this SpriteBatch spriteBatch,
        AnimationPlayer<AnimationFrame> player,
        Vector2 position,
        Color? color = null,
        Vector2? origin = null,
        float scale = 1f,
        float layerDepth = 0f)
    {
        var frame = player.CurrentFrame;
        if (frame?.Texture == null) return;

        var geometry = ResolveGeometry(player, frame, position, origin, scale);
        var drawColor = ResolveColor(player, frame, color);
        Rectangle? sourceRectangle = frame.SourceRectangle?.ToXnaRectangle();

        if (frame.ColorOperation == ColorOperation.Add)
        {
            var effect = AddColorEffect.Get(spriteBatch.GraphicsDevice);
            effect.Parameters["ColorOffset"].SetValue(ResolveAddOffset(player));

            spriteBatch.End();
            spriteBatch.Begin(effect: effect);
            spriteBatch.Draw(frame.Texture, geometry.Position, sourceRectangle, drawColor, geometry.Rotation, geometry.Origin, geometry.Scale, geometry.Effects, layerDepth);
            spriteBatch.End();
            spriteBatch.Begin();
            return;
        }

        spriteBatch.Draw(
            frame.Texture,
            geometry.Position,
            sourceRectangle,
            drawColor,
            geometry.Rotation,
            geometry.Origin,
            geometry.Scale,
            geometry.Effects,
            layerDepth);
    }

    /// <summary>The position, origin, scale, rotation and flip effects <see cref="DrawAnimation"/> draws <paramref name="frame"/> with.</summary>
    internal static DrawGeometry ResolveGeometry(
        AnimationPlayer<AnimationFrame> player,
        AnimationFrame frame,
        Vector2 position,
        Vector2? origin,
        float scale)
    {
        var (rotation, effects) = ResolveFlipTransform(frame);
        int width = frame.SourceRectangle?.Width ?? frame.Texture!.Width;
        int height = frame.SourceRectangle?.Height ?? frame.Texture!.Height;
        var resolvedOrigin = ResolveOrigin(origin, width, height);
        var (offsetX, offsetY) = player.CurrentOffset;
        var drawPos = new Vector2(position.X + offsetX * scale, position.Y + offsetY * scale);

        // Frame scale is around the frame center, but SpriteBatch scales around the origin. Shift the draw
        // position so the center lands where it would unscaled: center sits at pos + R((c - o) * s) on screen.
        var (frameScaleX, frameScaleY) = player.CurrentScale;
        var centerFromOrigin = new Vector2(width / 2f, height / 2f) - resolvedOrigin;
        var shift = centerFromOrigin * scale * new Vector2(1 - frameScaleX, 1 - frameScaleY);
        drawPos += Vector2.Transform(shift, Matrix.CreateRotationZ(rotation));

        return new DrawGeometry(drawPos, resolvedOrigin, new Vector2(scale * frameScaleX, scale * frameScaleY), rotation, effects);
    }

    /// <summary>Arguments for one <see cref="SpriteBatch"/> <c>Draw</c> call.</summary>
    internal readonly record struct DrawGeometry(Vector2 Position, Vector2 Origin, Vector2 Scale, float Rotation, SpriteEffects Effects);

    /// <summary>
    /// The rotation and <see cref="SpriteEffects"/> <see cref="DrawAnimation"/> hands to
    /// <see cref="SpriteBatch.Draw(Texture2D, Vector2, Rectangle?, Color, float, Vector2, float, SpriteEffects, float)"/>
    /// for <paramref name="frame"/>'s flip flags. <see cref="AnimationFrameBase.FlipDiagonal"/> becomes a
    /// quarter-turn about the origin plus a mirror, since <see cref="SpriteEffects"/> has no transpose.
    /// </summary>
    internal static (float rotation, SpriteEffects effects) ResolveFlipTransform(AnimationFrame frame)
    {
        var flip = FrameFlipTransform.Compute(frame.FlipHorizontal, frame.FlipVertical, frame.FlipDiagonal, flipsY: false);
        var effects = SpriteEffects.None;
        if (flip.FlipHorizontally) effects |= SpriteEffects.FlipHorizontally;
        if (flip.FlipVertically)   effects |= SpriteEffects.FlipVertically;
        return (flip.RotationOffsetRadians, effects);
    }

    /// <summary>The tint <see cref="DrawAnimation"/> draws <paramref name="frame"/> with.</summary>
    internal static Color ResolveColor(AnimationPlayer<AnimationFrame> player, AnimationFrame frame, Color? color) =>
        AnimationFrameColor.Apply(player.CurrentColor, frame.ColorOperation, ResolveBaseColor(color));

    /// <summary>The add-color shader offset <see cref="DrawAnimation"/> uses for an <see cref="ColorOperation.Add"/> frame.</summary>
    internal static Vector3 ResolveAddOffset(AnimationPlayer<AnimationFrame> player) =>
        AnimationFrameColor.GetAddOffset(player.CurrentColor);

    /// <summary>Resolves the base tint <see cref="DrawAnimation"/> uses when <c>color</c> is omitted.</summary>
    internal static Color ResolveBaseColor(Color? color) => color ?? Color.White;

    /// <summary>
    /// Resolves the pivot point <see cref="DrawAnimation"/> uses when <c>origin</c> is omitted:
    /// the center of a <paramref name="width"/> x <paramref name="height"/> frame.
    /// </summary>
    internal static Vector2 ResolveOrigin(Vector2? origin, int width, int height) =>
        origin ?? new Vector2(width / 2f, height / 2f);
}
