namespace AnimationEditor.Editing;

/// <summary>A pixel rectangle; <paramref name="Right"/> and <paramref name="Bottom"/> are one past the last pixel.</summary>
public readonly record struct PixelBounds(int Left, int Top, int Right, int Bottom);

/// <summary>Reads image pixels for edits that depend on the art. Implemented by the caller, since this project has no image decoder.</summary>
public interface ITexturePixels
{
    /// <summary>
    /// Finds the smallest rectangle holding every pixel of <paramref name="region"/> that is not fully transparent, in image
    /// pixels. <paramref name="visible"/> is null when there is none. False when the image cannot be decoded.
    /// </summary>
    bool TryFindVisible(string absolutePath, PixelBounds region, out PixelBounds? visible);
}
