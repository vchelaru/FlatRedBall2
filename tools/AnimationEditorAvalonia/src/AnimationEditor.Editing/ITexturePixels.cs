namespace AnimationEditor.Editing;

/// <summary>A pixel rectangle; <paramref name="Right"/> and <paramref name="Bottom"/> are one past the last pixel.</summary>
public readonly record struct PixelBounds(int Left, int Top, int Right, int Bottom);

/// <summary>The visible (not fully transparent) pixels of an image of <paramref name="Width"/> by <paramref name="Height"/>.</summary>
/// <param name="IsVisible">Whether the pixel at x, y is visible. Only for a pixel inside the image.</param>
public sealed record VisiblePixels(int Width, int Height, Func<int, int, bool> IsVisible);

/// <summary>Reads image pixels for edits that depend on the art. Implemented by the caller, since this project has no image decoder.</summary>
public interface ITexturePixels
{
    /// <summary>
    /// Finds the smallest rectangle holding every pixel of <paramref name="region"/> that is not fully transparent, in image
    /// pixels. <paramref name="visible"/> is null when there is none. False when the image cannot be decoded.
    /// </summary>
    bool TryFindVisible(string absolutePath, PixelBounds region, out PixelBounds? visible);

    /// <summary>The image's visible pixels, valid until the next call; null when it cannot be decoded.</summary>
    VisiblePixels? ReadVisible(string absolutePath);
}
