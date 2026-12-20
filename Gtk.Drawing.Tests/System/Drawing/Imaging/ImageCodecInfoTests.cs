extern alias gtk;

using System.Collections;
using gtk::System.Drawing.Imaging;

namespace System.Drawing.Imaging;

public class ImageCodecInfoTests
{
    [Fact]
    public void Properties_SetAndGet_WorkCorrectly()
    {
        var codec = new ImageCodecInfo();

        var clsid = Guid.NewGuid();
        var formatId = Guid.NewGuid();

        codec.Clsid = clsid;
        codec.CodecName = "TestCodec";
        codec.DllName = "test.dll";
        codec.FilenameExtension = "*.jpg";
        codec.Flags = ImageCodecFlags.Encoder;
        codec.FormatDescription = "JPEG";
        codec.FormatID = formatId;
        codec.MimeType = "image/jpeg";
        codec.Version = 42;

        Assert.Equal(clsid, codec.Clsid);
        Assert.Equal("TestCodec", codec.CodecName);
        Assert.Equal("test.dll", codec.DllName);
        Assert.Equal("*.jpg", codec.FilenameExtension);
        Assert.Equal(ImageCodecFlags.Encoder, codec.Flags);
        Assert.Equal("JPEG", codec.FormatDescription);
        Assert.Equal(formatId, codec.FormatID);
        Assert.Equal("image/jpeg", codec.MimeType);
        Assert.Equal(42, codec.Version);
    }

    [Fact]
    public void SignatureMasks_SetAndGet_Works()
    {
        var codec = new ImageCodecInfo();

        var masks = new[]
        {
            new byte[] { 1, 2 },
            new byte[] { 3, 4 }
        };

        codec.SignatureMasks = masks;

        Assert.Same(masks, codec.SignatureMasks);
    }

    [Fact]
    public void SignaturePatterns_SetAndGet_Works()
    {
        var codec = new ImageCodecInfo();

        var patterns = new[]
        {
            new byte[] { 5, 6 },
            new byte[] { 7, 8 }
        };

        codec.SignaturePatterns = patterns;

        Assert.Same(patterns, codec.SignaturePatterns);
    }

    [Fact]
    public void Properties_AllowNullValues()
    {
        var codec = new ImageCodecInfo
        {
            CodecName = null,
            DllName = null,
            FilenameExtension = null,
            FormatDescription = null,
            MimeType = null,
            SignatureMasks = null,
            SignaturePatterns = null
        };

        Assert.Null(codec.CodecName);
        Assert.Null(codec.DllName);
        Assert.Null(codec.FilenameExtension);
        Assert.Null(codec.FormatDescription);
        Assert.Null(codec.MimeType);
        Assert.Null(codec.SignatureMasks);
        Assert.Null(codec.SignaturePatterns);
    }

    [Fact]
    public void GetImageDecoders_ReturnsTheBuiltInCodecs()
    {
        var result = ImageCodecInfo.GetImageDecoders();

        Assert.NotNull(result);
        Assert.All(result, codec => Assert.NotNull(codec));
        Assert.Contains(result, c => c.MimeType == "image/png");
        Assert.All(result, c => Assert.True((c.Flags & ImageCodecFlags.Decoder) != 0));
    }

    [Fact]
    public void GetImageEncoders_ReturnsTheBuiltInCodecs()
    {
        var result = ImageCodecInfo.GetImageEncoders();

        Assert.NotNull(result);
        Assert.All(result, codec => Assert.NotNull(codec));
        Assert.Contains(result, c => c.MimeType == "image/jpeg");
        Assert.All(result, c => Assert.True((c.Flags & ImageCodecFlags.Encoder) != 0));
    }

    [Fact]
    public void GetImageEncoders_And_Decoders_ReturnDifferentInstances()
    {
        var encoders = ImageCodecInfo.GetImageEncoders();
        var decoders = ImageCodecInfo.GetImageDecoders();

        Assert.NotSame(encoders, decoders);
        Assert.NotSame(encoders[0], ImageCodecInfo.GetImageEncoders()[0]);
    }

    [Theory]
    [InlineData("image/png", "png")]
    [InlineData("image/jpeg", "jpeg")]
    [InlineData(".jpeg", "jpeg")]
    [InlineData("image/x-icon", "ico")]
    [InlineData(".ico", "ico")]
    [InlineData("image/tiff", "tiff")]
    [InlineData("image/bmp", "bmp")]
    [InlineData("image/gif", "gif")]
    [InlineData("image/webp", null)]
    public void ResolveEncoding_RecognisesGdiPlusAndFindEncoderMimeTypes(string mime, string? expected)
    {
        Assert.Equal(expected, ImageCodecInfo.ResolveEncoding(new ImageCodecInfo { MimeType = mime }));
    }

    [Fact]
    public void ResolveEncoding_PrefersTheFormatId_AndHandlesNull()
    {
        Assert.Equal("png", ImageCodecInfo.ResolveEncoding(new ImageCodecInfo { FormatID = ImageFormat.Png.Guid, MimeType = "image/jpeg" }));
        Assert.Equal("jpeg", ImageCodecInfo.ResolveEncoding(new ImageCodecInfo { FilenameExtension = "*.JPG;*.JPEG" }));
        Assert.Null(ImageCodecInfo.ResolveEncoding(null));
        Assert.Null(ImageCodecInfo.ResolveEncoding(new ImageCodecInfo()));
    }
}
