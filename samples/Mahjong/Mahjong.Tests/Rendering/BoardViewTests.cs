using System.Numerics;
using Mahjong.Rendering;
using Shouldly;

namespace Mahjong.Tests.Rendering;

public class BoardViewTests
{
    // A 600x400 board centered on (0, 25) in a 720x1280 view whose HUD covers 110 units at the top and 160 at the bottom.
    private static BoardView Create(float maxZoom = 3) =>
        new(new BoardRect(Left: -300, Bottom: -175, Right: 300, Top: 225), viewWidth: 720, viewHeight: 1280,
            topBand: 110, bottomBand: 160, maxZoom: maxZoom);

    [Fact]
    public void Fit_BoardNarrowerThanView_ZoomsToTheWidthAndCentersInThePlayArea()
    {
        var view = Create();

        view.Fit();

        // 720 / 600: the width limits; the play area (between the HUD bands) is centered on the board.
        view.Zoom.ShouldBe(1.2f, tolerance: 0.0001f);
        view.X.ShouldBe(0f, tolerance: 0.0001f);
        // Play-area center sits (160 - 110) / 2 / zoom above the camera center, on the board center (25).
        view.Y.ShouldBe(25 - 25 / 1.2f, tolerance: 0.0001f);
    }

    [Fact]
    public void ZoomAt_KeepsTheWorldPointUnderTheFocus()
    {
        var view = Create();
        view.Fit();
        // Y on the board center: the board is shorter than the play area here, so Y stays centered.
        var focus = new Vector2(100, 25);
        var screenBefore = (focus - new Vector2(view.X, view.Y)) * view.Zoom;

        view.ZoomAt(1.5f, focus);

        var screenAfter = (focus - new Vector2(view.X, view.Y)) * view.Zoom;
        screenAfter.X.ShouldBe(screenBefore.X, tolerance: 0.01f);
        screenAfter.Y.ShouldBe(screenBefore.Y, tolerance: 0.01f);
    }

    [Fact]
    public void ZoomAt_ClampsBetweenFitAndMax()
    {
        var view = Create(maxZoom: 2);
        view.Fit();

        view.ZoomAt(10, Vector2.Zero);
        view.Zoom.ShouldBe(2f);
        view.ZoomAt(0.01f, Vector2.Zero);
        view.Zoom.ShouldBe(1.2f, tolerance: 0.0001f);
    }

    [Fact]
    public void Pan_AtFit_StaysCentered()
    {
        var view = Create();
        view.Fit();
        float x = view.X, y = view.Y;

        view.Pan(500, -500);

        view.X.ShouldBe(x, tolerance: 0.0001f);
        view.Y.ShouldBe(y, tolerance: 0.0001f);
    }

    [Fact]
    public void Pan_ZoomedIn_StopsWithTheBoardEdgeAtTheViewEdge()
    {
        var view = Create(maxZoom: 3);
        view.Fit();
        view.ZoomAt(3, Vector2.Zero);

        view.Pan(-10000, 0);

        // The view's left edge (X - 720 / 2 / 3) reaches the board's left edge (-300).
        (view.X - 720 / 2f / 3).ShouldBe(-300f, tolerance: 0.001f);
    }

    [Fact]
    public void Show_CentersOnTheFocus_AtTheZoom()
    {
        var view = Create(maxZoom: 3);

        view.Show(2, new Vector2(50, 25));

        view.Zoom.ShouldBe(2f);
        view.X.ShouldBe(50f, tolerance: 0.001f);
    }

    [Fact]
    public void Show_PastTheLimits_ClampsZoomAndKeepsTheBoardInView()
    {
        var view = Create(maxZoom: 3);

        view.Show(10, new Vector2(-1000, 25));

        view.Zoom.ShouldBe(3f);
        (view.X - 720 / 2f / 3).ShouldBe(-300f, tolerance: 0.001f);
    }

    [Fact]
    public void Constructor_MaxBelowFit_CannotZoomIn()
    {
        var view = Create(maxZoom: 0.5f);
        view.Fit();

        view.ZoomAt(2, Vector2.Zero);

        view.Zoom.ShouldBe(1.2f, tolerance: 0.0001f);
    }
}
