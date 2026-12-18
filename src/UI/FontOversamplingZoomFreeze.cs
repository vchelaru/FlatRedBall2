using System;
using System.Collections.Generic;
using FlatRedBall2.Rendering;

namespace FlatRedBall2.UI;

/// <summary>
/// Decides, once per frame, what Gum's <c>TextRuntime.OversamplingRegenerateThresholdPixels</c> should be
/// so a font is never rebuilt while a camera's Gum zoom is changing. From any frame where a camera's zoom
/// differs from its own value last frame, the threshold is <see cref="float.MaxValue"/>. It goes back to
/// whatever the game had set once every zoom has held still for <see cref="SettleFrames"/> frames and
/// <see cref="SettleSeconds"/>, and Gum rebuilds once at the final size.
/// </summary>
/// <remarks>
/// Both conditions are needed. A trackpad pinch skips frames, so one unchanged frame is not a stop.
/// A long frame's input is read the frame after it, so elapsed time alone is not either.
/// </remarks>
internal sealed class FontOversamplingZoomFreeze
{
    internal const int SettleFrames = 3;
    internal const double SettleSeconds = 0.15;

    private Dictionary<Camera, (float World, float ScreenSpace)> _previousZooms = new();
    private Dictionary<Camera, (float World, float ScreenSpace)> _currentZooms = new();
    private float? _savedThreshold;
    private int _unchangedFrames;
    private TimeSpan _lastChange;

    /// <summary>Returns the threshold to assign this frame.</summary>
    /// <param name="now">Unscaled time since the game started.</param>
    internal float Update(IReadOnlyList<Camera> cameras, float currentThreshold, TimeSpan now)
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
            _unchangedFrames = 0;
            _lastChange = now;
            return float.MaxValue;
        }

        if (_savedThreshold is not float saved)
            return currentThreshold;

        _unchangedFrames++;
        if (_unchangedFrames < SettleFrames || (now - _lastChange).TotalSeconds < SettleSeconds)
            return float.MaxValue;

        _savedThreshold = null;
        return saved;
    }
}
