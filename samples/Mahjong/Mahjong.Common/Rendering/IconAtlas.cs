using Gum.DataTypes;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary;
using RenderingLibrary.Graphics;

namespace Mahjong.Rendering;

/// <summary>
/// The HUD icon SVGs rendered once, side by side, into one texture at the size they are drawn on screen.
/// A live <see cref="SvgRuntime"/> re-draws its paths every frame (~4 ms for five icons on web) and stalls the
/// first frame for over a second. Kept across screen restarts; rebuilt when the sizes or the pixel scale change.
/// </summary>
internal sealed class IconAtlas
{
    // Room for antialiasing at the cell edges, in texture pixels.
    private const int Pad = 2;

    private static IconAtlas? _cached;

    private readonly string _key;
    private readonly Dictionary<HudIcon, Rectangle> _cells = new();

    public RenderTarget2D Texture { get; }

    /// <summary>Texture pixels per Gum unit.</summary>
    public float Scale { get; }

    private IconAtlas(GraphicsDevice device, (HudIcon Icon, float Size)[] icons, float scale, string key)
    {
        _key = key;
        Scale = scale;
        int x = 0, height = 0;
        foreach (var (icon, size) in icons)
        {
            if (_cells.ContainsKey(icon)) continue;
            int pixels = (int)MathF.Ceiling(size * scale);
            _cells[icon] = new Rectangle(x + Pad, Pad, pixels, pixels);
            x += pixels + 2 * Pad;
            height = Math.Max(height, pixels + 2 * Pad);
        }
        Texture = new RenderTarget2D(device, x, height, mipMap: false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        Bake(device);
    }

    /// <param name="icons">Each icon with its drawn width and height in Gum units.</param>
    /// <param name="scale">Screen pixels per Gum unit (the camera's pixels per unit).</param>
    public static IconAtlas GetOrCreate(GraphicsDevice device, (HudIcon Icon, float Size)[] icons, float scale)
    {
        var key = string.Join(";", icons.Select(i => $"{i.Icon}:{i.Size}")) + "@" + scale;
        if (_cached != null && _cached._key == key && !_cached.Texture.IsContentLost)
            return _cached;
        _cached?.Texture.Dispose();
        _cached = new IconAtlas(device, icons, scale, key);
        return _cached;
    }

    public static void Invalidate()
    {
        _cached?.Texture.Dispose();
        _cached = null;
    }

    /// <summary>The icon's square in texture pixels.</summary>
    public Rectangle GetCell(HudIcon icon) => _cells[icon];

    private void Bake(GraphicsDevice device)
    {
        var camera = SystemManagers.Default.Renderer.Camera;
        var (oldX, oldY, oldZoom) = (camera.X, camera.Y, camera.Zoom);
        var batch = new GumBatch();
        device.SetRenderTarget(Texture);
        device.Clear(Color.Transparent);
        camera.X = 0;
        camera.Y = 0;
        camera.Zoom = Scale;
        try
        {
            foreach (var (icon, cell) in _cells)
            {
                var svg = new SvgRuntime
                {
                    SourceFile = Icons.SourceFile(icon),
                    // The whole-pixel cell size, so the icon matches the sprite that shows it.
                    Width = cell.Width / Scale,
                    // SvgRuntime defaults HeightUnits to MaintainFileAspectRatio, where Height is a percentage.
                    HeightUnits = DimensionUnitType.Absolute,
                    Height = cell.Height / Scale,
                    X = cell.X / Scale,
                    Y = cell.Y / Scale,
                };
                batch.Begin();
                batch.Draw(svg);
                batch.End();
            }
        }
        finally
        {
            device.SetRenderTarget(null);
            (camera.X, camera.Y, camera.Zoom) = (oldX, oldY, oldZoom);
        }
    }
}
