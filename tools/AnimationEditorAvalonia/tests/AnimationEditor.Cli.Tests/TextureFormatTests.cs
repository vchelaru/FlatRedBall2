using Shouldly;
using SkiaSharp;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>Textures other than PNG work in every op, and one that does not decode whole is refused.</summary>
public class TextureFormatTests : InlineBatchTests
{
    public TextureFormatTests()
    {
        using var art = new SKBitmap(48, 32);
        art.Erase(SKColors.Red);
        for (int i = 0; i < 48 * 32; i++) art.SetPixel(i % 48, i / 48, new SKColor((byte)(i * 7), (byte)(i * 13), (byte)(i * 29))); // noise, so half the file is half the art
        Save("art.png", art, SKEncodedImageFormat.Png);
        Save("art.jpg", art, SKEncodedImageFormat.Jpeg);
        Save("art.webp", art, SKEncodedImageFormat.Webp);
        File.WriteAllBytes(PathOf("art.bmp"), Bmp(48, 32));
        File.WriteAllBytes(PathOf("art.gif"), Gif(48, 32));
    }

    private void Save(string name, SKBitmap art, SKEncodedImageFormat format)
    {
        using var data = art.Encode(format, 90);
        File.WriteAllBytes(PathOf(name), data.ToArray());
    }

    private string Uv(string file, string texture, string left = "0", string right = "0.33333334")
    {
        Write(file, $$"""
            {"timeMeasurementUnit":"Second","coordinateType":"UV","animationChains":[{"name":"Walk","frames":[
              {"textureName":"{{texture}}","frameLength":0.1,"leftCoordinate":{{left}},"rightCoordinate":{{right}},"topCoordinate":0,"bottomCoordinate":1}]}]}
            """);
        return PathOf(file);
    }

    // Skia writes neither format. 24-bit rows of a multiple of 4 bytes need no padding.
    private static byte[] Bmp(int width, int height)
    {
        var bytes = new byte[54 + width * height * 3];
        using var w = new BinaryWriter(new MemoryStream(bytes));
        w.Write("BM"u8); w.Write(bytes.Length); w.Write(0); w.Write(54);
        w.Write(40); w.Write(width); w.Write(height); w.Write((short)1); w.Write((short)24);
        return bytes;
    }

    // One color, as uncompressed codes: a clear code before every second pixel keeps the codes 3 bits wide.
    private static byte[] Gif(int width, int height)
    {
        var bits = new List<int>();
        void Code(int code) { for (int i = 0; i < 3; i++) bits.Add(code >> i & 1); }
        for (int i = 0; i < width * height; i++) { if (i % 2 == 0) Code(4); Code(1); }
        Code(5);
        var data = bits.Chunk(8).Select(b => (byte)b.Select((bit, i) => bit << i).Sum()).ToArray();
        return [.. "GIF89a"u8, (byte)width, 0, (byte)height, 0, 0x80, 0, 0, 0, 0, 0, 255, 0, 0,
            0x2C, 0, 0, 0, 0, (byte)width, 0, (byte)height, 0, 0, 2, .. data.Chunk(255).SelectMany(c => (byte[])[(byte)c.Length, .. c]), 0, 0x3B];
    }

    [Theory]
    [InlineData("art.png")]
    [InlineData("art.jpg")]
    [InlineData("art.gif")]
    [InlineData("art.bmp")]
    public async Task EveryFormat_TakesRegionsGridsAndTheWholeTexture(string texture)
    {
        await Ok("hero.achj", "add-chain Art", $"add-frames-grid Art texture={texture} cellWidth=16 cellHeight=32 columns=3 rows=1",
            $"add-frame Art texture={texture}", $"add-frame Art texture={texture} region=1,2,3,4", "set-frame-region Art/0 y=16 height=16");

        Frames("hero.achj", "Art").Select(f => (f.LeftCoordinate, f.TopCoordinate, f.RightCoordinate, f.BottomCoordinate))
            .ShouldBe([(0, 16, 16, 32), (16, 0, 32, 32), (32, 0, 48, 32), (0, 0, 48, 32), (1, 2, 4, 6)]);
        (await Fails("hero.achj", "InvalidValue", "set-frame-region Art/0 region=40,0,16,16")).ShouldContain("48x32");
    }

    [Theory]
    [InlineData("art.png")]
    [InlineData("art.jpg")]
    [InlineData("art.gif")]
    [InlineData("art.bmp")]
    public async Task ACutOffImage_IsRefusedByEveryOpThatSetsATexture(string texture)
    {
        var whole = File.ReadAllBytes(PathOf(texture));
        File.WriteAllBytes(PathOf(texture), whole[..(whole.Length / 2)]);

        foreach (var op in new[] { "set-frame-texture Walk/* texture=", "add-frame Walk region=0,0,1,1 texture=", "add-frames-grid Walk cellWidth=1 cellHeight=1 columns=1 rows=1 texture=" })
        {
            var error = await Fails("hero.achj", "TextureUndecodable", op + texture);
            error.ShouldContain(texture);
            error.ShouldContain("damaged");
        }
    }

    [Theory]
    [InlineData("art.webp", "save it as a PNG")]
    [InlineData("hero.achx", "not an image")]
    public async Task AFileThatIsNoTexture_SaysWhatToUse(string texture, string message) =>
        (await Fails("hero.achj", "TextureUndecodable", $"set-frame-texture Walk/0 texture={texture}")).ShouldContain(message);

