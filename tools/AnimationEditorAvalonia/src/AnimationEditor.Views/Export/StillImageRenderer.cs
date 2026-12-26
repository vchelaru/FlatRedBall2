using System;
using System.Collections.Generic;
using System.Linq;
using AnimationEditor.App.Controls;
using AnimationEditor.App.Theming;
using AnimationEditor.Core.Diff;
using AnimationEditor.Core.Export;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;

namespace AnimationEditor.Views.Export;

/// <summary>A canvas rectangle in offset space: <paramref name="X"/>, <paramref name="Y"/> is the lower-left corner, Y up like frame offsets.</summary>
public readonly record struct StillBounds(float X, float Y, float Width, float Height);

/// <summary>How <see cref="StillImageRenderer"/> draws. A null <paramref name="Bounds"/> fits the canvas to every sprite of every image.</summary>
public sealed record StillRenderOptions(int Scale, bool Transparent, uint BackgroundArgb, bool Grid, StillBounds? Bounds, bool Shapes = false);

/// <summary>PNG data of the rendered images; all share one <see cref="Width"/> by <see cref="Height"/>.</summary>
public sealed record StillImages(int Width, int Height, IReadOnlyList<byte[]> Pngs);

/// <summary>
/// Renders composed frames to PNG data, with the same frame drawing as the animated image export
/// (<see cref="ExportFrameRenderer"/>) and no window. The canvas is common to all images so they line up.
/// </summary>
public static class StillImageRenderer
{
    private const int MaxDimension = 16384;
    private const float GridStep = 16f;
    private const long MaxSheetPixels = 32_000_000;
    private const int SheetGap = 8;
    private const float LabelSize = 12f;
    private const int LabelStrip = 20;
    private const int TallestBlock = 1000;
    private static readonly SKColor SheetBackground = new(32, 32, 32);

    /// <exception cref="InvalidOperationException">Nothing drawable, or the result would be too large.</exception>
    public static StillImages Render(
        IReadOnlyList<ExportTimelineFrame> frames, Func<AnimationFrameSave, string?> resolveTexturePath, StillRenderOptions options)
    {
        var rendered = RenderFrames(frames, resolveTexturePath, options);
        var pngs = new List<byte[]>(rendered.Frames.Count);
        foreach (var frame in rendered.Frames) pngs.Add(Encode(frame.Rgba, rendered.Width, rendered.Height));
        return new StillImages(rendered.Width, rendered.Height, pngs);
    }

    /// <summary>
    /// All <paramref name="frames"/> in one contact-sheet PNG, in rows, with each <paramref name="labels"/> entry printed under its tile.
    /// Every <paramref name="group"/> tiles in a row stay side by side.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing drawable, or the sheet would be too large (lower the scale).</exception>
    public static StillImages RenderSheet(
        IReadOnlyList<ExportTimelineFrame> frames, IReadOnlyList<string> labels,
        Func<AnimationFrameSave, string?> resolveTexturePath, StillRenderOptions options, int group = 1)
    {
        var rendered = RenderFrames(frames, resolveTexturePath, options);
        using var font = new SKFont { Size = LabelSize };
        // A tile is as wide as its label at least, or neighboring labels run into each other.
        int tileWidth = Math.Max(rendered.Width, (int)Math.Ceiling(labels.Select(l => font.MeasureText(l)).DefaultIfEmpty(0f).Max()));
        var (columns, rows, width, height) = SheetLayout(rendered.Frames.Count, tileWidth, rendered.Height, group);
        return ComposeSheet(width, height, "Lower --scale.", (canvas, text) =>
        {
            for (int i = 0; i < rendered.Frames.Count; i++)
            {
                float x = SheetGap + (i % columns) * (tileWidth + SheetGap);
                float y = SheetGap + (i / columns) * (rendered.Height + LabelStrip + SheetGap);
                DrawTile(canvas, rendered, i, x, y);
                canvas.DrawText(i < labels.Count ? labels[i] : "", x, y + rendered.Height + LabelSize + 3f, SKTextAlign.Left, font, text);
            }
        });
    }

