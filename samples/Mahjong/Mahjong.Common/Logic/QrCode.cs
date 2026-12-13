using QRCoder;

namespace Mahjong.Logic;

/// <summary>
/// A QR code as a grid of square modules, and that grid rasterized to pixels. No graphics device, so it
/// is testable and the same on desktop and web. <c>QRCoder</c> is pure managed code; only its image
/// renderers need System.Drawing, and they are not used.
/// </summary>
public sealed class QrCode
{
    // [row, column], true = dark. Includes the 4-module light quiet zone scanners need around the code.
    private readonly bool[,] _modules;

    /// <summary>Modules per side, quiet zone included.</summary>
    public int Size => _modules.GetLength(0);

    /// <summary>Encodes <paramref name="text"/> with low (~7%) error correction.</summary>
    /// <remarks>A code scanned off another screen is never damaged, and low correction means fewer, larger modules.</remarks>
    public QrCode(string text)
    {
        var matrix = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.L).ModuleMatrix;
        _modules = new bool[matrix.Count, matrix.Count];
        for (int row = 0; row < matrix.Count; row++)
            for (int column = 0; column < matrix.Count; column++)
                _modules[row, column] = matrix[row][column];
    }

    /// <summary>Whole pixels per module so the code, quiet zone included, fits in <paramref name="maxPixels"/>.</summary>
    /// <remarks>Whole pixels keep every module edge on a pixel boundary; a fractional size blurs the edges.</remarks>
    public int PixelsPerModule(float maxPixels) => Math.Max(1, (int)(maxPixels / Size));

    /// <summary>Row-major pixels, <c>Size * pixelsPerModule</c> on a side, in <paramref name="dark"/> and <paramref name="light"/>.</summary>
    public T[] Rasterize<T>(int pixelsPerModule, T dark, T light)
    {
        int side = Size * pixelsPerModule;
        var pixels = new T[side * side];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                pixels[y * side + x] = _modules[y / pixelsPerModule, x / pixelsPerModule] ? dark : light;
        return pixels;
    }
}