    [Fact]
    public async Task Check_WarnsOfARegionOutsideAJpeg()
    {
        await Ok("hero.achj", "set-frame-texture Walk/0 texture=art.jpg", "set-frame-region Walk/0 region=0,0,48,32");
        using (var small = new SKBitmap(8, 8)) Save("art.jpg", small, SKEncodedImageFormat.Jpeg);

        var r = await Run("check", PathOf("hero.achj"));

        r.Out.ShouldContain("region-outside-texture");
        r.Out.ShouldContain("8x8");
    }

    /// <summary>A size read wrong, or not at all, gives another box than the first third of the 48x32 image.</summary>
    [Theory]
    [InlineData("art.jpg")]
    [InlineData("rotated.jpg")]
    [InlineData("art.gif")]
    [InlineData("animated.gif")]
    [InlineData("grown.gif")]
    [InlineData("art.bmp")]
    [InlineData("topdown.bmp")]
    [InlineData("os2.bmp")]
    [InlineData("art.webp")]
    [InlineData("lossless.webp")]
    [InlineData("alpha.webp")]
    public async Task AUvRegion_IsReadOnEveryFormat(string texture)
    {
        WriteOddImages();

        var r = await Run("describe", Uv("uv.achj", texture), "--pixels");

        r.Out.ShouldContain("pixels x -8 to 8, y -16 to 16");
    }

    private void WriteOddImages()
    {
        // An Exif orientation of 6 asks viewers to turn the picture; the editor and the game draw it as stored.
        var jpeg = File.ReadAllBytes(PathOf("art.jpg"));
        byte[] exif = [0xFF, 0xE1, 0, 34, .. "Exif\0\0MM\0*"u8, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0];
        File.WriteAllBytes(PathOf("rotated.jpg"), [.. jpeg[..2], .. exif, .. jpeg[2..]]);
        using (var data = SKData.CreateCopy(File.ReadAllBytes(PathOf("rotated.jpg"))))
        using (var codec = SKCodec.Create(data)) codec.EncodedOrigin.ShouldBe(SKEncodedOrigin.RightTop);

        // The second picture covers less than the first.
        var gif = File.ReadAllBytes(PathOf("art.gif"));
        byte[] delay = [0x21, 0xF9, 4, 0, 10, 0, 0, 0];
        File.WriteAllBytes(PathOf("animated.gif"), [.. gif[..19], .. delay, .. gif[19..^1], .. delay, .. Gif(16, 16)[19..]]);
        using (var data = SKData.CreateCopy(File.ReadAllBytes(PathOf("animated.gif"))))
        using (var codec = SKCodec.Create(data)) codec.FrameCount.ShouldBe(2);

        // A header smaller than the first picture.
        gif[6] = gif[8] = 16;
        File.WriteAllBytes(PathOf("grown.gif"), [.. gif[..19], .. delay, .. gif[19..]]);

        var bmp = Bmp(48, 32);
        BitConverter.GetBytes(-32).CopyTo(bmp, 22);
        File.WriteAllBytes(PathOf("topdown.bmp"), bmp);
        // The 12-byte header of the first BMP files holds 16-bit sizes.
        File.WriteAllBytes(PathOf("os2.bmp"), [.. bmp[..10], 26, 0, 0, 0, 12, 0, 0, 0, 48, 0, 32, 0, 1, 0, 24, 0, .. bmp[54..]]);

        using var art = SKBitmap.Decode(PathOf("art.png"));
        using (var lossless = art.Encode(SKEncodedImageFormat.Webp, 100)) File.WriteAllBytes(PathOf("lossless.webp"), lossless.ToArray());
        art.SetPixel(20, 20, SKColors.Transparent);
        Save("alpha.webp", art, SKEncodedImageFormat.Webp);
    }

    [Theory]
    [InlineData("art.jpg")]
    [InlineData("art.gif")]
    [InlineData("art.bmp")]
    public async Task Diff_ListsAUvRegionThatMoved(string texture)
    {
        var r = await Run("diff", Uv("old.achj", texture), Uv("new.achj", texture, "0.33333334", "0.6666667"));

        r.Out.ShouldContain("Walk/0: region.x 0 -> 16");
    }

    [Theory]
    [InlineData("gone.jpg", "not found")]
    [InlineData("notes.jpg", "could not be read as an image")]
    public async Task ATextureWithNoSize_IsComparedInUv_AndItsPixelsAreNotRead(string texture, string says)
    {
        File.WriteAllText(PathOf("notes.jpg"), "not an image");
        Uv("old.achj", texture);
        Uv("new.achj", texture, "0.5", "0.75");

        var r = await Run("diff", PathOf("old.achj"), PathOf("new.achj"));
        r.Out.ShouldContain("Walk/0: region UV 0,0,0.33333334,1 -> UV 0.5,0,0.75,1");
        r.Out.ShouldContain(says);
        (await Run("diff", PathOf("old.achj"), PathOf("old.achj"))).Out.ShouldNotContain("region");
        (await Run("describe", PathOf("old.achj"), "--pixels")).Out.ShouldContain("pixels not read");
    }

    [Fact]
    public async Task AFileInUv_OnAJpeg_IsRenderedWhole()
    {
        var uv = Uv("uv.achj", "art.jpg");

        (await Run("render", uv, "--out", PathOf("out"), "--scale", "1")).Code.ShouldBe(0);
        using var image = SKBitmap.Decode(Directory.GetFiles(PathOf("out")).Single());
        (image.Width, image.Height).ShouldBe((16, 32));
    }
}
