using System.Numerics;
using IGB4.Logic;
using Shouldly;

namespace IGB4.Tests.Logic;

public class PointerAimTests
{
    private static readonly Vector2 Shooter = Vector2.Zero;
    private const float Clamp = 10f * MathF.PI / 180f;

    [Fact]
    public void Map_TouchPressedAndHeld_AimsWithoutFiring()
    {
        var pressed = new PointerFrame(IsTouch: true, Down: true, Pressed: true, Released: false, Moved: true, WorldPosition: new Vector2(0f, 100f));

        var intent = PointerAim.Map(pressed, Shooter, Clamp);

        intent.Fire.ShouldBeFalse();
        intent.AimAngle.ShouldNotBeNull();
        intent.AimAngle.Value.ShouldBe(MathF.PI / 2f, tolerance: 0.0001f);
    }

    [Fact]
    public void Map_TouchReleased_FiresTowardReleasePoint()
    {
        // Up-right at 45 degrees.
        var released = new PointerFrame(IsTouch: true, Down: false, Pressed: false, Released: true, Moved: false, WorldPosition: new Vector2(100f, 100f));

        var intent = PointerAim.Map(released, Shooter, Clamp);

        intent.Fire.ShouldBeTrue();
        intent.AimAngle!.Value.ShouldBe(MathF.PI / 4f, tolerance: 0.0001f);
    }

    [Fact]
    public void Map_MousePressed_FiresOnPress()
    {
        var pressed = new PointerFrame(IsTouch: false, Down: true, Pressed: true, Released: false, Moved: false, WorldPosition: new Vector2(0f, 100f));

        PointerAim.Map(pressed, Shooter, Clamp).Fire.ShouldBeTrue();
    }

    [Fact]
    public void Map_TouchThenMouseOnSameDevice_EachUsesItsOwnFireEdge()
    {
        // A touchscreen laptop: the device is decided per press, not once per machine.
        var touchPress = new PointerFrame(IsTouch: true, Down: true, Pressed: true, Released: false, Moved: true, WorldPosition: new Vector2(0f, 100f));
        var touchLift = touchPress with { Down = false, Pressed = false, Released = true };
        var mousePress = touchPress with { IsTouch = false };

        PointerAim.Map(touchPress, Shooter, Clamp).Fire.ShouldBeFalse();
        PointerAim.Map(touchLift, Shooter, Clamp).Fire.ShouldBeTrue();
        PointerAim.Map(mousePress, Shooter, Clamp).Fire.ShouldBeTrue();
    }

    [Fact]
    public void Map_MouseReleased_DoesNotFire()
    {
        var released = new PointerFrame(IsTouch: false, Down: false, Pressed: false, Released: true, Moved: false, WorldPosition: new Vector2(0f, 100f));

        PointerAim.Map(released, Shooter, Clamp).Fire.ShouldBeFalse();
    }

    [Fact]
    public void TurnByMouse_MovedRight_TurnsRightAndStaysClamped()
    {
        float radiansPerPixel = 0.01f;

        PointerAim.TurnByMouse(MathF.PI / 2f, 10f, radiansPerPixel, Clamp).ShouldBe(MathF.PI / 2f - 0.1f, tolerance: 0.0001f);
        PointerAim.TurnByMouse(MathF.PI / 2f, 10000f, radiansPerPixel, Clamp).ShouldBe(Clamp, tolerance: 0.0001f);
    }
}
