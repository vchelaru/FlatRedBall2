namespace Mahjong.Rendering;

/// <summary>
/// Says when the board's pixel scale has stopped changing (zoom or window resize), so the tile atlas
/// re-renders once at the final size instead of during the gesture. Settled once the scale has held
/// still for <see cref="SettleFrames"/> frames and <see cref="SettleSeconds"/>. Both are needed: a
/// trackpad pinch skips frames, and a slow frame's input is only read the frame after it. The same
/// rule as the engine's font rebuild freeze.
/// </summary>
public sealed class ZoomSettle
{
    public const int SettleFrames = 3;
    public const float SettleSeconds = 0.15f;

    private float? _scale;
    private int _unchangedFrames = SettleFrames;
    private float _unchangedSeconds = SettleSeconds;

    /// <summary>Call once per frame with the current scale. Returns true when it has settled.</summary>
    public bool Update(float scale, float deltaSeconds)
    {
        if (_scale is float last && last != scale)
        {
            _unchangedFrames = 0;
            _unchangedSeconds = 0;
        }
        else if (_scale != null)
        {
            _unchangedFrames++;
            _unchangedSeconds += deltaSeconds;
        }
        _scale = scale;
        return _unchangedFrames >= SettleFrames && _unchangedSeconds >= SettleSeconds;
    }
}
