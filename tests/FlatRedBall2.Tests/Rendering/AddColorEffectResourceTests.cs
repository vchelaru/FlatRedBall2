using System.IO;
using System.Reflection;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Rendering;

// The precompiled AddColor shader is loaded with new Effect(device, bytes), which MonoGame accepts
// only as an MGFX container of the version it reads (10). Constructing the Effect needs a
// GraphicsDevice, so this pins the embedded bytes.
public class AddColorEffectResourceTests
{
    private const string ResourceName = "FlatRedBall2.Rendering.Shaders.AddColor.mgfx";

    [Fact]
    public void AddColorResource_IsMgfxVersion10()
    {
        using var stream = typeof(FlatRedBallService).Assembly.GetManifestResourceStream(ResourceName);
        stream.ShouldNotBeNull("The AddColor shader must be embedded as an .mgfx resource named " + ResourceName);

        var header = new byte[5];
        stream.ReadExactly(header);

        System.Text.Encoding.ASCII.GetString(header, 0, 4).ShouldBe("MGFX");
        header[4].ShouldBe((byte)10);
    }
}
