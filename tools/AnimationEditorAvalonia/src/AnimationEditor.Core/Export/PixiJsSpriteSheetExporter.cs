using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AnimationEditor.Core.Export;

/// <summary>
/// Pure converter from the editor's save model to a PixiJS spritesheet manifest. Stateless and
/// dependency-free so it can be unit-tested directly: feed it an <see cref="AnimationChainListSave"/>
/// plus a texture-size resolver and assert on the returned JSON. The file dialog / disk write live
/// in the app layer.
/// </summary>
/// <remarks>
/// Fidelity gaps (PixiJS spritesheets cannot carry these, so they are dropped with a warning):
/// every <see cref="ChainDataKind"/>, and multiple source textures (PixiJS <c>meta.image</c> is a
/// single sheet). Coordinates are read from the in-memory model: UV (0–1) coords are multiplied by
/// the resolved texture size; Pixel coords are used directly (so the resolver is only consulted for
/// UV input and for <c>sourceSize</c>).
/// </remarks>
public static class PixiJsSpriteSheetExporter
{
    /// <summary>
    /// Converts <paramref name="acls"/> to a PixiJS spritesheet. <paramref name="textureSizeResolver"/>
    /// maps a frame's <see cref="AnimationFrameSave.TextureName"/> to its pixel size, or <c>null</c>
    /// when the PNG can't be read; frames whose size is unresolvable (UV input only) are skipped with
    /// a warning.
    /// </summary>
    public static ExportResult Export(
        AnimationChainListSave acls,
        Func<string, (int Width, int Height)?> textureSizeResolver)
    {
        ArgumentNullException.ThrowIfNull(acls);
        ArgumentNullException.ThrowIfNull(textureSizeResolver);

        var sheet = new PixiJsSpriteSheet();
        var warnings = new List<string>();
        var distinctTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var orderedTextures = new List<string>();
        var skipped = new HashSet<AnimationFrameSave>();

        foreach (var chain in acls.AnimationChains)
        {
            // Frame keys live in one global map; disambiguate so duplicate chain names can't
            // silently overwrite each other's frames.
            string animationName = ExportNames.MakeUnique(chain.Name, sheet.Animations.Keys);
            if (animationName != chain.Name) warnings.Add(ExportNames.RenameWarning(chain.Name, animationName));
            var frameKeys = new List<string>(chain.Frames.Count);

            for (int i = 0; i < chain.Frames.Count; i++)
            {
                var frame = chain.Frames[i];

                if (!string.IsNullOrEmpty(frame.TextureName) && distinctTextures.Add(frame.TextureName))
                    orderedTextures.Add(frame.TextureName);

                if (!FrameSourceRect.TryResolve(frame, acls.CoordinateType, textureSizeResolver, out var region))
                {
                    warnings.Add($"Frame {i} of '{chain.Name}' was skipped: texture " +
                                 $"'{frame.TextureName}' could not be read to convert UV coordinates to pixels.");
                    skipped.Add(frame);
                    continue;
                }

                var rect = new PixiJsRect { X = region.X, Y = region.Y, W = region.Width, H = region.Height };
                string frameKey = ExportNames.MakeUnique($"{chain.Name}_{i}", sheet.Frames.Keys);
                sheet.Frames[frameKey] = new PixiJsFrameData
                {
                    Frame = rect,
                    SourceSize = new PixiJsSize { W = rect.W, H = rect.H },
                    SpriteSourceSize = new PixiJsRect { X = 0, Y = 0, W = rect.W, H = rect.H },
                };
                frameKeys.Add(frameKey);
            }

            sheet.Animations[animationName] = frameKeys;
        }

        string firstTexture = orderedTextures.Count > 0 ? orderedTextures[0] : string.Empty;
        sheet.Meta.Image = firstTexture;

        if (orderedTextures.Count > 1)
            warnings.Add($"This .achx references {orderedTextures.Count} textures, but a PixiJS " +
                         $"spritesheet is a single sheet; meta.image was set to '{firstTexture}'.");
        // A length under a millisecond is already reported as a frame length.
        var dropped = ChainData.Dropped(acls.AnimationChains, acls.TimeMeasurementUnit, skipped, ChainDataKind.FrameLengthUnderAMillisecond,
            ChainDataKind.TokenBinding); // an export needs a bound field's baked value, not its binding
        if (dropped.Count > 0)
            warnings.Add(ExportWarning.Dropped(dropped, "a PixiJS spritesheet"));

        return new ExportResult(
            JsonSerializer.Serialize(sheet, PixiJsJsonContext.Default.PixiJsSpriteSheet), warnings, orderedTextures);
    }
}
