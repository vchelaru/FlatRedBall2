using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Mahjong.Rendering;

/// <summary>
/// One small white texture for the match burst, generated in code: a soft round glow in the left cell and a
/// four-point star in the right. White, so sprites tint it; premultiplied, like everything SpriteBatch draws.
/// </summary>
internal static class SparkleTexture
{
    public const int CellSize = 64;
    public static readonly Rectangle GlowCell = new(0, 0, CellSize, CellSize);
    public static readonly Rectangle StarCell = new(CellSize, 0, CellSize, CellSize);

    private static Texture2D? _cached;

    public static Texture2D Get(GraphicsDevice device)
    {
        if (_cached != null && !_cached.IsDisposed && _cached.GraphicsDevice == device) return _cached;
        var data = new Color[CellSize * 2 * CellSize];
        for (int y = 0; y < CellSize; y++)
            for (int x = 0; x < CellSize; x++)
            {
                // -1..1 from the cell center.
                float dx = (x + 0.5f) / CellSize * 2 - 1, dy = (y + 0.5f) / CellSize * 2 - 1;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                float glow = Smooth(1 - r);
                glow *= glow;
                // Thin rays along both axes, fading toward the tips, plus a bright core.
                float rays = MathF.Max(Ray(dx, dy), Ray(dy, dx));
                float star = MathF.Min(1, rays + Smooth(1 - r * 3.5f));
                data[y * CellSize * 2 + x] = Premultiplied(glow);
                data[y * CellSize * 2 + CellSize + x] = Premultiplied(star);
            }
        _cached = new Texture2D(device, CellSize * 2, CellSize);
        _cached.SetData(data);
        return _cached;
    }

    private static float Ray(float along, float across) =>
        Smooth(1 - MathF.Abs(along)) * Smooth(1 - MathF.Abs(across) / (0.12f * (1 - MathF.Abs(along)) + 0.001f));

    private static float Smooth(float v)
    {
        v = Math.Clamp(v, 0, 1);
        return v * v * (3 - 2 * v);
    }

    private static Color Premultiplied(float a)
    {
        int v = (int)MathF.Round(a * 255);
        return new Color(v, v, v, v);
    }
}