    /// <summary>
    /// <paramref name="frames"/>, row by row, in one PNG with a column for each of <paramref name="titles"/>, which are written at the
    /// top, and a row for each of <paramref name="rowLabels"/>, written at the left. A frame with nothing in it is marked "none". Without
    /// bounds, what is empty in every frame is cut off.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing drawable, or the image would be too large.</exception>
    public static StillImages RenderColumns(
        IReadOnlyList<ExportTimelineFrame> frames, IReadOnlyList<string> titles, IReadOnlyList<string> rowLabels,
        Func<AnimationFrameSave, string?> resolveTexturePath, StillRenderOptions options)
    {
        const string none = "none";
        var rendered = RenderFrames(frames, resolveTexturePath, options);
        var shown = options.Bounds is null
            ? DrawnArea(options.Grid ? RenderFrames(frames, resolveTexturePath, options with { Grid = false }) : rendered, options)
            : SKRectI.Create(rendered.Width, rendered.Height);
        using var font = new SKFont { Size = LabelSize };
        int Widest(IEnumerable<string> texts) => (int)Math.Ceiling(texts.Max(t => font.MeasureText(t)));
        int columnWidth = Math.Max(shown.Width, Widest(titles.Append(none))) + SheetGap, rowHeight = Math.Max(shown.Height, LabelStrip) + SheetGap;
        int left = SheetGap + Widest(rowLabels) + SheetGap, top = SheetGap + LabelStrip, blockWidth = left + titles.Count * columnWidth;

        // Rows continue in another block at the right, with its own titles, when they would make a strip too tall to look at.
        int blocks = 1, blockRows;
        while (top + (blockRows = (rowLabels.Count + blocks - 1) / blocks) * rowHeight > Math.Max(TallestBlock, blocks * blockWidth) && blockRows > 1) blocks++;

        return ComposeSheet(blocks * blockWidth, top + blockRows * rowHeight, "Lower --scale, or draw fewer rows with --chain or --frame.", (canvas, text) =>
        {
            for (int i = 0; i < frames.Count; i++)
            {
                int row = i / titles.Count, column = i % titles.Count, blockLeft = row / blockRows * blockWidth;
                float x = blockLeft + left + column * columnWidth, y = top + row % blockRows * rowHeight, baseline = y + (shown.Height + LabelSize) / 2f;
                if (row % blockRows == 0) canvas.DrawText(titles[column], x, SheetGap + LabelSize, SKTextAlign.Left, font, text);
                if (column == 0) canvas.DrawText(rowLabels[row], blockLeft + SheetGap, baseline, SKTextAlign.Left, font, text);
                if (frames[i].Layers.Count > 0) DrawTile(canvas, rendered, i, x, y, shown);
                else canvas.DrawText(none, x, baseline, SKTextAlign.Left, font, text);
            }
        });
    }

    // The part of the canvas something is drawn on in any frame, with one source pixel around it; all of it when nothing is.
    private static SKRectI DrawnArea(RenderedAnimation rendered, StillRenderOptions options)
    {
        int left = rendered.Width, top = rendered.Height, right = 0, bottom = 0;
        foreach (var frame in rendered.Frames)
            for (int i = 0; i < frame.Rgba.Length; i += 4)
            {
                var p = frame.Rgba.AsSpan(i, 4);
                if (options.Transparent ? p[3] == 0 : (uint)(p[0] << 16 | p[1] << 8 | p[2]) == (options.BackgroundArgb & 0xFFFFFF)) continue;
                int x = i / 4 % rendered.Width, y = i / 4 / rendered.Width;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
            }
        var all = SKRectI.Create(rendered.Width, rendered.Height);
        return right == 0 ? all : SKRectI.Intersect(all, SKRectI.Inflate(new SKRectI(left, top, right, bottom), options.Scale, options.Scale));
    }

