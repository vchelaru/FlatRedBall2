using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class PixelFontTests
{
    [Fact]
    public void Exact_SmallerThanDesign_RastersAtTheDrawnPixelSize()
    {
        int size = 33;
        float pixelScale = 0.625f;

        var (fontSize, fontScale) = PixelFont.Exact(size, pixelScale);

        // 33 world units at 0.625 px/unit is 20.6 px: raster at 21 and draw it 1:1 (fontSize * fontScale * zoom).
        fontSize.ShouldBe(21);
        (fontSize * fontScale * pixelScale).ShouldBe(21f, tolerance: 0.0001f);
    }

    [Fact]
    public void Exact_LargerThanDesign_RastersAtTheDrawnPixelSize()
    {
        var (fontSize, fontScale) = PixelFont.Exact(size: 33, pixelScale: 1.25f);

        fontSize.ShouldBe(41);
        (fontSize * fontScale * 1.25f).ShouldBe(41f, tolerance: 0.0001f);
    }
}
