using IGB4.Visuals;
using Shouldly;

namespace IGB4.Tests.Visuals;

public class PixelSnapTests
{
    [Fact]
    public void LeftEdgeOffset_FractionalCenter_PutsLeftEdgeOnAWholePixel()
    {
        float halfWidthPixels = 22.62f;

        for (float center = 50f; center < 52f; center += 0.13f)
        {
            float offset = PixelSnap.LeftEdgeOffset(center, halfWidthPixels);
            float edge = center + offset - halfWidthPixels;
            MathF.Abs(edge - MathF.Round(edge)).ShouldBeLessThan(0.001f);
            MathF.Abs(offset).ShouldBeLessThanOrEqualTo(0.5f);
        }
    }
}
