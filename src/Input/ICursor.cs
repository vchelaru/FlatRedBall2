using System.Numerics;
using FlatRedBall2.Collision;
using FlatRedBall2.Rendering;

namespace FlatRedBall2.Input;

/// <summary>
/// Per-frame mouse/touch state. Accessible via <c>Engine.Input.Cursor</c>.
/// <see cref="WorldPosition"/> is in Y+ up world space and matches entity coordinates directly.
/// </summary>
public interface ICursor
{
    /// <summary>
    /// Cursor position in world space (Y+ up). Coordinates match entity X/Y directly — use this
    /// for click-to-move, entity targeting, and world-space hit detection.
    /// In split-screen, this auto-picks whichever camera's viewport currently contains the cursor
    /// (sticky in letterbox gaps). Use <see cref="GetWorldPosition(Camera)"/> to force projection
    /// through a specific camera.
    /// </summary>
    Vector2 WorldPosition { get; }

    /// <summary>
    /// Projects <see cref="ScreenPosition"/> through <paramref name="camera"/>, regardless of
    /// which viewport the cursor is currently in. Useful for HUD-style picking where a click
    /// should always resolve through one player's view.
    /// </summary>
    Vector2 GetWorldPosition(Camera camera);

    /// <summary>
    /// Cursor position in screen pixels, top-left origin. Use for HUD hit-testing.
    /// On desktop the mouse keeps reporting while it is outside the game window, so this can be
    /// negative or beyond the window size (check <see cref="IsInWindow"/>).
    /// </summary>
    Vector2 ScreenPosition { get; }

    /// <summary>
    /// How far the mouse moved this frame, in screen pixels (Y+ down). In relative mode this is
    /// the raw movement even though the mouse is held at the window center; otherwise it is the
    /// change in <see cref="ScreenPosition"/>. Zero on the frame relative mode engages.
    /// </summary>
    Vector2 ScreenPositionDelta { get; }

    /// <summary>
    /// Requests relative mouse mode: the system mouse is hidden and held at the window center,
    /// and movement is read from <see cref="ScreenPositionDelta"/>. Use it for aiming or camera
    /// control that should not stop at the window edge. The mode lets go of the mouse while the
    /// window is unfocused and takes it back on refocus. Turn it off when menus need a pointer.
    /// Only desktop supports it; see <see cref="IsRelativeModeActive"/>.
    /// </summary>
    bool IsRelativeMode { get; set; }

    /// <summary>
    /// True on frames where <see cref="IsRelativeMode"/> is in effect: requested, the window is
    /// focused, and the platform can hold the mouse (desktop). When false, read the mouse
    /// through <see cref="ScreenPosition"/> as usual.
    /// </summary>
    bool IsRelativeModeActive { get; }

    /// <summary>
    /// True when the cursor's screen position falls inside any registered camera viewport.
    /// False when the cursor is outside the game window's client area (e.g. on the title bar,
    /// off-screen, or before any cameras are registered).
    /// </summary>
    bool IsInWindow { get; }

    /// <summary>
    /// Mouse wheel change since the previous frame. Positive is scrolling up/away from the user,
    /// negative is down. One wheel notch is typically 120, but high-resolution wheels and trackpads
    /// report smaller steps, so use the sign (or scale by <c>/ 120f</c>) rather than expecting
    /// exact multiples of 120. Zero on the first frame.
    /// </summary>
    int ScrollWheelDelta { get; }

    /// <summary>
    /// How much a trackpad pinch zoomed since the previous frame, as a scale factor: above 1 when the
    /// fingers spread, below 1 when they close, 1 with no pinch. Multiply a zoom by it each frame.
    /// Web only (browsers report pinches to the page); always 1 on desktop. A pinch never shows up in
    /// <see cref="ScrollWheelDelta"/>. Touchscreen pinches are not included; read those from
    /// <c>TouchPanel</c>.
    /// </summary>
    float TrackpadPinchScale { get; }

