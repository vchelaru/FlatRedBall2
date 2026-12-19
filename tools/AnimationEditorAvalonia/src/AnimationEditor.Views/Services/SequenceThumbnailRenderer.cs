using AnimationEditor.Core.IO;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AnimationEditor.App.Services;

/// <summary>One sprite of a composite thumbnail: its decoded sheet, its frame (flips included), and its sampled color, offset (Y up) and scale.</summary>
internal readonly record struct ThumbnailSprite(
    SKBitmap Sheet, AnimationFrameSave Frame, ResolvedFrameColor Color, float OffsetX, float OffsetY, FrameScale Scale);

/// <summary>
/// Draws the composite thumbnail of a sequence: its sprites in lane order, the top lane in front, fitted into a maximum size
/// and centred on the sprites' shared origin. The one renderer behind the Open Project Folder <c>.seqj</c> rows, the sequence
/// list rows (<see cref="RenderAsync"/>) and a reference clip's filmstrip cells (<see cref="Render"/>). A single sprite draws
/// exactly like an <c>.achx</c> row's first-frame thumbnail (<see cref="ThumbnailService.RenderFrameThumbnail"/>), so the two
/// kinds of row match.
/// </summary>
internal static class SequenceThumbnailRenderer
{
    private static readonly SKSamplingOptions Linear = new(SKFilterMode.Linear);

    /// <summary>
    /// Renders <paramref name="layers"/> into at most <paramref name="maxWidth"/> by <paramref name="maxHeight"/> pixels. A
    /// layer whose texture is missing or cannot be decoded is left out; null when nothing is left to draw.
    /// </summary>
    /// <param name="framesAreUv">Whether a layer frame still holds UV coordinates (a source read without the editor's
    /// pixel conversion), converted here from each texture's size.</param>
    /// <param name="decode">Reads and decodes a layer's <see cref="SequenceThumbnailLayer.TexturePath"/>; null for a missing file.</param>
    public static async Task<SKBitmap?> RenderAsync(
        IReadOnlyList<SequenceThumbnailLayer> layers, Func<AnimationFrameSave, bool>? framesAreUv, Func<string, Task<SKBitmap?>> decode,
        int maxWidth, int maxHeight)
    {
        var textures = new Dictionary<string, SKBitmap?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var sprites = new List<ThumbnailSprite>();
            foreach (var layer in layers)
            {
                if (string.IsNullOrEmpty(layer.TexturePath)) continue;
                if (!textures.TryGetValue(layer.TexturePath, out var texture))
                    textures[layer.TexturePath] = texture = await decode(layer.TexturePath);
                if (texture is null) continue;
                var frame = framesAreUv?.Invoke(layer.Frame) == true ? PixelFrameUvConverter.ToPixel(layer.Frame, texture.Width, texture.Height) : layer.Frame;
                sprites.Add(new ThumbnailSprite(texture, frame, layer.Color, layer.OffsetX, layer.OffsetY, layer.Scale));
            }
            return Render(sprites, maxWidth, maxHeight);
        }
        finally
        {
            foreach (var texture in textures.Values) texture?.Dispose();
        }
    }

    /// <summary>
    /// The composite of <paramref name="sprites"/> (back to front) at most <paramref name="maxWidth"/> by
    /// <paramref name="maxHeight"/> pixels; null when none has anything to draw. Each sprite's footprint
    /// (<see cref="FrameScale.Footprint"/>) is laid out around its offset, so a scaled frame takes the room it is drawn at.
    /// Nothing here disposes a sheet.
    /// </summary>
    public static SKBitmap? Render(IReadOnlyList<ThumbnailSprite> sprites, int maxWidth, int maxHeight)
    {
        var drawn = new List<ThumbnailSprite>(sprites.Count);
        var sizes = new List<ThumbnailSpriteRect>(sprites.Count);
        foreach (var sprite in sprites)
        {
            var frame = sprite.Frame;
            var (w, h) = sprite.Scale.Footprint(frame, frame.RightCoordinate - frame.LeftCoordinate, frame.BottomCoordinate - frame.TopCoordinate);
            if (w <= 0 || h <= 0) continue;
            drawn.Add(sprite);
            sizes.Add(new ThumbnailSpriteRect(w, h, sprite.OffsetX, sprite.OffsetY));
        }
        if (drawn.Count == 0) return null;
        if (drawn.Count == 1)
            return ThumbnailService.RenderFrameThumbnail(drawn[0].Sheet, drawn[0].Frame, drawn[0].Color, drawn[0].Scale, maxWidth, maxHeight);
        if (ThumbnailLayoutCalculator.Fit(sizes, maxWidth, maxHeight) is not { } layout) return null;

        var composite = new SKBitmap(layout.Width, layout.Height);
        using var canvas = new SKCanvas(composite);
        canvas.Clear(SKColors.Transparent);
        for (int i = 0; i < drawn.Count; i++)
        {
            var place = layout.Placements[i];
            int w = Math.Max(1, (int)Math.Round(place.Width)), h = Math.Max(1, (int)Math.Round(place.Height));
            using var thumb = ThumbnailService.RenderFrameThumbnail(drawn[i].Sheet, drawn[i].Frame, drawn[i].Color, drawn[i].Scale, w, h);
            if (thumb is null) continue;
            using var image = SKImage.FromBitmap(thumb);
            canvas.DrawImage(image, SKRect.Create(place.X, place.Y, place.Width, place.Height), Linear);
        }
        return composite;
    }
}
