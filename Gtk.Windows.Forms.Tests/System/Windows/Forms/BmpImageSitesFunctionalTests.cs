extern alias gtk;
using System.Reflection;
using System.Windows.Forms;
using Gtk.Windows.Forms.Utility;
using Bitmap = gtk::System.Drawing.Bitmap;
using Image = gtk::System.Drawing.Image;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// For BMP images <c>Image.PixbufData</c> keeps the raw BMP bytes, and the Windows GtkSharp4 runtime has no BMP
/// loader: decoding them with <c>new Gdk.Pixbuf(...)</c> inside a GLib callback kills the process. Every place
/// that turns an image into a pixbuf must use the decoded image instead.
/// </summary>
[Collection("NonParallelCollection")]
public class BmpImageSitesFunctionalTests
{
    static BmpImageSitesFunctionalTests()
    {
        using var _ = new Form();
    }

    /// <summary>A 4x2 uncompressed 24-bit BMP.</summary>
    private static byte[] BmpBytes()
    {
        const int width = 4, height = 2, stride = 12;
        var data = new byte[54 + stride * height];
        data[0] = (byte)'B';
        data[1] = (byte)'M';
        BitConverter.GetBytes(data.Length).CopyTo(data, 2);
        BitConverter.GetBytes(54).CopyTo(data, 10);
        BitConverter.GetBytes(40).CopyTo(data, 14);
        BitConverter.GetBytes(width).CopyTo(data, 18);
        BitConverter.GetBytes(height).CopyTo(data, 22);
        BitConverter.GetBytes((short)1).CopyTo(data, 26);
        BitConverter.GetBytes((short)24).CopyTo(data, 28);
        for (var i = 54; i < data.Length; i += 3)
        {
            data[i + 2] = 255; // red
        }

        return data;
    }

    private static Image BmpImage() => new Bitmap(new MemoryStream(BmpBytes()));

    [Fact]
    public void BmpImage_KeepsRawBytesButDecodes()
    {
        using var image = BmpImage();

        Assert.Equal((byte)'B', image.PixbufData![0]);
        Assert.NotNull(image.Pixbuf);
        Assert.Equal(4, image.Pixbuf!.Width);
    }

    [Fact]
    public void ToolStripButton_SetIcon_AcceptsABmpImage()
    {
        using var strip = new ToolStrip { ImageScalingSize = new global::System.Drawing.Size(16, 16) };
        var button = new ToolStripButton("b") { Image = BmpImage() };
        strip.Items.Add(button);

        typeof(ToolStripButton).GetMethod("SetIcon", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(button, new object[] { ToolStripItemDisplayStyle.ImageAndText });

        Assert.NotNull(button.self.Image);
    }

    [Fact]
    public void ToolStripLabel_SetIcon_AcceptsABmpImage()
    {
        using var strip = new ToolStrip { ImageScalingSize = new global::System.Drawing.Size(16, 16) };
        var label = new ToolStripLabel("l") { Image = BmpImage() };
        strip.Items.Add(label);

        foreach (var style in new[] { ToolStripItemDisplayStyle.Image, ToolStripItemDisplayStyle.ImageAndText })
        {
            typeof(ToolStripLabel).GetMethod("SetIcon", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(label, new object[] { style });
        }

        Assert.NotNull(label.self.Image);
    }

    [Fact]
    public void ToolStripDropDownItem_SetIcon_AcceptsABmpImage()
    {
        using var strip = new ToolStrip();
        var item = new ToolStripSplitButton("s") { Image = BmpImage() };
        strip.Items.Add(item);

        typeof(ToolStripDropDownItem).GetMethod("SetIcon", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(item, new object[] { ToolStripItemDisplayStyle.ImageAndText });
    }

    [Fact]
    public void ScaleToFit_KeepsTheAspectRatioOfABmpImage()
    {
        using var image = BmpImage();

        var scaled = (Gdk.Pixbuf)typeof(ImageUtility).GetMethod("ScaleToFit", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, new object[] { image, 16, 16 })!;

        Assert.Equal(16, scaled.Width);
        Assert.Equal(8, scaled.Height);
    }

    [Fact]
    public void ImageList_ScaleSimpleBitmap_AcceptsABmpImage()
    {
        using var list = new ImageList { ImageSize = new global::System.Drawing.Size(16, 16) };
        using var image = BmpImage();

        var scaled = (Bitmap)typeof(ImageList).GetMethod("ScaleSimpleBitmap", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(list, new object[] { image })!;

        Assert.Equal(16, scaled.Width);
    }

    [Fact]
    public void ImageUtility_ByteOverloads_DecodeBmpBytes()
    {
        ImageUtility.ScaleImageByImageLayout(BmpBytes(), 8, 8, out var layoutResult, ImageLayout.Stretch);
        ImageUtility.ScaleImageByPictureBoxSizeMode(BmpBytes(), 8, 8, out var sizeResult, PictureBoxSizeMode.StretchImage);

        Assert.Equal(8, layoutResult.Width);
        Assert.Equal(8, sizeResult.Width);
    }

    [Fact]
    public void ImageFileName_LoadsABmpFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".bmp");
        File.WriteAllBytes(path, BmpBytes());
        try
        {
            using var image = new Bitmap(path);

            Assert.NotNull(image.Pixbuf);
            Assert.Equal(4, image.Width);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
