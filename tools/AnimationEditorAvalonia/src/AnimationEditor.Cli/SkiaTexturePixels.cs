using AnimationEditor.Editing;
using AnimationEditor.Views.Services;
using SkiaSharp;

namespace AnimationEditor.Cli;

/// <summary>Reads texture pixels for the edit ops, keeping the last image decoded since a batch usually works on one sheet.</summary>
internal sealed class SkiaTexturePixels : ITexturePixels, IDisposable
{
    private (string Path, DateTime Written, SKBitmap? Bitmap)? _last;

    public bool TryFindVisible(string absolutePath, PixelBounds region, out PixelBounds? visible)
    {
        visible = null;
        if (Load(absolutePath) is not { } bitmap) return false;

        int left = Math.Max(region.Left, 0), top = Math.Max(region.Top, 0);
        int right = Math.Min(region.Right, bitmap.Width), bottom = Math.Min(region.Bottom, bitmap.Height);
        bool RowVisible(int y) { for (int x = left; x < right; x++) if (bitmap.GetPixel(x, y).Alpha > 0) return true; return false; }
        bool ColumnVisible(int x) { for (int y = top; y < bottom; y++) if (bitmap.GetPixel(x, y).Alpha > 0) return true; return false; }

        while (top < bottom && !RowVisible(top)) top++;
        if (top >= bottom || left >= right) return true;
        while (!RowVisible(bottom - 1)) bottom--;
        while (!ColumnVisible(left)) left++;
        while (!ColumnVisible(right - 1)) right--;
        visible = new PixelBounds(left, top, right, bottom);
        return true;
    }

    public VisiblePixels? ReadVisible(string absolutePath) =>
        Load(absolutePath) is { } bitmap ? new VisiblePixels(bitmap.Width, bitmap.Height, (x, y) => bitmap.GetPixel(x, y).Alpha > 0) : null;

    private SKBitmap? Load(string path)
    {
        // An op of the same batch may have copied another image over this path.
        var written = File.GetLastWriteTimeUtc(path);
        if (_last is { } last && last.Path == path && last.Written == written) return last.Bitmap;
        Dispose();
        var bitmap = SkiaFileDecoder.DecodeFile(path);
        _last = (path, written, bitmap);
        return bitmap;
    }

    public void Dispose() => _last?.Bitmap?.Dispose();
}
