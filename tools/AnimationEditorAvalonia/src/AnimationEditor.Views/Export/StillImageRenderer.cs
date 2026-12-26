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

/// <summary>A part of the picture <see cref="StillImageRenderer.RenderSections"/> draws. Every <paramref name="Group"/> tiles in a row stay side by side.</summary>
/// <param name="Shapes">True to draw the shapes of its frames also when the options do not ask for shapes.</param>
public sealed record StillSection(
    string? Heading, IReadOnlyList<string> Lines, IReadOnlyList<ExportTimelineFrame> Frames, IReadOnlyList<string> Labels,
    Func<AnimationFrameSave, string?> ResolveTexture, int Group = 1, bool Shapes = false);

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
    private const int NameLine = 14;
    private const int NameGap = 10;
    private const int LabelStrip = 20;
    private const int LabelLine = 15;
    private const int WidestLabel = 128;
    private const float HeadingSize = 16f;
    private const int HeadingLine = 22;
    private const int SectionGap = 16;
    private const int NarrowestText = 800;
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
    /// Every <paramref name="group"/> tiles in a row stay side by side. A label wraps rather than make the columns wide.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing drawable, or the sheet would be too large (lower the scale).</exception>
    public static StillImages RenderSheet(
        IReadOnlyList<ExportTimelineFrame> frames, IReadOnlyList<string> labels,
        Func<AnimationFrameSave, string?> resolveTexturePath, StillRenderOptions options, int group = 1)
    {
        return RenderSections([new StillSection(null, [], frames, labels, resolveTexturePath, group)], options);
    }

    /// <summary>
    /// One PNG of the <paramref name="sections"/> under each other: the heading, the lines of text, then the tiles in rows, each with its
    /// label under it. The tiles of a section share one canvas. Text that is too long wraps.
    /// </summary>
    /// <exception cref="InvalidOperationException">A section with frames has nothing drawable, or the image would be too large.</exception>
    public static StillImages RenderSections(IReadOnlyList<StillSection> sections, StillRenderOptions options)
    {
        using var font = new SKFont { Size = LabelSize };
        using var headingFont = new SKFont { Size = HeadingSize, Embolden = true };
        var rendered = sections.Select(s => s.Frames.Count == 0 ? null : RenderFrames(s.Frames, s.ResolveTexture, options with { Shapes = options.Shapes || s.Shapes })).ToList();
        // A label makes its tile wider only up to a limit, then it wraps.
        var tileWidths = sections.Zip(rendered, (s, r) => r is null ? 0
            : Math.Max(r.Width, Math.Min(WidestLabel, (int)Math.Ceiling(s.Labels.Select(l => font.MeasureText(l)).DefaultIfEmpty(0f).Max())))).ToList();
        int width = sections.Zip(tileWidths, (s, tile) => tile == 0 ? 0 : SheetGap + SheetColumns(s.Frames.Count, s.Group) * (tile + SheetGap)).Append(sections.Any(s => s.Heading is not null) ? NarrowestText : 0).Max();

        var texts = new List<(string Text, float X, float Baseline, SKFont Font)>();
        var tiles = new List<(RenderedAnimation Rendered, int Index, float X, float Y)>();
        int y = SheetGap;
        void Write(string text, float x, int top, int wrapAt, SKFont with, int lineHeight, out int lines)
        {
            var wrapped = Wrap(text, with, wrapAt);
            for (int i = 0; i < wrapped.Count; i++) texts.Add((wrapped[i], x, top + with.Size + 3f + i * lineHeight, with));
            lines = wrapped.Count;
        }
        for (int s = 0; s < sections.Count; s++)
        {
            var section = sections[s];
            if (s > 0) y += SectionGap;
            if (section.Heading is not null)
            {
                Write(section.Heading, SheetGap, y, width - 2 * SheetGap, headingFont, HeadingLine, out int lines);
                y += lines * HeadingLine;
            }
            foreach (var line in section.Lines)
            {
                Write(line, SheetGap, y, width - 2 * SheetGap, font, LabelLine, out int lines);
                y += lines * LabelLine;
            }
            if (section.Heading is not null || section.Lines.Count > 0) y += SheetGap;
            if (rendered[s] is not { } images) continue;

            int tile = tileWidths[s], columns = Math.Max(1, (width - SheetGap) / (tile + SheetGap) / section.Group) * section.Group;
            for (int first = 0; first < section.Frames.Count; first += columns)
            {
                int most = 1;
                for (int i = first; i < Math.Min(first + columns, section.Frames.Count); i++)
                {
                    float x = SheetGap + (i - first) * (tile + SheetGap);
                    tiles.Add((images, i, x, y));
                    Write(i < section.Labels.Count ? section.Labels[i] : "", x, y + images.Height, tile, font, LabelLine, out int lines);
                    most = Math.Max(most, lines);
                }
                y += images.Height + LabelStrip + (most - 1) * LabelLine + SheetGap;
            }
        }
        return ComposeSheet(width, y, sections.Count > 1 ? "Lower --scale, or draw one file at a time." : "Lower --scale.", (canvas, paint) =>
        {
            foreach (var (from, index, x, top) in tiles) DrawTile(canvas, from, index, x, top);
            foreach (var (text, x, baseline, with) in texts) canvas.DrawText(text, x, baseline, SKTextAlign.Left, with, paint);
        });
    }

    /// <summary>The lines of <paramref name="text"/> when none may be wider than <paramref name="width"/>, broken at spaces, and inside a word only when the word alone is too wide.</summary>
    internal static IReadOnlyList<string> Wrap(string text, SKFont font, float width)
    {
        var lines = new List<string> { "" };
        foreach (var word in text.Split(' '))
        {
            var joined = lines[^1].Length == 0 ? word : $"{lines[^1]} {word}";
            if (font.MeasureText(joined) <= width) { lines[^1] = joined; continue; }
            if (lines[^1].Length > 0) lines.Add("");
            var rest = word;
            while (rest.Length > 1 && font.MeasureText(rest) > width)
            {
                int fits = rest.Length - 1;
                while (fits > 1 && font.MeasureText(rest[..fits]) > width) fits--;
                lines[^1] = rest[..fits];
                lines.Add("");
                rest = rest[fits..];
            }
            lines[^1] = rest;
        }
        return lines;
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

    // Tiles per row that make a sheet of that many about square.
    private static int SheetColumns(int count, int group) => group * (int)Math.Ceiling(Math.Sqrt(count) / group);

    private static RenderedAnimation RenderFrames(
        IReadOnlyList<ExportTimelineFrame> frames, Func<AnimationFrameSave, string?> resolveTexturePath, StillRenderOptions options)
    {
        var export = new AnimationExportOptions(1, options.Transparent, options.BackgroundArgb, options.Scale);
        var canvas = options.Bounds is { } b ? new CanvasRect(b.X, b.Y, b.Width, b.Height) : (CanvasRect?)null;
        float lightness = options.Transparent ? 0f : Lightness(options.BackgroundArgb);
        var names = options.Shapes ? frames.Select(f => f.Layers.SelectMany(l => l.Shapes ?? []).Where(s => !string.IsNullOrEmpty(s.Name)).Select(s => s.Name).ToList()).ToList() : [];
        using var font = new SKFont { Size = LabelSize };
        // The names have a column of their own, past every sprite and shape, so that they cover nothing.
        int widest = (int)Math.Ceiling(names.SelectMany(n => n).Select(n => font.MeasureText(n)).DefaultIfEmpty(0f).Max()) + 1;
        bool named = names.Any(n => n.Count > 0);
        var rendered = ExportFrameRenderer.Render(
            frames, resolveTexturePath, 1f, export, MaxDimension, canvas,
            options.Grid || options.Shapes
                ? (c, index, ox, oy) =>
                {
                    if (options.Grid) DrawGrid(c, ox, oy, options.Scale, c.DeviceClipBounds, lightness);
                    if (options.Shapes) DrawShapes(c, frames[index], ox, oy, options.Scale, Math.Max(0, c.DeviceClipBounds.Right - widest));
                }
                : null,
            options.Shapes && canvas is null ? ShapeExtent(frames, options.Scale) : null,
            named ? NameGap + widest : 0, named ? names.Max(n => n.Count) * NameLine : 0);
        return rendered;
    }

    // Every shape of every frame, in offset space; null when there are none. Outlines have a fixed size in output pixels, so what
    // they take up in offset space shrinks as the scale grows.
    private static CanvasRect? ShapeExtent(IReadOnlyList<ExportTimelineFrame> frames, int scale)
    {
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
            minX = Math.Min(minX, left - outline / scale);
            maxX = Math.Max(maxX, right + outline / scale);
            minY = Math.Min(minY, bottom - outline / scale);
            maxY = Math.Max(maxY, top + outline / scale);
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

    // The preview's own shape drawing (colors, polygons, circles), then each shape's name from nameLeft on, with a line to the shape.
    private static void DrawShapes(SKCanvas canvas, ExportTimelineFrame frame, float originX, float originY, int scale, float nameLeft)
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
        using var line = new SKPaint { Color = EditorColors.Shape.WithAlpha(140), StrokeWidth = 1f, IsStroke = true, IsAntialias = true };
        var canvasArea = canvas.DeviceClipBounds;
        var named = shapes.Where(s => !string.IsNullOrEmpty(s.Name)).Select(s => (s.Name, At: NamedPoint(s, originX, originY, scale)))
            .Where(s => s.At.Y >= canvasArea.Top && s.At.Y <= canvasArea.Bottom).OrderBy(s => s.At.Y).ToList();
        // Each name beside its shape, pushed down past the one above it, and all of them up when the last would fall off.
        var middles = new List<float>();
        foreach (var (_, at) in named) middles.Add(Math.Max(at.Y, middles.Count == 0 ? NameLine / 2f : middles[^1] + NameLine));
        float bottom = canvasArea.Bottom - NameLine / 2f;
        for (int i = middles.Count - 1; i >= 0; i--, bottom -= NameLine) middles[i] = Math.Min(middles[i], bottom);
        foreach (var ((name, at), middle) in named.Zip(middles))
        {
            if (at.X < nameLeft) canvas.DrawLine(at.X, at.Y, nameLeft - 2f, middle, line);
            float baseline = middle + LabelSize / 3f;
            canvas.DrawText(name, nameLeft + 1f, baseline + 1f, SKTextAlign.Left, font, shadow);
            canvas.DrawText(name, nameLeft, baseline, SKTextAlign.Left, font, fill);
        }
    }

    // Where the line to a shape's name starts: a rectangle's top-right corner, the rightmost point of the others.
    private static SKPoint NamedPoint(ExportShape s, float originX, float originY, int scale)
    {
        var (x, y) = (s.X, s.Y);
        if (s.Kind == ExportShapeKind.Rect) (x, y) = (x + s.Param1, y + s.Param2);
        else if (s.Kind == ExportShapeKind.Circle) x += s.Param1;
        else if (s.Points is { Length: >= 2 } p)
        {
            int right = Enumerable.Range(0, p.Length / 2).MaxBy(i => p[i * 2]);
            (x, y) = (x + p[right * 2], y + p[right * 2 + 1]);
        }
        return new(originX + x * scale, originY - y * scale);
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
