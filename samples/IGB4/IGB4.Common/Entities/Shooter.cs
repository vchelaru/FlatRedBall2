using System.Numerics;
using FlatRedBall2;
using FlatRedBall2.Input;
using FlatRedBall2.Math;
using IGB4.Components;
using IGB4.Logic;
using Microsoft.Xna.Framework.Input;

namespace IGB4.Entities;

/// <summary>
/// The visual for one shooter, plus the device reader that turns mouse, keyboard and gamepads into
/// a <see cref="ShooterCommand"/>. Game rules never read devices; they only see the commands.
/// </summary>
public class Shooter : Entity
{
    private I2DInput _turn = null!;
    private IPressableInput _fire = null!;
    private Vector2 _lastCursorScreenPosition;
    private float _aimAngle = MathF.PI / 2f;
    private bool _firePressed;
    private bool _isTouchDevice;

    internal ShooterGum Visual { get; private set; } = null!;

    public GameTuning Tuning { get; set; } = new();

    public override void CustomInitialize()
    {
        Visual = new ShooterGum();
        Add(Visual);
        Visual.Visual.Width = Tuning.ShooterRadius * 2f;
        Visual.Visual.Height = Tuning.ShooterRadius * 2f;

        // Single player: every device drives this shooter. Multiplayer will give each shooter its own set.
        var keyboard = Engine.Input.Keyboard;
        _turn = new KeyboardInput2D(keyboard, Keys.Left, Keys.Right, Keys.Up, Keys.Down)
            .Or(new KeyboardInput2D(keyboard, Keys.A, Keys.D, Keys.W, Keys.S));
        _fire = new KeyboardPressableInput(keyboard, Keys.Space);
        for (int i = 0; i < 4; i++)
        {
            var pad = Engine.Input.GetGamepad(i);
            _turn = _turn
                .Or(new GamepadInput2D(pad, GamepadAxis.LeftStickX, GamepadAxis.LeftStickY))
                .Or(new GamepadDPadInput2D(pad));
            _fire = _fire.Or(new GamepadPressableInput(pad, Buttons.A));
        }
        _lastCursorScreenPosition = Engine.Input.Cursor.ScreenPosition;
        _isTouchDevice = HasTouchPanel();
    }

    // The engine's cursor reports a touch through the same Primary* members as the mouse and has
    // no way to say which one it is, so a device with a touch panel is treated as touch-driven.
    // On a touchscreen laptop that also makes the mouse fire on release.
    private static bool HasTouchPanel()
    {
        try
        {
            return Microsoft.Xna.Framework.Input.Touch.TouchPanel.GetCapabilities().IsConnected;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or NotImplementedException)
        {
            return false;
        }
    }

    public override void CustomActivity(FrameTime time)
    {
        var cursor = Engine.Input.Cursor;
        float clamp = Tuning.AimClampDegrees * MathF.PI / 180f;

        var pointer = new PointerFrame(
            IsTouch: _isTouchDevice,
            Down: cursor.PrimaryDown,
            Pressed: cursor.PrimaryPressed,
            Released: cursor.PrimaryClick,
            Moved: cursor.ScreenPosition != _lastCursorScreenPosition && cursor.IsInWindow,
            WorldPosition: cursor.WorldPosition);
        _lastCursorScreenPosition = cursor.ScreenPosition;
        var intent = PointerAim.Map(pointer, new Vector2(X, Y), clamp);
        if (intent.AimAngle is float pointerAim) _aimAngle = pointerAim;

        // Positive X turns right, which lowers the angle.
        float turnRate = Tuning.AimTurnDegreesPerSecond * MathF.PI / 180f;
        _aimAngle = AimMath.ClampAngle(_aimAngle - _turn.X * turnRate * time.DeltaSeconds, clamp);

        // Latched until taken, so a press on a frame with no simulation step is not lost.
        _firePressed |= _fire.WasJustPressed || intent.Fire;
    }

    /// <summary>The command for the next simulation step. Consumes a pending fire press.</summary>
    public ShooterCommand TakeCommand()
    {
        var command = new ShooterCommand(_aimAngle, _firePressed, IsSpeedUpHeld());
        _firePressed = false;
        return command;
    }

    /// <summary>Points the visual's pointer along the aim. The pointer is authored pointing up.</summary>
    public void ShowAim(float aimAngle) => Rotation = Angle.FromRadians(aimAngle - MathF.PI / 2f);

    private bool IsSpeedUpHeld()
    {
        var keyboard = Engine.Input.Keyboard;
        if (Engine.Input.Cursor.SecondaryDown || keyboard.IsKeyDown(Keys.Down) || keyboard.IsKeyDown(Keys.S))
            return true;
        for (int i = 0; i < 4; i++)
        {
            if (Engine.Input.GetGamepad(i).GetAxis(GamepadAxis.RightTrigger) > 0.2f) return true;
        }
        return false;
    }
}
