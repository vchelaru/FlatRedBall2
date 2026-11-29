namespace IGB4.Logic;

/// <summary>
/// Grid scroll speed: a base that ramps up with elapsed time to a cap, plus a held boost that
/// accelerates toward the boost speed and eases back down on release, so a tap is a small nudge.
/// </summary>
public sealed class ScrollSpeed
{
    private readonly float _start;
    private readonly float _rampPerSecond;
    private readonly float _max;
    private readonly float _boostSpeed;
    private readonly float _boostAcceleration;

    public ScrollSpeed(float start, float rampPerSecond, float max, float boostSpeed, float boostAcceleration)
    {
        _start = start;
        _rampPerSecond = rampPerSecond;
        _max = max;
        _boostSpeed = boostSpeed;
        _boostAcceleration = boostAcceleration;
        Current = start;
    }

    public float Elapsed { get; private set; }

    public float Current { get; private set; }

    public float BaseSpeed => System.Math.Min(_start + _rampPerSecond * Elapsed, _max);

    public float Update(float deltaSeconds, bool boostHeld)
    {
        Elapsed += deltaSeconds;
        float baseSpeed = BaseSpeed;
        float target = boostHeld ? System.Math.Max(_boostSpeed, baseSpeed) : baseSpeed;
        float step = _boostAcceleration * deltaSeconds;
        Current = Current < target ? System.Math.Min(Current + step, target) : System.Math.Max(Current - step, target);
        // The base ramp is never eased: speed below base snaps up to it.
        Current = System.Math.Max(Current, baseSpeed);
        return Current;
    }
}
