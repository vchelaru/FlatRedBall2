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

    internal ShooterGum Visual { get; private set; } = null!;

    public GameTuning Tuning { get; set; } = new();

    /// <summary>True while the pointer is over an on-screen button; such presses neither aim nor fire.</summary>
    public Func<bool>? IsPointerOverUi { get; set; }

    private readonly UiPointerGate _uiGate = new();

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
    }

    public override void CustomActivity(FrameTime time)
    {
        var cursor = Engine.Input.Cursor;
        float clamp = Tuning.AimClampDegrees * MathF.PI / 180f;

        // Relative mode (desktop, during play): the mouse is held in the window and its movement turns
        // the aim. Otherwise the aim points at the mouse, even while it is outside the window.
        bool relative = cursor.IsRelativeModeActive;
        var pointer = new PointerFrame(
            // Per press, so a touchscreen laptop's mouse still fires on press.
            IsTouch: cursor.LastInputDevice == Gum.Wireframe.InputDevice.TouchScreen,
            Down: cursor.PrimaryDown,
            Pressed: cursor.PrimaryPressed,
            Released: cursor.PrimaryClick,
            Moved: !relative && cursor.ScreenPosition != _lastCursorScreenPosition,
            WorldPosition: cursor.WorldPosition);
        _lastCursorScreenPosition = cursor.ScreenPosition;
        var intent = PointerAim.Map(pointer, new Vector2(X, Y), clamp);
        if (_uiGate.IsBlocked(pointer.Pressed, pointer.Released, IsPointerOverUi?.Invoke() ?? false))
            intent = default;
        if (intent.AimAngle is float pointerAim) _aimAngle = pointerAim;
        if (relative)
        {
            float radiansPerPixel = Tuning.MouseAimDegreesPerPixel * MathF.PI / 180f;
            _aimAngle = PointerAim.TurnByMouse(_aimAngle, cursor.ScreenPositionDelta.X, radiansPerPixel, clamp);
        }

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
