using AnimationEditor.App.Services;
using AnimationEditor.Core.Sequences;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;
using System;
using System.Collections.Generic;

namespace AnimationEditor.App.Controls;

/// <summary>
/// Draws one composite cell of a reference clip's filmstrip: the sprites of a <see cref="ScenePose"/> through the same
/// renderer as the sequence thumbnails (<see cref="SequenceThumbnailRenderer.Render"/>), fitted to a square the height of
/// the film row. Synchronous, from the shared decoded sheets; nothing here disposes a sheet.
/// </summary>
internal static class ReferenceCellRenderer
{
    /// <summary>The bitmap of <paramref name="pose"/> at most <paramref name="size"/> pixels square, or null when no sprite has a readable texture.</summary>
    public static SKBitmap? Render(ScenePose pose, int size, Func<string, SKBitmap?> sheetOf)
    {
        var sprites = new List<ThumbnailSprite>(pose.Layers.Count);
        foreach (var layer in pose.Layers)
        {
            if (string.IsNullOrEmpty(layer.Texture) || sheetOf(layer.Texture) is not { } sheet) continue;
            var frame = new AnimationFrameSave
            {
                LeftCoordinate = layer.Left, RightCoordinate = layer.Right, TopCoordinate = layer.Top, BottomCoordinate = layer.Bottom,
                FlipHorizontal = layer.FlipH, FlipVertical = layer.FlipV, FlipDiagonal = layer.FlipD,
            };
            sprites.Add(new ThumbnailSprite(sheet, frame, layer.Color, layer.OffsetX, layer.OffsetY, layer.Scale));
        }
        return SequenceThumbnailRenderer.Render(sprites, size, size);
    }
}
