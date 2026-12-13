using Gum.GueDeriving;
using Gum.Wireframe;
using IGB4.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary;
using RenderingLibrary.Graphics;
using Color = Microsoft.Xna.Framework.Color;

namespace IGB4.Visuals;

/// <summary>
/// The authored <see cref="BallGum"/> look, rendered into a texture: one cell per color, then a white
/// disc for the glint. Balls draw as plain sprites into these cells, so popping and spawning a ball
/// builds no Gum objects.
/// </summary>
/// <remarks>
/// <para>One colored cell per color, not one gray ball tinted per color: a tint multiplies every
/// pixel, so the white highlight and the dark outline would take on the ball color too.</para>
/// <para>The balls are rendered at their on-screen pixel size and re-rendered when that changes
/// (<see cref="EnsureScale"/>). A single large render scaled down by the GPU looks soft at the
/// default window size, and much worse on a phone without mipmaps.</para>
/// </remarks>
public sealed class BallAtlas : IDisposable
{
    // Balls stay sharp up to 120 px across, 3.2x the 37 unit ball at the 540x900 design size.
    private const int MaxBallPixels = 120;
    private const int PadPixels = 4;

    private readonly GraphicsDevice _device;
    private readonly RenderTarget2D _texture;
    private readonly GraphicalUiElement[] _visuals;
    private readonly float _ballDiameter;
    private float _renderedPixelsPerUnit;

    public BallAtlasLayout Layout { get; }
    public int GlintCell { get; }
    public Texture2D Texture => _texture;

    /// <param name="ballDiameter">
    /// The ball size in world units (Gum units at zoom 1), so fixed-size details such as the outline
    /// width keep the proportions they have in the authored component.
    /// </param>
    public BallAtlas(GraphicsDevice device, int colorCount, float ballDiameter)
    {
        _device = device;
        _ballDiameter = ballDiameter;
        GlintCell = colorCount;
        Layout = new BallAtlasLayout(colorCount + 1, MaxBallPixels, PadPixels);
        _texture = new RenderTarget2D(device, Layout.AtlasWidth, Layout.AtlasHeight, mipMap: false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

        _visuals = new GraphicalUiElement[colorCount + 1];
        for (int i = 0; i < colorCount; i++)
        {
            var ball = new BallGum { BallColorCategoryState = (BallGum.BallColorCategory)i };
            ball.Visual.Width = ballDiameter;
            ball.Visual.Height = ballDiameter;
            _visuals[i] = ball.Visual;
        }
        _visuals[colorCount] = new CircleRuntime
        {
            Width = ballDiameter,
            Height = ballDiameter,
            XOrigin = HorizontalAlignment.Center,
            YOrigin = VerticalAlignment.Center,
            IsFilled = true,
            FillColor = Color.White,
            StrokeWidth = 0,
        };
    }

    public Rectangle ColorCell(int colorIndex) => Layout.Cell(colorIndex);

    /// <summary>
    /// Re-renders the cells when <paramref name="pixelsPerUnit"/> (screen pixels per world unit)
    /// differs from the last render. Returns true when it did, after which every sprite must re-read
    /// its cell and size. Call outside any draw: it switches the render target.
    /// </summary>
    public bool EnsureScale(float pixelsPerUnit)
    {
        if (MathF.Abs(pixelsPerUnit - _renderedPixelsPerUnit) < 0.001f) return false;
        _renderedPixelsPerUnit = pixelsPerUnit;
        Layout.SetBallPixels(_ballDiameter * pixelsPerUnit);
        Render();
        return true;
    }

    private void Render()
    {
        var camera = SystemManagers.Default.Renderer.Camera;
        float oldZoom = camera.Zoom, oldX = camera.X, oldY = camera.Y;
        // Gum units to atlas pixels, so a ballDiameter-wide visual fills BallPixels.
        float zoom = Layout.BallPixels / _ballDiameter;
        camera.Zoom = zoom;
        camera.X = 0f;
        camera.Y = 0f;

        var previousTargets = _device.GetRenderTargets();
        _device.SetRenderTarget(_texture);
        _device.Clear(Color.Transparent);
        var batch = new GumBatch();
        batch.Begin();
        for (int i = 0; i < _visuals.Length; i++)
        {
            var cell = Layout.Cell(i);
            // The visuals' origin is their center; place it at the cell center, in Gum units.
            _visuals[i].X = (cell.X + cell.Width / 2f) / zoom;
            _visuals[i].Y = (cell.Y + cell.Height / 2f) / zoom;
            batch.Draw(_visuals[i]);
        }
        batch.End();
        _device.SetRenderTargets(previousTargets);

        camera.Zoom = oldZoom;
        camera.X = oldX;
        camera.Y = oldY;
    }

    public void Dispose() => _texture.Dispose();
}
