using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AnimationEditor.Core.IO;

/// <summary>
/// Converts frame regions between the pixels the editor keeps in memory and the fractions (UV) of a legacy file,
/// reading each texture's size with <see cref="ImageFileSize"/> so Core needs no image-decode dependency. Pixel files never
/// come through here.
/// </summary>
internal static class TextureCoordinateConverter
{
    /// <summary>
    /// Converts <paramref name="list"/> from UV to pixels in place; no-op when it already holds pixels. A UV region
    /// on a texture whose size can't be read has no pixel value, so it becomes <see cref="FrameRegion.Unset"/>; a frame
    /// with no texture is left alone.
    /// </summary>
    /// <returns>The regions that had no pixel value, as stored.</returns>
    internal static IReadOnlyDictionary<AnimationFrameSave, FrameRegion> ToPixels(AnimationChainListSave list, Func<string, (int Width, int Height)?> textureSize)
    {
        var unsized = new Dictionary<AnimationFrameSave, FrameRegion>(ReferenceEqualityComparer.Instance);
        if (list.CoordinateType == TextureCoordinateType.Pixel) return unsized;

        var sizeOf = Cached(textureSize);
        foreach (var frame in Frames(list))
        {
            if (string.IsNullOrEmpty(frame.TextureName)) continue;
            var region = FrameRegion.Of(frame);
            var size = sizeOf(frame.TextureName);
            if (size is null) unsized[frame] = region;
            (size is { } known ? ToPixels(region, known) : FrameRegion.Unset).ApplyTo(frame);
        }
        list.CoordinateType = TextureCoordinateType.Pixel;
        return unsized;
    }

    /// <summary>
    /// Runs <paramref name="write"/> with <paramref name="list"/> in <paramref name="format"/>, then restores the list
    /// exactly as it was. Needs no texture size when the list already is in that format.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A region needs the size of a texture that can't be read. Nothing has been changed or written.
    /// </exception>
    internal static void WriteAs(
        AnimationChainListSave list, TextureCoordinateType format, Func<string, (int Width, int Height)?> textureSize, Action write)
    {
        if (list.CoordinateType == format)
        {
            write();
            return;
        }

        var sizeOf = Cached(textureSize);
        ThrowIfUnsized(list, sizeOf, $"save with {format} coordinates");

        var original = list.CoordinateType;
        var regions = Frames(list).Select(frame => (Frame: frame, Region: FrameRegion.Of(frame))).ToList();
        try
        {
            foreach (var (frame, region) in regions)
            {
                if (sizeOf(frame.TextureName) is { } size)
                    (format == TextureCoordinateType.Pixel ? ToPixels(region, size) : ToUv(region, size)).ApplyTo(frame);
            }
            list.CoordinateType = format;
            write();
        }
        finally
        {
            foreach (var (frame, region) in regions) region.ApplyTo(frame);
            list.CoordinateType = original;
        }
    }

    /// <summary>
    /// Throws when a frame's region is set but its texture's size can't be read. 0,0,1,1 is "not set" only in pixels
    /// (<see cref="FrameRegion.Unset"/>); in UV it is the whole texture, a region like any other.
    /// </summary>
    internal static void ThrowIfUnsized(AnimationChainListSave list, Func<string, (int Width, int Height)?> textureSize, string action)
    {
        var unsized = Frames(list)
            .Where(frame => !string.IsNullOrEmpty(frame.TextureName)
                && (list.CoordinateType == TextureCoordinateType.UV || FrameRegion.Of(frame) != FrameRegion.Unset)
                && textureSize(frame.TextureName) is null)
            .Select(frame => frame.TextureName).Distinct().ToList();
        if (unsized.Count > 0)
            throw new InvalidOperationException(
                $"Cannot {action}: texture size could not be resolved for: {string.Join(", ", unsized)}. " +
                $"Fix or rebuild the missing {Plural.Noun(unsized.Count, "texture")}.");
    }

    /// <summary>Reads sizes of textures named relative to <paramref name="directory"/>; null for an empty name or an unreadable image.</summary>
    internal static Func<string, (int Width, int Height)?> SizesIn(
        string directory, Action<string>? reading = null) => name =>
    {
        if (string.IsNullOrEmpty(name)) return null;
        string path = System.IO.Path.IsPathRooted(name) ? name : System.IO.Path.Combine(directory, name.Replace('\\', '/'));
        reading?.Invoke(path);
        return ImageFileSize.Read(path);
    };

    private static FrameRegion ToPixels(FrameRegion uv, (int Width, int Height) size)
    {
        return new(Edge(uv.Left, size.Width), Edge(uv.Top, size.Height), Edge(uv.Right, size.Width), Edge(uv.Bottom, size.Height));

        // A whole pixel's fraction is a rounded float, so it multiplies back to a little off that pixel (#2190). One rounding
        // is off by at most 2^-24 of the texture (of the edge, when that is past it). Two are allowed: an edge stored as
        // left + width has both. Anything further off was stored as a fraction of a pixel.
        static float Edge(float fraction, int length)
        {
            double pixel = (double)fraction * length;
            double whole = Math.Round(pixel);
            double floatError = Math.Max(length, Math.Abs(pixel)) * Math.Pow(2, -23);
            return (float)(Math.Abs(pixel - whole) <= floatError ? whole : pixel);
        }
    }

    private static FrameRegion ToUv(FrameRegion pixels, (int Width, int Height) size) =>
        new(pixels.Left / size.Width, pixels.Top / size.Height, pixels.Right / size.Width, pixels.Bottom / size.Height);

    private static Func<string, (int Width, int Height)?> Cached(Func<string, (int Width, int Height)?> textureSize)
    {
        var sizes = new Dictionary<string, (int Width, int Height)?>(StringComparer.OrdinalIgnoreCase);
        return name =>
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!sizes.TryGetValue(name, out var size)) sizes[name] = size = textureSize(name);
            return size;
        };
    }

    private static IEnumerable<AnimationFrameSave> Frames(AnimationChainListSave list) =>
        list.AnimationChains.SelectMany(chain => chain.Frames);
}
