using System;
using System.Collections.Generic;
using System.Linq;
using AnimationEditor.App.Controls;
using AnimationEditor.Core.Export;
using AnimationEditor.Views.Services;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;

namespace AnimationEditor.Views.Export;

/// <summary>One composed frame as straight (not premultiplied) RGBA, row-major from the top-left.</summary>
internal sealed record RenderedFrame(byte[] Rgba, int DelayTicks);

/// <summary>A canvas rectangle in offset space: X, Y is the lower-left corner (Y up).</summary>
internal readonly record struct CanvasRect(float X, float Y, float Width, float Height);

internal sealed record RenderedAnimation(int Width, int Height, IReadOnlyList<RenderedFrame> Frames);

/// <summary>
/// Draws the composed frames of an animated image export with the preview's own frame drawing
/// (crop, flip, color, opacity), minus shapes and guides. Runs entirely on private images and
/// surfaces, so it is safe off the UI thread.
/// </summary>
internal static class ExportFrameRenderer
{
    private const long MaxCanvasPixels = 16_000_000;
    private const long MaxTotalBytes = 1L << 30;

    private readonly record struct Placement(
        ExportLayer Layer, SKImage Image, ResolvedFrameColor Color, int Left, int Top, int Width, int Height);

    /// <param name="resolveTexturePath">Maps a frame to its texture file; <c>null</c> skips that layer.</param>
    /// <param name="offsetMultiplier">The editor's unit multiplier from stored offsets to pixels.</param>
    /// <param name="maxDimension">The format's limit for either side of the canvas.</param>
    /// <param name="fixedCanvas">Replaces the fitted canvas when set; sprites that fall outside are cropped.</param>
    /// <param name="overlay">Drawn over every frame with the frame's index and the output pixel position of the entity origin (x, y).</param>
    /// <param name="extraExtent">Also kept inside a fitted canvas (offset space), for what the overlay draws beyond the sprites.</param>
    /// <param name="roomAtRight">Output pixels added at the right of a fitted canvas, past the sprites and the extent.</param>
    /// <param name="minHeight">The least height of a fitted canvas, in output pixels; what is added goes at the bottom.</param>
    /// <exception cref="InvalidOperationException">Nothing drawable, or the result would be too large.</exception>
    public static RenderedAnimation Render(
        IReadOnlyList<ExportTimelineFrame> timeline,
        Func<AnimationFrameSave, string?> resolveTexturePath,
        float offsetMultiplier,
        AnimationExportOptions options,
        int maxDimension,
        CanvasRect? fixedCanvas = null,
        Action<SKCanvas, int, float, float>? overlay = null,
        CanvasRect? extraExtent = null,
        int roomAtRight = 0,
        int minHeight = 0)
    {
        if (options.Scale < 1 || options.Scale > AnimationExportOptions.MaxScale)
            throw new ArgumentOutOfRangeException(nameof(options), $"Scale must be 1 to {AnimationExportOptions.MaxScale}.");
        if (timeline.Count == 0)
            throw new InvalidOperationException("The selected animations have no frames to export.");

        var bitmaps = new List<SKBitmap>();
        var images = new Dictionary<string, SKImage?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            SKImage? Load(string? path)
            {
                if (path is null) return null;
                if (images.TryGetValue(path, out var cached)) return cached;
                var bitmap = SkiaFileDecoder.DecodeFile(path);
                SKImage? image = null;
                if (bitmap is not null)
                {
                    bitmaps.Add(bitmap);
                    image = SKImage.FromBitmap(bitmap);
                }
                images[path] = image;
                return image;
            }

            var placements = timeline
                .Select(frame => frame.Layers
                    .Select(layer => Place(layer, Load(resolveTexturePath(layer.Frame)), offsetMultiplier, options.Scale))
                    .OfType<Placement>().ToList())
                .ToList();
            if (placements.All(p => p.Count == 0))
                throw new InvalidOperationException("None of the animations' textures could be loaded.");

            int minLeft, minTop, width, height;
            if (fixedCanvas is { } rect)
            {
                // The rect is in offset space (Y up, lower-left corner); the canvas is Y down.
                minLeft = (int)Math.Round(rect.X * options.Scale);
                minTop = (int)Math.Round(-(rect.Y + rect.Height) * options.Scale);
                width = (int)Math.Round(rect.Width * options.Scale);
                height = (int)Math.Round(rect.Height * options.Scale);
                if (width < 1 || height < 1) throw new InvalidOperationException("The bounds are empty.");
            }
            else
            {
                minLeft = placements.SelectMany(p => p).Min(p => p.Left);
                minTop = placements.SelectMany(p => p).Min(p => p.Top);
                width = placements.SelectMany(p => p).Max(p => p.Left + p.Width) - minLeft;
                height = placements.SelectMany(p => p).Max(p => p.Top + p.Height) - minTop;
                if (extraExtent is { } extra)
                {
                    int left = (int)Math.Floor(extra.X * options.Scale), top = (int)Math.Floor(-(extra.Y + extra.Height) * options.Scale);
                    int right = (int)Math.Ceiling((extra.X + extra.Width) * options.Scale), bottom = (int)Math.Ceiling(-extra.Y * options.Scale);
                    int newLeft = Math.Min(minLeft, left), newTop = Math.Min(minTop, top);
                    width = Math.Max(minLeft + width, right) - newLeft;
                    height = Math.Max(minTop + height, bottom) - newTop;
                    minLeft = newLeft;
                    minTop = newTop;
                }
                width += roomAtRight;
                height = Math.Max(height, minHeight);
            }
            if (width > maxDimension || height > maxDimension)
                throw new InvalidOperationException($"The image would be {width} x {height} pixels, over this format's {maxDimension} pixel limit. Lower the scale.");
            if ((long)width * height > MaxCanvasPixels)
                throw new InvalidOperationException($"The image would be {width} x {height} pixels. Lower the scale.");
            if ((long)width * height * 4 * timeline.Count > MaxTotalBytes)
                throw new InvalidOperationException($"The image would need too much memory ({timeline.Count} frames of {width} x {height}). Lower the scale or frame rate.");

            var background = options.Transparent ? SKColors.Transparent : new SKColor(options.BackgroundArgb).WithAlpha(255);
            using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
            var readback = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            using var pixels = new SKBitmap(readback);

            var frames = new List<RenderedFrame>(timeline.Count);
            for (int i = 0; i < timeline.Count; i++)
            {
                var canvas = surface.Canvas;
                canvas.Clear(background);
                foreach (var p in placements[i])
                {
                    PreviewControl.DrawFrameCore(
                        canvas, p.Layer.Frame, p.Color, p.Image,
                        cx: p.Left - minLeft + p.Width / 2f, cy: p.Top - minTop + p.Height / 2f,
                        zoom: options.Scale, alpha: 1f, showOutline: false,
                        scaleX: p.Layer.ScaleX, scaleY: p.Layer.ScaleY);
                }
                overlay?.Invoke(canvas, i, -minLeft, -minTop);
                if (!surface.ReadPixels(readback, pixels.GetPixels(), pixels.RowBytes, 0, 0))
                    throw new InvalidOperationException("Could not read back a rendered frame.");
                frames.Add(new RenderedFrame(pixels.Bytes, timeline[i].DelayTicks));
            }

            return new RenderedAnimation(width, height, frames);
        }
        finally
        {
            foreach (var image in images.Values) image?.Dispose();
            foreach (var bitmap in bitmaps) bitmap.Dispose();
        }
    }

    // Snaps the sprite's footprint to whole output pixels so a pixel-art sprite is resampled evenly
    // (a half-pixel offset would double some source pixels and not others). A scaled frame (#2314)
    // keeps its center: its footprint is the scaled size rounded to whole pixels.
    private static Placement? Place(ExportLayer layer, SKImage? image, float offsetMultiplier, int scale)
    {
        if (image is null) return null;

        var frame = layer.Frame;
        var (displayedWidth, displayedHeight) = PreviewControl.ComputeDisplayedSize(frame);
        int width = (int)Math.Round(displayedWidth * scale * Math.Abs(layer.ScaleX));
        int height = (int)Math.Round(displayedHeight * scale * Math.Abs(layer.ScaleY));
        float centerX = layer.OffsetX * offsetMultiplier * scale;
        float centerY = -layer.OffsetY * offsetMultiplier * scale;
        int left = (int)Math.Floor(centerX - width / 2f + 0.5f);
        int top = (int)Math.Floor(centerY - height / 2f + 0.5f);

        return new Placement(layer, image, layer.Color, left, top, width, height);
    }
}