    /// <summary>
    /// Which device last drove the cursor, so a game can treat mouse and touch differently per
    /// press, for example firing on <see cref="PrimaryPressed"/> for a mouse but on
    /// <see cref="PrimaryClick"/> for a touch. Becomes <c>TouchScreen</c> when a touch starts and
    /// stays so through the release frame, until the mouse moves on a frame with no touch held.
    /// </summary>
    /// <remarks>
    /// Reports <c>Mouse</c> before any input arrives, even on a touch-only device, so read it on
    /// or after the press rather than at startup. Unlike <c>TouchPanel.GetCapabilities()</c> this
    /// is per input, so it is correct on touchscreen laptops. Same enum Gum's cursor uses.
    /// </remarks>
    Gum.Wireframe.InputDevice LastInputDevice { get; }

    /// <summary>True every frame the primary button (left mouse / first touch) is held down.</summary>
    bool PrimaryDown { get; }

    /// <summary>True only on the first frame the primary button transitions from up to down.</summary>
    bool PrimaryPressed { get; }

    /// <summary>True only on the first frame the primary button transitions from down to up (the "click" — fires on release).</summary>
    bool PrimaryClick { get; }

    /// <summary>
    /// True on the frame of a press transition that occurred within <see cref="DoubleClickThreshold"/>
    /// seconds of the previous press transition. Press-edge double — fires immediately on the
    /// second press, not on its release.
    /// </summary>
    bool PrimaryDoublePressed { get; }

    /// <summary>
    /// True on the frame of a release transition that occurred within <see cref="DoubleClickThreshold"/>
    /// seconds of the previous release transition. Release-edge double — fires when the user
    /// finishes the second click, matching the standard "double-click" gesture.
    /// </summary>
    bool PrimaryDoubleClick { get; }

    /// <summary>
    /// True every frame the secondary button (right mouse) is held down. Touch input does not
    /// activate this — touch devices have no equivalent of a right-click, so secondary input
    /// must come from a real mouse.
    /// </summary>
    bool SecondaryDown { get; }

    /// <summary>True only on the first frame the secondary button (right mouse) transitions from up to down.</summary>
    bool SecondaryPressed { get; }

    /// <summary>True only on the first frame the secondary button transitions from down to up.</summary>
    bool SecondaryClick { get; }

    /// <summary>
    /// True on the frame of a secondary press transition that occurred within <see cref="DoubleClickThreshold"/>
    /// seconds of the previous secondary press transition.
    /// </summary>
    bool SecondaryDoublePressed { get; }

    /// <summary>
    /// True on the frame of a secondary release transition that occurred within <see cref="DoubleClickThreshold"/>
    /// seconds of the previous secondary release transition.
    /// </summary>
    bool SecondaryDoubleClick { get; }

    /// <summary>
    /// Maximum gap between two press (or two release) transitions for them to register as a
    /// double-press / double-click. Default 250 ms, matching the historical FlatRedBall convention.
    /// Measured against wall-clock time (<see cref="TimeManager.UnscaledTimeSinceStart"/>), so game
    /// pause / time-scaling do not affect detection.
    /// </summary>
    System.TimeSpan DoubleClickThreshold { get; set; }

    /// <summary>
    /// Returns whether <see cref="WorldPosition"/> lies inside <paramref name="shape"/>.
    /// Convenience wrapper for click-to-target hit-testing.
    /// </summary>
    bool IsOver(ICollidable shape) => shape.Contains(WorldPosition);

    /// <summary>
    /// Returns whether <see cref="WorldPosition"/> lies inside any of <paramref name="entity"/>'s
    /// default-collision shapes. Sub-entity shapes are included recursively.
    /// </summary>
    bool IsOver(Entity entity);

    /// <summary>
    /// Like <see cref="IsOver(ICollidable)"/> but projects through <paramref name="camera"/>
    /// rather than the auto-picked active camera.
    /// </summary>
    bool IsOver(ICollidable shape, Camera camera) => shape.Contains(GetWorldPosition(camera));

    /// <summary>
    /// Like <see cref="IsOver(Entity)"/> but projects through <paramref name="camera"/>
    /// rather than the auto-picked active camera.
    /// </summary>
    bool IsOver(Entity entity, Camera camera);
}
