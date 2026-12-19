using System;
using System.Collections.Generic;
using AnimationEditor.Core.Export;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Views.Export;

/// <summary>Picks the encoder for an <see cref="AnimatedImageFormat"/>.</summary>
public static class AnimatedImageRenderers
{
    /// <exception cref="InvalidOperationException">Nothing drawable, the image would be too large, or encoding failed.</exception>
    public static byte[] Render(
        AnimatedImageFormat format,
        IReadOnlyList<ExportSourceChain> sources,
        Func<AnimationFrameSave, string?> resolveTexturePath,
        float offsetMultiplier,
        AnimationExportOptions options)
    {
        if (ReferenceEquals(format, AnimatedImageFormat.Gif))
            return GifRenderer.Render(sources, resolveTexturePath, offsetMultiplier, options);
        if (ReferenceEquals(format, AnimatedImageFormat.Webp))
            return WebpRenderer.Render(sources, resolveTexturePath, offsetMultiplier, options);
        throw new ArgumentOutOfRangeException(nameof(format));
    }

    /// <summary>Encodes a timeline planned with <paramref name="format"/>'s own delays (<see cref="AnimatedImageFormat.Plan(double, Func{double, IReadOnlyList{ExportLayer}}, int)"/>).</summary>
    /// <exception cref="InvalidOperationException">Nothing drawable, the image would be too large, or encoding failed.</exception>
    public static byte[] Render(
        AnimatedImageFormat format,
        IReadOnlyList<ExportTimelineFrame> timeline,
        Func<AnimationFrameSave, string?> resolveTexturePath,
        float offsetMultiplier,
        AnimationExportOptions options)
    {
        if (ReferenceEquals(format, AnimatedImageFormat.Gif))
            return GifRenderer.Render(timeline, resolveTexturePath, offsetMultiplier, options);
        if (ReferenceEquals(format, AnimatedImageFormat.Webp))
            return WebpRenderer.Render(timeline, resolveTexturePath, offsetMultiplier, options);
        throw new ArgumentOutOfRangeException(nameof(format));
    }
}