    private static void DrawTile(SKCanvas canvas, RenderedAnimation rendered, int index, float x, float y, SKRectI? part = null)
    {
        var rgba = rendered.Frames[index].Rgba;
        using var tile = new SKBitmap(new SKImageInfo(rendered.Width, rendered.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        System.Runtime.InteropServices.Marshal.Copy(rgba, 0, tile.GetPixels(), rgba.Length);
        using var tileImage = SKImage.FromBitmap(tile);
        var source = part ?? SKRectI.Create(rendered.Width, rendered.Height);
        canvas.DrawImage(tileImage, source, SKRect.Create(x, y, source.Width, source.Height), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    private static StillImages ComposeSheet(int width, int height, string whenTooLarge, Action<SKCanvas, SKPaint> draw)
    {
        if (width > MaxDimension || height > MaxDimension || (long)width * height > MaxSheetPixels)
            throw new InvalidOperationException(
                $"The contact sheet would be {width} x {height} pixels (limit {MaxDimension} per side, {MaxSheetPixels / 1_000_000} million in all). {whenTooLarge}");

        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SheetBackground);
        using var text = new SKPaint { Color = SKColors.White, IsAntialias = true };
        draw(surface.Canvas, text);

        using var readback = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!surface.ReadPixels(readback.Info, readback.GetPixels(), readback.RowBytes, 0, 0))
            throw new InvalidOperationException("Could not read back the contact sheet.");
        return new StillImages(width, height, [Encode(readback.Bytes, width, height)]);
    }

    /// <summary>How many pixels differ between the two frames of each pair, both drawn at 1x on the same canvas.</summary>
    /// <exception cref="InvalidOperationException">The images would be too large.</exception>
    public static IReadOnlyList<int> CountChangedPixels(
        IReadOnlyList<(ExportTimelineFrame Before, ExportTimelineFrame After)> pairs, Func<AnimationFrameSave, string?> resolveTexturePath)
    {
        var frames = pairs.SelectMany(p => new[] { p.Before, p.After }).ToList();
        if (frames.SelectMany(f => f.Layers).All(l => resolveTexturePath(l.Frame) is null)) return new int[pairs.Count];

        var rendered = RenderFrames(frames, resolveTexturePath, new StillRenderOptions(1, true, 0, false, null));
        ImageData Image(int i) => new(rendered.Width, rendered.Height, rendered.Frames[i].Rgba);
        return Enumerable.Range(0, pairs.Count)
            .Select(i => PixelDiff.Compute(Image(i * 2), Image(i * 2 + 1), 0).Bits.Sum(System.Numerics.BitOperations.PopCount)).ToList();
    }

    /// <summary>Tiles per row (about square, wider tiles first), rows, and the sheet size in pixels.</summary>
    internal static (int Columns, int Rows, int Width, int Height) SheetLayout(int count, int tileWidth, int tileHeight, int group = 1)
    {
        int columns = group * (int)Math.Ceiling(Math.Sqrt(count) / group);
        int rows = (count + columns - 1) / columns;
        return (columns, rows, SheetGap + columns * (tileWidth + SheetGap), SheetGap + rows * (tileHeight + LabelStrip + SheetGap));
    }

    private static RenderedAnimation RenderFrames(
        IReadOnlyList<ExportTimelineFrame> frames, Func<AnimationFrameSave, string?> resolveTexturePath, StillRenderOptions options)
    {
        var export = new AnimationExportOptions(1, options.Transparent, options.BackgroundArgb, options.Scale);
        var canvas = options.Bounds is { } b ? new CanvasRect(b.X, b.Y, b.Width, b.Height) : (CanvasRect?)null;
        float lightness = options.Transparent ? 0f : Lightness(options.BackgroundArgb);
        var rendered = ExportFrameRenderer.Render(
            frames, resolveTexturePath, 1f, export, MaxDimension, canvas,
            options.Grid || options.Shapes
                ? (c, index, ox, oy) =>
                {
                    if (options.Grid) DrawGrid(c, ox, oy, options.Scale, c.DeviceClipBounds, lightness);
                    if (options.Shapes) DrawShapes(c, frames[index], ox, oy, options.Scale);
                }
                : null,
            options.Shapes && canvas is null ? ShapeExtent(frames, options.Scale) : null);
        return rendered;
    }

    // Every shape of every frame, in offset space, with room for its name; null when there are none. Names and outlines have a
    // fixed size in output pixels, so what they take up in offset space shrinks as the scale grows.
    private static CanvasRect? ShapeExtent(IReadOnlyList<ExportTimelineFrame> frames, int scale)
    {
        using var font = new SKFont { Size = LabelSize };
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var s in frames.SelectMany(f => f.Layers).SelectMany(l => l.Shapes ?? []))
        {
            var (left, bottom, right, top) = (s.X, s.Y, s.X, s.Y);
            if (s.Kind == ExportShapeKind.Polygon && s.Points is { Length: >= 2 } p)
            {
                (left, right) = (s.X + p.Where((_, i) => i % 2 == 0).Min(), s.X + p.Where((_, i) => i % 2 == 0).Max());
                (bottom, top) = (s.Y + p.Where((_, i) => i % 2 == 1).Min(), s.Y + p.Where((_, i) => i % 2 == 1).Max());
            }
            else
            {
                float halfWidth = s.Param1, halfHeight = s.Kind == ExportShapeKind.Rect ? s.Param2 : s.Param1;
                (left, right, bottom, top) = (s.X - halfWidth, s.X + halfWidth, s.Y - halfHeight, s.Y + halfHeight);
            }
            const float outline = 2f;
            float name = string.IsNullOrEmpty(s.Name) ? 0f : font.MeasureText(s.Name) + 1f;
            minX = Math.Min(minX, left - outline / scale);
            maxX = Math.Max(maxX, Math.Max(right + outline / scale, left + name / scale));
            minY = Math.Min(minY, bottom - outline / scale);
            maxY = Math.Max(maxY, top + (name > 0 ? LabelSize + 3f : outline) / scale);
        }
        return minX > maxX ? null : new CanvasRect(minX, minY, maxX - minX, maxY - minY);
    }

    private static byte[] Encode(byte[] rgba, int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        System.Runtime.InteropServices.Marshal.Copy(rgba, 0, bitmap.GetPixels(), rgba.Length);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    // The preview's own shape drawing (colors, polygons, circles), then each shape's name at its top-left corner.
    private static void DrawShapes(SKCanvas canvas, ExportTimelineFrame frame, float originX, float originY, int scale)
    {
        var shapes = frame.Layers.SelectMany(l => l.Shapes ?? []).ToList();
        if (shapes.Count == 0) return;

        var infos = shapes.Select(s => new PreviewControl.PreviewShapeInfo(
            s.Kind switch { ExportShapeKind.Rect => PreviewControl.PreviewShapeKind.Rect, ExportShapeKind.Circle => PreviewControl.PreviewShapeKind.Circle, _ => PreviewControl.PreviewShapeKind.Polygon },
            s.X, s.Y, s.Param1, s.Param2, IsSelected: false, Points: s.Points, IsClosed: s.IsClosed)).ToArray();
        PreviewControl.DrawShapes(canvas, infos, originX, originY, scale);

        using var font = new SKFont { Size = LabelSize };
        using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 200), IsAntialias = true };
        using var fill = new SKPaint { Color = EditorColors.Shape.WithAlpha(255), IsAntialias = true };
        foreach (var s in shapes)
        {
            if (string.IsNullOrEmpty(s.Name)) continue;
            float sx = originX + s.X * scale, sy = originY - s.Y * scale;
            float left = sx, top = sy;
            switch (s.Kind)
            {
                case ExportShapeKind.Rect: left = sx - s.Param1 * scale; top = sy - s.Param2 * scale; break;
                case ExportShapeKind.Circle: left = sx - s.Param1 * scale; top = sy - s.Param1 * scale; break;
                case ExportShapeKind.Polygon when s.Points is { Length: >= 2 } p:
                    left = float.MaxValue; top = float.MaxValue;
                    for (int i = 0; i + 1 < p.Length; i += 2)
                    {
                        left = Math.Min(left, sx + p[i] * scale);
                        top = Math.Min(top, sy - p[i + 1] * scale);
                    }
                    break;
            }
            canvas.DrawText(s.Name, left + 1f, top - 2f, SKTextAlign.Left, font, shadow);
            canvas.DrawText(s.Name, left, top - 3f, SKTextAlign.Left, font, fill);
        }
    }

    private static float Lightness(uint argb) =>
        (((argb >> 16) & 0xFF) * 0.299f + ((argb >> 8) & 0xFF) * 0.587f + (argb & 0xFF) * 0.114f) / 255f;

    // Faint lines every GridStep offset units, and the origin axes on top.
    private static void DrawGrid(SKCanvas canvas, float originX, float originY, int scale, SKRectI bounds, float backgroundLightness)
    {
        byte shade = backgroundLightness > 0.5f ? (byte)0 : (byte)255;
        using var faint = new SKPaint { Color = new SKColor(shade, shade, shade, 64), StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        float step = GridStep * scale;
        for (float x = originX % step; x < bounds.Right; x += step) canvas.DrawLine(x, 0, x, bounds.Bottom, faint);
        for (float y = originY % step; y < bounds.Bottom; y += step) canvas.DrawLine(0, y, bounds.Right, y, faint);
        using var xAxis = new SKPaint { Color = new SKColor(230, 60, 60, 200), StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        using var yAxis = new SKPaint { Color = new SKColor(60, 200, 60, 200), StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        canvas.DrawLine(0, originY, bounds.Right, originY, xAxis);
        canvas.DrawLine(originX, 0, originX, bounds.Bottom, yAxis);
    }
}
