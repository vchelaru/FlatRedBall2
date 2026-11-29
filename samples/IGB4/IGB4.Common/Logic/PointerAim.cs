using System.Numerics;

namespace IGB4.Logic;

/// <summary>One frame of the pointer (mouse or first touch), in world space.</summary>
/// <param name="IsTouch">The pointer is a finger, not a mouse.</param>
/// <param name="Moved">The pointer position changed since last frame.</param>
public readonly record struct PointerFrame(bool IsTouch, bool Down, bool Pressed, bool Released, bool Moved, Vector2 WorldPosition);

/// <summary>What the pointer asks of the shooter this frame.</summary>
/// <param name="AimAngle">New aim, or null to leave the aim alone.</param>
public readonly record struct PointerIntent(float? AimAngle, bool Fire);

/// <summary>
/// Maps pointer input to aim and fire. Mouse: aim follows the pointer, fire on press. Touch: a held
/// finger aims toward itself and lifting it fires, so the player can drag to aim before shooting.
/// </summary>
public static class PointerAim
{
    public static PointerIntent Map(PointerFrame pointer, Vector2 shooterPosition, float clampRadians)
    {
        float Aim() => AimMath.AngleToward(shooterPosition, pointer.WorldPosition, clampRadians);

        if (pointer.IsTouch)
        {
            bool aiming = pointer.Down || pointer.Released;
            return new PointerIntent(aiming ? Aim() : null, Fire: pointer.Released);
        }

        return new PointerIntent(pointer.Moved ? Aim() : null, Fire: pointer.Pressed);
    }

    /// <summary>
    /// Relative mouse aim: moving right turns right. <paramref name="deltaX"/> is this frame's
    /// mouse movement in screen pixels.
    /// </summary>
    public static float TurnByMouse(float aimAngle, float deltaX, float radiansPerPixel, float clampRadians) =>
        AimMath.ClampAngle(aimAngle - deltaX * radiansPerPixel, clampRadians);
}
