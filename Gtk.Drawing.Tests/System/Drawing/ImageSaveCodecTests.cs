extern alias gtk;
using Bitmap = gtk::System.Drawing.Bitmap;
using Encoder = gtk::System.Drawing.Imaging.Encoder;
using EncoderParameter = gtk::System.Drawing.Imaging.EncoderParameter;
using EncoderParameters = gtk::System.Drawing.Imaging.EncoderParameters;
using Image = gtk::System.Drawing.Image;
using ImageCodecInfo = gtk::System.Drawing.Imaging.ImageCodecInfo;
using ImageFormat = gtk::System.Drawing.Imaging.ImageFormat;
using PixelFormat = gtk::System.Drawing.Imaging.PixelFormat;

namespace System.Drawing;

/// <summary>
/// Image.Save with an explicit <see cref="ImageCodecInfo"/> must encode in that codec and honour the JPEG
/// quality encoder parameter.
/// </summary>
[Collection("NonParallelCollection")]
public class ImageSaveCodecTests
{
    private static Bitmap Photo(int w = 64, int h = 64)
    {
        // Deterministic pseudo-noise over a gradient: compresses differently at different JPEG qualities.
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var seed = 12345u;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                seed = (seed * 1664525u) + 1013904223u;
                var noise = (int)((seed >> 24) % 64);
                bmp.SetPixel(x, y, Color.FromArgb(255,
                    Math.Min(255, x * 4 + noise),
                    Math.Min(255, y * 4 + noise),
                    Math.Min(255, ((x + y) * 2) + noise)));
            }
        }

        return bmp;
    }

    private static ImageCodecInfo Codec(string mime) =>
        ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == mime);

    private static EncoderParameters Quality(long quality)
    {
        var parameters = new EncoderParameters(1);
        parameters.Param![0] = new EncoderParameter(Encoder.Quality, quality);
        return parameters;
    }

    private static byte[] Save(Image image, ImageCodecInfo codec, EncoderParameters? parameters = null)
    {
        using var ms = new MemoryStream();
        image.Save(ms, codec, parameters);
        return ms.ToArray();
    }

    private static double MeanAbsoluteError(Bitmap a, byte[] encoded)
    {
        using var b = new Bitmap(new MemoryStream(encoded));
        Assert.Equal(a.Width, b.Width);
        Assert.Equal(a.Height, b.Height);
        double sum = 0;
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                var p = a.GetPixel(x, y);
                var q = b.GetPixel(x, y);
                sum += Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B);
            }
        }

        return sum / (a.Width * a.Height * 3);
    }

    [Fact]
    public void GetImageEncoders_ListsTheStandardCodecs_WithGdiPlusIdentity()
    {
        var encoders = ImageCodecInfo.GetImageEncoders();

        Assert.All(encoders, e => Assert.NotNull(e));
        foreach (var mime in new[] { "image/bmp", "image/jpeg", "image/png", "image/tiff" })
        {
            Assert.Contains(encoders, e => e.MimeType == mime);
        }

        var jpeg = Codec("image/jpeg");
        Assert.Equal(ImageFormat.Jpeg.Guid, jpeg.FormatID);
        Assert.Equal(new Guid("557cf401-1a04-11d3-9a73-0000f81ef32e"), jpeg.Clsid);
        Assert.Contains("*.JPG", jpeg.FilenameExtension);
        Assert.Equal("JPEG", jpeg.FormatDescription);
    }

    [Fact]
    public void GetImageDecoders_ListsTheStandardCodecs()
    {
        var decoders = ImageCodecInfo.GetImageDecoders();

        Assert.All(decoders, d => Assert.NotNull(d));
        Assert.Contains(decoders, d => d.MimeType == "image/png");
        Assert.Contains(decoders, d => d.MimeType == "image/jpeg");
    }

    [Theory]
    [InlineData("image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47 })]
    [InlineData("image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF })]
    [InlineData("image/bmp", new byte[] { 0x42, 0x4D })]
    public void SaveStream_WithCodec_WritesThatFormat(string mime, byte[] magic)
    {
        using var bmp = Photo(16, 16);

        var bytes = Save(bmp, Codec(mime));

        Assert.Equal(magic, bytes[..magic.Length]);
    }

    [Fact]
    public void SaveStream_WithTiffCodec_WritesATiffHeader()
    {
        using var bmp = Photo(16, 16);

        var bytes = Save(bmp, Codec("image/tiff"));

        var header = bytes[..4];
        Assert.True(header.SequenceEqual(new byte[] { 0x49, 0x49, 0x2A, 0x00 })
            || header.SequenceEqual(new byte[] { 0x4D, 0x4D, 0x00, 0x2A }), BitConverter.ToString(header));
    }

    [Fact]
    public void SaveStream_WithGifCodec_WritesGif_WhenTheCodecIsOffered()
    {
        var gif = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/gif");
        Assert.NotNull(gif);
        using var bmp = Photo(16, 16);

        var bytes = Save(bmp, gif!);

        Assert.Equal(new byte[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8' }, bytes[..4]);
        using var back = new Bitmap(new MemoryStream(bytes));
        Assert.Equal(16, back.Width);
        Assert.Equal(16, back.Height);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(200)]
    public void SaveStream_Gif_RoundTripsImagesWithFewColoursExactly(int colours)
    {
        // 128x64 = 8192 pseudo-random pixels: enough to fill and reset the 4096-entry LZW dictionary.
        using var bmp = new Bitmap(128, 64, PixelFormat.Format32bppArgb);
        var seed = 99u;
        for (var y = 0; y < 64; y++)
        {
            for (var x = 0; x < 128; x++)
            {
                seed = (seed * 1664525u) + 1013904223u;
                var c = (int)((seed >> 16) % (uint)colours);
                bmp.SetPixel(x, y, Color.FromArgb(255, c, 255 - c, (c * 7) % 256));
            }
        }

        var bytes = Save(bmp, Codec("image/gif"));

        Assert.Equal(0, MeanAbsoluteError(bmp, bytes));
    }

    [Fact]
    public void SaveStream_Gif_QuantisesManyColoursToANearbyColour()
    {
        using var bmp = Photo(32, 32);

        var error = MeanAbsoluteError(bmp, Save(bmp, Codec("image/gif")));

        // A 6x6x6 colour cube is at most 25 off per channel (about 12 on average).
        Assert.InRange(error, 0, 26);
    }

    [Fact]
    public void SaveStream_WithIconCodec_WritesAnIcoHeader()
    {
        var ico = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/x-icon");
        Assert.NotNull(ico);
        using var bmp = Photo(16, 16);

        var bytes = Save(bmp, ico!);

        Assert.Equal(new byte[] { 0, 0, 1, 0 }, bytes[..4]);
    }

    [Fact]
    public void SaveStream_CodecIsChosenByFormatId_EvenWithoutMimeType()
    {
        using var bmp = Photo(16, 16);
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        var bare = new ImageCodecInfo { FormatID = codec.FormatID };

        var bytes = Save(bmp, bare);

        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, bytes[..3]);
    }

    [Fact]
    public void SaveFile_WithCodec_WritesThatFormat_RegardlessOfExtension()
    {
        using var bmp = Photo(16, 16);
        var path = Path.Combine(Path.GetTempPath(), $"codec-{Guid.NewGuid():N}.dat");
        try
        {
            bmp.Save(path, Codec("image/jpeg"), null);
            Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, File.ReadAllBytes(path)[..3]);

            bmp.Save(path, Codec("image/png"), null);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(path)[..4]);

            bmp.Save(path, Codec("image/bmp"), null);
            Assert.Equal(new byte[] { 0x42, 0x4D }, File.ReadAllBytes(path)[..2]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SaveStream_JpegQuality_HigherQualityGivesLargerFileAndLowerError()
    {
        using var bmp = Photo();
        var jpeg = Codec("image/jpeg");

        var low = Save(bmp, jpeg, Quality(10));
        var high = Save(bmp, jpeg, Quality(95));

        Assert.True(high.Length > low.Length, $"q95 ({high.Length} bytes) should be larger than q10 ({low.Length} bytes)");
        var lowError = MeanAbsoluteError(bmp, low);
        var highError = MeanAbsoluteError(bmp, high);
        Assert.True(highError < lowError, $"q95 error {highError} should be below q10 error {lowError}");
    }

    [Fact]
    public void SaveFile_JpegQuality_HigherQualityGivesLargerFile()
    {
        using var bmp = Photo();
        var jpeg = Codec("image/jpeg");
        var path = Path.Combine(Path.GetTempPath(), $"quality-{Guid.NewGuid():N}.jpg");
        try
        {
            bmp.Save(path, jpeg, Quality(10));
            var low = new FileInfo(path).Length;
            bmp.Save(path, jpeg, Quality(95));
            var high = new FileInfo(path).Length;

            Assert.True(high > low, $"q95 ({high} bytes) should be larger than q10 ({low} bytes)");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SaveStream_JpegQuality_OutOfRangeIsClamped()
    {
        using var bmp = Photo(16, 16);
        var jpeg = Codec("image/jpeg");

        Assert.Equal(new byte[] { 0xFF, 0xD8 }, Save(bmp, jpeg, Quality(250))[..2]);
        Assert.Equal(new byte[] { 0xFF, 0xD8 }, Save(bmp, jpeg, Quality(-5))[..2]);
    }

    [Fact]
    public void SaveStream_WithoutEncoderParameters_UsesTheDefaultQuality()
    {
        using var bmp = Photo();
        var jpeg = Codec("image/jpeg");

        var def = Save(bmp, jpeg);
        var q75 = Save(bmp, jpeg, Quality(75));

        Assert.True(Math.Abs(def.Length - q75.Length) < def.Length / 10, $"default {def.Length} vs q75 {q75.Length}");
    }

    [Fact]
    public void SaveStream_OtherCodecs_IgnoreTheQualityParameter()
    {
        using var bmp = Photo(16, 16);

        var png = Save(bmp, Codec("image/png"), Quality(10));

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }

    [Fact]
    public void SaveStream_WithImageFormat_StillEncodesTheRequestedFormat()
    {
        using var bmp = Photo(16, 16);

        byte[] Encode(ImageFormat f)
        {
            using var ms = new MemoryStream();
            bmp.Save(ms, f);
            return ms.ToArray();
        }

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, Encode(ImageFormat.Png)[..4]);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, Encode(ImageFormat.Jpeg)[..3]);
        Assert.Equal(new byte[] { 0x42, 0x4D }, Encode(ImageFormat.Bmp)[..2]);
    }

    [Fact]
    public void SaveStream_PngRoundTripPreservesPixels()
    {
        using var bmp = Photo(16, 16);
        var bytes = Save(bmp, Codec("image/png"));

        Assert.Equal(0, MeanAbsoluteError(bmp, bytes));
    }
}
