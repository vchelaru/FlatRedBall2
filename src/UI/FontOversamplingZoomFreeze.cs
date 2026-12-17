using System.Collections.Generic;
using FlatRedBall2.Rendering;

namespace FlatRedBall2.UI;

/// <summary>
/// Decides, once per frame, what Gum's <c>TextRuntime.OversamplingRegenerateThresholdPixels</c> should be
/// so a font is never rebuilt while a camera's Gum zoom is changing. While any camera's zoom differs from
/// its own value last frame, the threshold is <see cref="float.MaxValue"/>; on the first unchanged frame it
/// goes back to whatever the game had set, and Gum rebuilds once at the final size.
/// </summary>
internal sealed class FontOversamplingZoomFreeze
{
    private Dictionary<Camera, (float World, float ScreenSpace)> _previousZooms = new();
    private Dictionary<Camera, (float World, float ScreenSpace)> _currentZooms = new();
    private float? _savedThreshold;

    /// <summary>Returns the threshold to assign this frame.</summary>
    internal float Update(IReadOnlyList<Camera> cameras, float currentThreshold)
    {
        bool anyChanged = false;
        _currentZooms.Clear();
        for (int i = 0; i < cameras.Count; i++)
        {
            var camera = cameras[i];
            var zooms = (GumRenderBatch.Instance.ResolveZoom(camera), GumRenderBatch.ScreenSpaceInstance.ResolveZoom(camera));
            if (_previousZooms.TryGetValue(camera, out var previous) && previous != zooms)
                anyChanged = true;
            _currentZooms[camera] = zooms;
        }
        (_previousZooms, _currentZooms) = (_currentZooms, _previousZooms);

        if (anyChanged)
        {
            _savedThreshold ??= currentThreshold;
            return float.MaxValue;
        }

        if (_savedThreshold is float saved)
        {
            _savedThreshold = null;
            return saved;
        }

        return currentThreshold;
    }
}
