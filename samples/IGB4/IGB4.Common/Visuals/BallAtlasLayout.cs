using Microsoft.Xna.Framework;

namespace IGB4.Visuals;

/// <summary>
/// Cell geometry of the ball atlas: one slot per entry in a single row, each big enough for a ball
/// of <c>maxBallPixels</c> plus <c>padPixels</c> of empty border, so linear filtering never samples
/// a neighbor. The ball is drawn at <see cref="BallPixels"/>, which can be smaller than the slot.
/// </summary>
public sealed class BallAtlasLayout
{
    private readonly int _maxBallPixels;
    private readonly int _padPixels;
    private readonly int _stride;

    public BallAtlasLayout(int cellCount, int maxBallPixels, int padPixels)
    {
        _maxBallPixels = maxBallPixels;
        _padPixels = padPixels;
        _stride = maxBallPixels + 2 * padPixels;
        BallPixels = maxBallPixels;
        AtlasWidth = NextPowerOfTwo(cellCount * _stride);
        AtlasHeight = NextPowerOfTwo(_stride);
    }

    /// <summary>Diameter the ball is drawn at inside its cell.</summary>
    public int BallPixels { get; private set; }

    public int AtlasWidth { get; }
    public int AtlasHeight { get; }

    /// <summary>Sets <see cref="BallPixels"/> to the on-screen diameter, rounded and capped at the slot size.</summary>
    public void SetBallPixels(float onScreenDiameter) =>
        BallPixels = System.Math.Clamp((int)MathF.Round(onScreenDiameter), 1, _maxBallPixels);

    public Rectangle Cell(int index)
    {
        int size = BallPixels + 2 * _padPixels;
        return new Rectangle(index * _stride, 0, size, size);
    }

    /// <summary>Sprite width and height that make a whole cell draw its ball at <paramref name="diameter"/>.</summary>
    public float SpriteSize(float diameter) => diameter * (BallPixels + 2 * _padPixels) / BallPixels;

    private static int NextPowerOfTwo(int value)
    {
        int result = 1;
        while (result < value) result <<= 1;
        return result;
    }
}
