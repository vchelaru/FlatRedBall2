using AnimationEditor.Core.IO;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>A box in offset space (Y up, from the entity's origin).</summary>
public readonly record struct DrawnBox(float CenterX, float CenterY, float HalfWidth, float HalfHeight)
{
    public float Left => CenterX - HalfWidth;
    public float Right => CenterX + HalfWidth;
    public float Bottom => CenterY - HalfHeight;
    public float Top => CenterY + HalfHeight;
}

/// <summary>Where a frame's visible pixels are drawn. <paramref name="Box"/> is null when it shows none, or when <paramref name="Problem"/> says why they could not be read.</summary>
public sealed record DrawnPixels(DrawnBox? Box, string? Problem = null)
{
    /// <summary>The visible pixels of every frame of <paramref name="doc"/>, a file at <paramref name="path"/> as <see cref="AnimationFileReader"/> read it.</summary>
    public static IReadOnlyDictionary<AnimationFrameSave, DrawnPixels> Read(AnimationChainListSave doc, string path, ITexturePixels pixels)
    {
        // Same frames, with the regions in pixels.
        var loaded = doc.CoordinateType == TextureCoordinateType.UV ? AnimationFileLoader.Load(path) : null;
        var inPixels = loaded?.List ?? doc;
        var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
        var result = new Dictionary<AnimationFrameSave, DrawnPixels>(ReferenceEqualityComparer.Instance);
        foreach (var (chain, source) in inPixels.AnimationChains.Zip(doc.AnimationChains))
            for (int i = 0; i < chain.Frames.Count; i++)
            {
                var drawn = Read(chain, i, FrameLengthUnit.Of(inPixels), folder, pixels);
                result[source.Frames[i]] = drawn.Problem is null && loaded?.UnsizedRegions.ContainsKey(chain.Frames[i]) == true
                    ? new(null, $"the size of texture '{chain.Frames[i].TextureName}' could not be read")
                    : drawn;
            }
        return result;
    }

    private static DrawnPixels Read(AnimationChainSave chain, int index, FrameLengthUnit unit, string folder, ITexturePixels pixels)
    {
        var frame = chain.Frames[index];
        if (string.IsNullOrEmpty(frame.TextureName)) return new(Box: null);
        var texture = TexturePathHelper.ResolveDisplayPath(frame.TextureName, folder);
        if (!File.Exists(texture)) return new(null, $"texture '{frame.TextureName}' not found");
        return pixels.TryFindVisible(texture, Region(frame), out var visible)
            ? new(visible is { } found ? Place(chain, index, unit, found) : null)
            : new(null, $"texture '{frame.TextureName}' could not be read as an image");
    }

    internal static PixelBounds Region(AnimationFrameSave frame)
    {
        int left = FrameDisplayValues.GetPixelX(frame), top = FrameDisplayValues.GetPixelY(frame);
        return new(left, top, left + FrameDisplayValues.GetPixelWidth(frame), top + FrameDisplayValues.GetPixelHeight(frame));
    }

    /// <summary>Where <paramref name="visible"/>, a rectangle of the texture, is drawn when the frame starts: flips, scale and offset applied.</summary>
    internal static DrawnBox Place(AnimationChainSave chain, int index, FrameLengthUnit unit, PixelBounds visible)
    {
        var frame = chain.Frames[index];
        var region = Region(frame);
        int width = region.Right - region.Left, height = region.Bottom - region.Top;

        // From the frame's center, Y down as in the image, then placed as the sprite is drawn: diagonal flip, H and V flips, scale, offset.
        var (x0, x1) = (visible.Left - region.Left - width / 2f, visible.Right - region.Left - width / 2f);
        var (y0, y1) = (visible.Top - region.Top - height / 2f, visible.Bottom - region.Top - height / 2f);
        if (frame.FlipDiagonal) (x0, x1, y0, y1) = (y0, y1, x0, x1);
        if (frame.FlipHorizontal) (x0, x1) = (-x1, -x0);
        if (frame.FlipVertical) (y0, y1) = (-y1, -y0);
        var drawn = KeyframeSampler.Sample(chain, unit, index, 0);
        return new(
            drawn.OffsetX + (x0 + x1) / 2f * drawn.ScaleX, drawn.OffsetY - (y0 + y1) / 2f * drawn.ScaleY,
            (x1 - x0) / 2f * Math.Abs(drawn.ScaleX), (y1 - y0) / 2f * Math.Abs(drawn.ScaleY));
    }
}
