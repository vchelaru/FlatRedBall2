using System;
using System.IO;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Paths;
using SkiaSharp;

namespace AnimationEditor.Views.Services;

/// <summary>
/// Decodes an image file through .NET's file API instead of <see cref="SKBitmap.Decode(string)"/>:
/// Skia opens a path natively and quietly returns null for a Windows path past the classic
/// 260-character limit, which .NET reads without complaint. Every file decode in the editor goes
/// through here so a deeply nested project loads the same as a shallow one.
/// </summary>
public static class SkiaFileDecoder
{
    /// <summary>The decoded bitmap, or null when the file is missing, unreadable, not an image or too large.</summary>
    public static SKBitmap? DecodeFile(string path) => DecodeFile(path, out _);

    /// <summary>The size in the image's header, without decoding it, or null when the file is missing, unreadable or not an image.</summary>
    public static (int Width, int Height)? ReadSize(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            using SKCodec? codec = SKCodec.Create(stream);
            return codec is null ? null : (codec.Info.Width, codec.Info.Height);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>True when the file was read and is not an image. A file that cannot be read now may still be one, and one too large to decode is.</summary>
    public static bool IsNotAnImage(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            using SKCodec? codec = SKCodec.Create(stream);
            return codec is null;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Why the file is not usable as a texture, or null when it is: a PNG, JPEG, GIF or BMP whose every pixel decodes.
    /// <see cref="DecodeFile(string)"/> is more lenient: it also returns the part of a cut-off image that is there.
    /// </summary>
    public static string? TextureProblem(string path)
    {
        try
        {
            using SKData data = SKData.CreateCopy(File.ReadAllBytes(path));
            using SKCodec? codec = SKCodec.Create(data);
            if (codec is null) return "it is damaged or not an image";
            if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Gif or SKEncodedImageFormat.Bmp))
                return $"it is a {codec.EncodedFormat} image; save it as a PNG";
            SKImageInfo info = codec.Info;
            if (ImageSizeLimit.Exceeds(info.Width, info.Height)) return ImageSizeLimit.Describe(new FilePath(path).NoPath, info.Width, info.Height);

            using var bitmap = new SKBitmap(info);
            return codec.GetPixels(info, bitmap.GetPixels()) == SKCodecResult.Success
                ? null
                : "the file is damaged or cut off; export it again";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ex.Message; }
    }

    /// <summary>
    /// Like <see cref="DecodeFile(string)"/>, and also explains a failure the user can act on:
    /// <paramref name="error"/> is set for an image too large to decode (see <see cref="ImageSizeLimit"/>),
    /// and null for a missing or unreadable file or a non-image, which callers report their own way.
    /// Never throws for an oversized image; Skia throws "Unable to allocate pixels" there.
    /// </summary>
    public static SKBitmap? DecodeFile(string path, out string? error)
    {
        error = null;
        byte[] bytes;
        try { bytes = File.ReadAllBytes(path); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }

        // SKBitmap.Decode(byte[]) throws when no codec accepts the bytes (a zero-byte or
        // truncated file); callers expect null there, the way the path overload behaved.
        using SKData data = SKData.CreateCopy(bytes);
        using SKCodec? codec = SKCodec.Create(data);
        if (codec == null) return null;

        // Check the header's size before decoding: the decode is what throws for a huge image.
        SKImageInfo info = codec.Info;
        if (ImageSizeLimit.Exceeds(info.Width, info.Height))
        {
            error = ImageSizeLimit.Describe(new FilePath(path).NoPath, info.Width, info.Height);
            return null;
        }

        try { return SKBitmap.Decode(codec); }
        catch (Exception ex)
        {
            // Under the size limit but still not allocatable (the machine is out of memory).
            error = $"Could not decode {new FilePath(path).NoPath}: {ex.Message}";
            return null;
        }
    }
}
