using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class TileFacesBoundsTests
{
    // Every face's art stays this far inside the face's rounded outline, and this far from the index's box, as
    // fractions of the face width.
    private const float InnerMargin = 0.06f, IndexGap = 0.02f;
    // How far the art's center may sit from the face's, as a fraction of the face width.
    private const float CenterTolerance = 0.02f;

    // The shipped levels' tile widths (Turtle 44, Crab and Spider 47, Ziggurat and Fortress 55); the face is the
    // tile (height 1.12 x width) minus the 0.12 x width layer lift each way.
    public static TheoryData<int, float> KindsAndSizes()
    {
        var data = new TheoryData<int, float>();
        foreach (float tileWidth in (float[])[44, 47, 55])
            for (int kind = 0; kind < TileKinds.Count; kind++) data.Add(kind, tileWidth);
        return data;
    }

    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void Shapes_EveryKind_StayInsideTheRoundedFaceMargin(int kind, float tileWidth)
    {
        var (w, h, radius) = Face(tileWidth);

        var outside = Points(TileFaces.Shapes(kind, w, h, radius), w)
            .Where(p => !FaceShapeGeometry.InsideRoundedRect(p.X, p.Y, w, h, radius, InnerMargin * w))
            .Select(p => $"({p.X:F1}, {p.Y:F1})")
            .ToList();

        outside.ShouldBeEmpty($"kind {kind} on a {w:F0}x{h:F0} face");
    }

    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void Shapes_EveryKind_ArtStaysClearOfTheIndex(int kind, float tileWidth)
    {
        var (w, h, radius) = Face(tileWidth);
        var shapes = TileFaces.Shapes(kind, w, h, radius);
        var (left, top, right, bottom) = FaceShapeGeometry.Bounds(Points(shapes.Where(s => s.IsIndex), w));
        float gap = IndexGap * w;

        var overlapping = Points(shapes.Where(s => !s.IsIndex), w)
            .Where(p => p.X > left - gap && p.X < right + gap && p.Y > top - gap && p.Y < bottom + gap)
            .Select(p => $"({p.X:F1}, {p.Y:F1})")
            .ToList();

        overlapping.ShouldBeEmpty($"kind {kind} on a {w:F0}x{h:F0} face, index box ({left:F1}, {top:F1})-({right:F1}, {bottom:F1})");
    }

    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void Shapes_EveryKind_ArtIsCenteredOnTheFace(int kind, float tileWidth)
    {
        var (w, h, radius) = Face(tileWidth);

        var (left, top, right, bottom) = FaceShapeGeometry.Bounds(Points(TileFaces.Shapes(kind, w, h, radius).Where(s => !s.IsIndex), w));

        ((left + right) / 2).ShouldBe(w / 2, CenterTolerance * w, $"kind {kind} horizontal center");
        ((top + bottom) / 2).ShouldBe(h / 2, CenterTolerance * w, $"kind {kind} vertical center");
    }

    [Fact]
    public void Points_BarCrossingABox_LeavesPointsInsideTheBox()
    {
        // A long thin bar whose corners are all far outside a small box at its middle.
        var bar = new FaceCanvas();
        ShapeArt.Bar(bar, 0, 50, 100, 50, 2, default);

        FaceShapeGeometry.Points(bar.Shapes, 1).ShouldContain(p => p.X > 45 && p.X < 55 && p.Y > 45 && p.Y < 55);
    }

    // The face of a tile this wide, and its corner radius: TileGum's 11 at its authored width of 98, scaled.
    private static (float W, float H, float Radius) Face(float tileWidth) =>
        (tileWidth * 0.88f, tileWidth * 1.12f - tileWidth * 0.12f, 11 * tileWidth / 98);

    private static IEnumerable<(float X, float Y)> Points(IEnumerable<FaceShape> shapes, float w) =>
        FaceShapeGeometry.Points(shapes, w * 0.01f);
}
