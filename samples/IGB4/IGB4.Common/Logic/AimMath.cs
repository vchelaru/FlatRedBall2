using System.Numerics;

namespace IGB4.Logic;

/// <summary>Aim angles are radians, 0 = right, π/2 = straight up.</summary>
public static class AimMath
{
    /// <summary>Clamps to [clamp, π − clamp], so the aim stays <paramref name="clampRadians"/> short of horizontal.</summary>
    public static float ClampAngle(float angle, float clampRadians) =>
        System.Math.Clamp(angle, clampRadians, MathF.PI - clampRadians);

    /// <summary>The clamped angle pointing from <paramref name="from"/> toward <paramref name="target"/>; a target below aims at the nearer side limit.</summary>
    public static float AngleToward(Vector2 from, Vector2 target, float clampRadians)
    {
        var delta = target - from;
        if (delta == Vector2.Zero) return MathF.PI / 2f;
        float angle = MathF.Atan2(delta.Y, delta.X);
        if (angle < 0f) angle = angle < -MathF.PI / 2f ? MathF.PI : 0f;
        return ClampAngle(angle, clampRadians);
    }

    public static Vector2 Direction(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    /// <summary>
    /// Bounces a ball center off the side walls: <paramref name="minX"/> and <paramref name="maxX"/> are
    /// the limits for the center (wall minus ball radius).
    /// </summary>
    public static void ReflectOffWalls(ref Vector2 position, ref Vector2 velocity, float minX, float maxX)
    {
        if (position.X < minX)
        {
            position.X = minX + (minX - position.X);
            velocity.X = MathF.Abs(velocity.X);
        }
        else if (position.X > maxX)
        {
            position.X = maxX - (position.X - maxX);
            velocity.X = -MathF.Abs(velocity.X);
        }
    }

    /// <summary>
    /// Points every <paramref name="spacing"/> along the path a shot would take, bouncing off the
    /// walls, up to <paramref name="length"/>. Returns nothing for a length of 0.
    /// </summary>
    public static List<Vector2> GuidePoints(Vector2 start, float angle, float length, float spacing, float minX, float maxX)
    {
        var points = new List<Vector2>();
        if (length <= 0f || spacing <= 0f) return points;

        var position = start;
        var velocity = Direction(angle) * spacing;
        for (float travelled = spacing; travelled <= length; travelled += spacing)
        {
            position += velocity;
            ReflectOffWalls(ref position, ref velocity, minX, maxX);
            points.Add(position);
        }
        return points;
    }
}
