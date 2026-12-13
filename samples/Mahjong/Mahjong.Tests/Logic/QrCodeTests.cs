using Mahjong.Logic;
using Shouldly;
using ZXing;
using ZXing.Common;

namespace Mahjong.Tests.Logic;

public class QrCodeTests
{
    [Fact]
    public void Rasterize_GameUrl_DecodesBackToUrl()
    {
        string url = "https://vchelaru.github.io/FlatRedBall2/Mahjong/";
        var code = new QrCode(url);
        int pixelsPerModule = 3;

        byte[] gray = code.Rasterize<byte>(pixelsPerModule, dark: 0, light: 255);
        int side = code.Size * pixelsPerModule;
        var source = new RGBLuminanceSource(gray, side, side, RGBLuminanceSource.BitmapFormat.Gray8);
        var result = new MultiFormatReader().decode(new BinaryBitmap(new HybridBinarizer(source)),
            new Dictionary<DecodeHintType, object> { [DecodeHintType.PURE_BARCODE] = true });

        result.ShouldNotBeNull();
        result.Text.ShouldBe(url);
        // Scanners need a 4-module light border (the quiet zone) around the code.
        gray.Take(side * 4 * pixelsPerModule).ShouldAllBe(p => p == 255);
    }

    [Fact]
    public void PixelsPerModule_MaxPixels_FloorsToWholePixels()
    {
        var code = new QrCode("https://vchelaru.github.io/FlatRedBall2/Mahjong/");
        float maxPixels = code.Size * 4.9f;

        code.PixelsPerModule(maxPixels).ShouldBe(4);
        code.PixelsPerModule(1f).ShouldBe(1);
    }
}
