extern alias gtk;
using System.Runtime.InteropServices;
using Bitmap = gtk::System.Drawing.Bitmap;
using BitmapData = gtk::System.Drawing.Imaging.BitmapData;
using ColorPalette = gtk::System.Drawing.Imaging.ColorPalette;
using ImageLockMode = gtk::System.Drawing.Imaging.ImageLockMode;
using PixelFormat = gtk::System.Drawing.Imaging.PixelFormat;

namespace System.Drawing;

/// <summary>
/// Bitmap.LockBits and the pixel-buffer constructors must use the exact GDI+ memory layout of the requested
/// <see cref="PixelFormat"/>: B,G,R(,A) byte order, 4-byte aligned stride, top-down rows. Expected bytes are
/// computed by hand from the GDI+ definitions.
/// </summary>
[Collection("NonParallelCollection")]
public class BitmapPixelFormatLayoutTests
{
    // 3x2 sample: row 0 = opaque, half transparent, fully transparent; row 1 = red, green, blue.
    private static Bitmap Sample()
    {
        var bmp = new Bitmap(3, 2, PixelFormat.Format32bppArgb);
        bmp.SetPixel(0, 0, Color.FromArgb(255, 10, 20, 30));
        bmp.SetPixel(1, 0, Color.FromArgb(128, 200, 100, 50));
        bmp.SetPixel(2, 0, Color.FromArgb(0, 1, 2, 3));
        bmp.SetPixel(0, 1, Color.FromArgb(255, 255, 0, 0));
        bmp.SetPixel(1, 1, Color.FromArgb(255, 0, 255, 0));
        bmp.SetPixel(2, 1, Color.FromArgb(255, 0, 0, 255));
        return bmp;
    }

    private static byte[] Lock(Bitmap bmp, PixelFormat format, out int stride, Rectangle? rect = null)
    {
        var r = rect ?? new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(r, ImageLockMode.ReadOnly, format);
        try
        {
            stride = data.Stride;
            Assert.Equal(format, data.PixelFormat);
            Assert.Equal(r.Width, data.Width);
            Assert.Equal(r.Height, data.Height);
            var bytes = new byte[Math.Abs(stride) * r.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static void LockAndWrite(Bitmap bmp, PixelFormat format, byte[] bytes, ImageLockMode mode = ImageLockMode.WriteOnly)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), mode, format);
        Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        bmp.UnlockBits(data);
    }

    private static void AssertColor(Color expected, Color actual, int tolerance = 0)
    {
        Assert.InRange(actual.A, expected.A - tolerance, expected.A + tolerance);
        Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
        Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
        Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
    }

    [Fact]
    public void LockBits_Format32bppArgb_IsBgraTopDown()
    {
        using var bmp = Sample();
        var bytes = Lock(bmp, PixelFormat.Format32bppArgb, out var stride);

        Assert.Equal(12, stride);
        Assert.Equal(new byte[]
        {
            30, 20, 10, 255,   50, 100, 200, 128,   3, 2, 1, 0,
            0, 0, 255, 255,    0, 255, 0, 255,      255, 0, 0, 255,
        }, bytes);
    }

    [Fact]
    public void LockBits_Format32bppPArgb_IsPremultiplied()
    {
        using var bmp = Sample();
        var bytes = Lock(bmp, PixelFormat.Format32bppPArgb, out var stride);

        Assert.Equal(12, stride);
        // 200*128/255=100, 100*128/255=50, 50*128/255=25; alpha 0 premultiplies to all zero.
        Assert.Equal(new byte[]
        {
            30, 20, 10, 255,   25, 50, 100, 128,   0, 0, 0, 0,
            0, 0, 255, 255,    0, 255, 0, 255,      255, 0, 0, 255,
        }, bytes);
    }

    [Fact]
    public void LockBits_Format32bppRgb_HasOpaqueUnusedByte()
    {
        using var bmp = Sample();
        var bytes = Lock(bmp, PixelFormat.Format32bppRgb, out var stride);

        Assert.Equal(12, stride);
        Assert.Equal(new byte[]
        {
            30, 20, 10, 255,   50, 100, 200, 255,   3, 2, 1, 255,
            0, 0, 255, 255,    0, 255, 0, 255,      255, 0, 0, 255,
        }, bytes);
    }

    [Fact]
    public void LockBits_Format24bppRgb_IsBgrWithFourByteAlignedStride()
    {
        using var bmp = Sample();
        var bytes = Lock(bmp, PixelFormat.Format24bppRgb, out var stride);

        // 3 pixels * 3 bytes = 9, rounded up to the next multiple of 4.
        Assert.Equal(12, stride);
        Assert.Equal(24, bytes.Length);
        Assert.Equal(new byte[] { 30, 20, 10, 50, 100, 200, 3, 2, 1 }, bytes[..9]);
        Assert.Equal(new byte[] { 0, 0, 255, 0, 255, 0, 255, 0, 0 }, bytes[12..21]);
    }

    [Theory]
    [InlineData(1, 3)]   // 3 bytes -> 4
    [InlineData(2, 6)]   // 6 bytes -> 8
    [InlineData(4, 12)]  // 12 bytes -> 12
    [InlineData(5, 15)]  // 15 bytes -> 16
    public void LockBits_Format24bppRgb_StrideIsAlignedToFourBytes(int width, int unpadded)
    {
        using var bmp = new Bitmap(width, 2, PixelFormat.Format24bppRgb);
        Lock(bmp, PixelFormat.Format24bppRgb, out var stride);

        Assert.Equal((unpadded + 3) / 4 * 4, stride);
    }

    [Fact]
    public void LockBits_SubRectangle_ReturnsOnlyThatRegion()
    {
        using var bmp = Sample();
        var bytes = Lock(bmp, PixelFormat.Format32bppArgb, out var stride, new Rectangle(1, 1, 2, 1));

        Assert.Equal(8, stride);
        Assert.Equal(new byte[] { 0, 255, 0, 255, 255, 0, 0, 255 }, bytes);
    }

    [Fact]
    public void LockBits_Format8bppIndexed_UsesTheBitmapPalette()
    {
        using var bmp = new Bitmap(5, 2, PixelFormat.Format8bppIndexed);
        var palette = bmp.Palette!;
        palette.Entries[0] = Color.FromArgb(255, 0, 0, 0);
        palette.Entries[1] = Color.FromArgb(255, 255, 0, 0);
        palette.Entries[2] = Color.FromArgb(255, 0, 255, 0);
        palette.Entries[3] = Color.FromArgb(255, 0, 0, 255);
        bmp.Palette = palette;

        bmp.SetPixel(0, 0, Color.FromArgb(255, 255, 0, 0));
        bmp.SetPixel(1, 0, Color.FromArgb(255, 0, 255, 0));
        bmp.SetPixel(2, 0, Color.FromArgb(255, 0, 0, 255));
        bmp.SetPixel(3, 0, Color.FromArgb(255, 0, 0, 0));
        bmp.SetPixel(4, 0, Color.FromArgb(255, 0, 0, 255));

        var bytes = Lock(bmp, PixelFormat.Format8bppIndexed, out var stride);

        Assert.Equal(8, stride);
        Assert.Equal(new byte[] { 1, 2, 3, 0, 3 }, bytes[..5]);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0 }, bytes[8..13]);
    }

    [Fact]
    public void LockBits_Format8bppIndexed_WriteBackMapsIndicesThroughThePalette()
    {
        using var bmp = new Bitmap(5, 2, PixelFormat.Format8bppIndexed);
        var palette = bmp.Palette!;
        palette.Entries[1] = Color.FromArgb(255, 255, 0, 0);
        palette.Entries[2] = Color.FromArgb(255, 0, 255, 0);
        palette.Entries[3] = Color.FromArgb(255, 0, 0, 255);
        bmp.Palette = palette;

        LockAndWrite(bmp, PixelFormat.Format8bppIndexed, new byte[]
        {
            3, 2, 1, 3, 2, 0, 0, 0,
            1, 1, 1, 1, 1, 0, 0, 0,
        });

        AssertColor(Color.FromArgb(255, 0, 0, 255), bmp.GetPixel(0, 0));
        AssertColor(Color.FromArgb(255, 0, 255, 0), bmp.GetPixel(1, 0));
        AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(2, 0));
        AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(4, 1));
    }

    [Fact]
    public void LockBits_Format1bppIndexed_IsMsbFirstWithAlignedStride()
    {
        using var bmp = new Bitmap(10, 2, PixelFormat.Format1bppIndexed);
        bmp.SetPixel(0, 0, Color.White);
        bmp.SetPixel(9, 0, Color.White);
        bmp.SetPixel(1, 1, Color.White);
        bmp.SetPixel(8, 1, Color.White);

        var bytes = Lock(bmp, PixelFormat.Format1bppIndexed, out var stride);

        // 10 bits -> 2 bytes -> padded to a 4 byte stride. Pixel 0 is bit 7 of byte 0.
        Assert.Equal(4, stride);
        Assert.Equal(new byte[] { 0x80, 0x40, 0, 0 }, bytes[..4]);
        Assert.Equal(new byte[] { 0x40, 0x80, 0, 0 }, bytes[4..8]);
    }

    [Fact]
    public void LockBits_Format1bppIndexed_WriteBackSetsBlackAndWhite()
    {
        using var bmp = new Bitmap(10, 2, PixelFormat.Format1bppIndexed);

        LockAndWrite(bmp, PixelFormat.Format1bppIndexed, new byte[]
        {
            0xA0, 0xC0, 0, 0,
            0x00, 0x00, 0, 0,
        });

        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(1, 0).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(2, 0).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(8, 0).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(9, 0).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(9, 1).ToArgb());
    }

    [Fact]
    public void UnlockBits_Format32bppArgb_WritesBackForWriteOnlyAndReadWrite()
    {
        using var bmp = new Bitmap(2, 1, PixelFormat.Format32bppArgb);

        LockAndWrite(bmp, PixelFormat.Format32bppArgb, new byte[] { 1, 2, 3, 4, 40, 50, 60, 70 });
        AssertColor(Color.FromArgb(4, 3, 2, 1), bmp.GetPixel(0, 0));
        AssertColor(Color.FromArgb(70, 60, 50, 40), bmp.GetPixel(1, 0));

        LockAndWrite(bmp, PixelFormat.Format32bppArgb, new byte[] { 9, 8, 7, 255, 0, 0, 0, 255 }, ImageLockMode.ReadWrite);
        AssertColor(Color.FromArgb(255, 7, 8, 9), bmp.GetPixel(0, 0));
        AssertColor(Color.FromArgb(255, 0, 0, 0), bmp.GetPixel(1, 0));
    }

    [Fact]
    public void UnlockBits_ReadOnly_DoesNotWriteBack()
    {
        using var bmp = Sample();
        var data = bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(new byte[] { 99, 99, 99, 99 }, 0, data.Scan0, 4);
        bmp.UnlockBits(data);

        AssertColor(Color.FromArgb(255, 10, 20, 30), bmp.GetPixel(0, 0));
    }

    [Fact]
    public void UnlockBits_ReadWrite_PreservesUntouchedPixels()
    {
        using var bmp = Sample();
        var data = bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        Marshal.Copy(new byte[] { 1, 2, 3, 255 }, 0, data.Scan0, 4);
        bmp.UnlockBits(data);

        AssertColor(Color.FromArgb(255, 3, 2, 1), bmp.GetPixel(0, 0));
        AssertColor(Color.FromArgb(128, 200, 100, 50), bmp.GetPixel(1, 0));
        AssertColor(Color.FromArgb(255, 0, 0, 255), bmp.GetPixel(2, 1));
    }

    [Fact]
    public void UnlockBits_SubRectangle_WritesOnlyThatRegion()
    {
        using var bmp = new Bitmap(4, 4, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(1, 2, 2, 1), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(new byte[] { 0, 0, 255, 255, 0, 255, 0, 255 }, 0, data.Scan0, 8);
        bmp.UnlockBits(data);

        AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(1, 2));
        AssertColor(Color.FromArgb(255, 0, 255, 0), bmp.GetPixel(2, 2));
        Assert.Equal(0, bmp.GetPixel(0, 2).A);
        Assert.Equal(0, bmp.GetPixel(1, 1).A);
    }

    [Fact]
    public void UnlockBits_Format32bppPArgb_UnPremultiplies()
    {
        using var bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        LockAndWrite(bmp, PixelFormat.Format32bppPArgb, new byte[] { 25, 50, 100, 128 });

        // 100*255/128 = 199.2, 50*255/128 = 99.6, 25*255/128 = 49.8: within one step of the original 200,100,50.
        AssertColor(Color.FromArgb(128, 200, 100, 50), bmp.GetPixel(0, 0), 1);
    }

    [Fact]
    public void UnlockBits_Format32bppRgb_ForcesOpaque()
    {
        using var bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        LockAndWrite(bmp, PixelFormat.Format32bppRgb, new byte[] { 9, 8, 7, 0 });

        AssertColor(Color.FromArgb(255, 7, 8, 9), bmp.GetPixel(0, 0));
    }

    [Fact]
    public void UnlockBits_Format24bppRgb_RoundTripsBgr()
    {
        using var bmp = new Bitmap(3, 2, PixelFormat.Format24bppRgb);
        var bytes = new byte[24];
        bytes[0] = 30; bytes[1] = 20; bytes[2] = 10;         // (10,20,30)
        bytes[12 + 6] = 3; bytes[12 + 7] = 2; bytes[12 + 8] = 1; // (1,2,3) at x=2,y=1
        LockAndWrite(bmp, PixelFormat.Format24bppRgb, bytes);

        AssertColor(Color.FromArgb(255, 10, 20, 30), bmp.GetPixel(0, 0));
        AssertColor(Color.FromArgb(255, 1, 2, 3), bmp.GetPixel(2, 1));
        Assert.Equal(bytes[..9], Lock(bmp, PixelFormat.Format24bppRgb, out _)[..9]);
    }

    [Fact]
    public void LockBits_ReadsFromAUserSuppliedBuffer_WhenUserInputBufferIsSet()
    {
        using var bmp = Sample();
        var scan0 = Marshal.AllocHGlobal(12 * 2);
        try
        {
            var data = new BitmapData { Width = 3, Height = 2, Stride = 12, Scan0 = scan0, PixelFormat = PixelFormat.Format32bppArgb };
            var result = bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly | ImageLockMode.UserInputBuffer,
                PixelFormat.Format32bppArgb, data);
            Assert.Equal(scan0, result.Scan0);
            var first = new byte[4];
            Marshal.Copy(scan0, first, 0, 4);
            bmp.UnlockBits(result);

            Assert.Equal(new byte[] { 30, 20, 10, 255 }, first);
        }
        finally
        {
            Marshal.FreeHGlobal(scan0);
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    [InlineData(PixelFormat.Format1bppIndexed)]
    public void NewBitmap_ReportsTheCreatedPixelFormat(PixelFormat format)
    {
        using var bmp = new Bitmap(7, 3, format);
        Assert.Equal(format, bmp.PixelFormat);
        Assert.Equal(7, bmp.Width);
        Assert.Equal(3, bmp.Height);
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb, 0)]
    [InlineData(PixelFormat.Format32bppPArgb, 0)]
    [InlineData(PixelFormat.Format32bppRgb, 255)]
    [InlineData(PixelFormat.Format24bppRgb, 255)]
    [InlineData(PixelFormat.Format8bppIndexed, 255)]
    [InlineData(PixelFormat.Format1bppIndexed, 255)]
    public void NewBitmap_InitialPixelsFollowTheFormat(PixelFormat format, int expectedAlpha)
    {
        using var bmp = new Bitmap(2, 2, format);
        var pixel = bmp.GetPixel(1, 1);

        Assert.Equal(expectedAlpha, pixel.A);
        Assert.Equal(0, pixel.R);
        Assert.Equal(0, pixel.G);
        Assert.Equal(0, pixel.B);
    }

    [Fact]
    public void NewBitmap_Indexed_HasADefaultPalette()
    {
        using var bpp1 = new Bitmap(2, 2, PixelFormat.Format1bppIndexed);
        using var bpp8 = new Bitmap(2, 2, PixelFormat.Format8bppIndexed);
        using var argb = new Bitmap(2, 2, PixelFormat.Format32bppArgb);

        Assert.Equal(2, bpp1.Palette!.Entries.Length);
        Assert.Equal(Color.Black.ToArgb(), bpp1.Palette.Entries[0].ToArgb());
        Assert.Equal(Color.White.ToArgb(), bpp1.Palette.Entries[1].ToArgb());
        Assert.Equal(256, bpp8.Palette!.Entries.Length);
        Assert.Empty(argb.Palette!.Entries);
    }

    [Fact]
    public void NewBitmap_FromScan0_Argb_InterpretsBgraBytes()
    {
        var pixels = new byte[]
        {
            30, 20, 10, 255,   50, 100, 200, 128,
            0, 0, 255, 255,    0, 255, 0, 0,
        };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(2, 2, 8, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject());

            Assert.Equal(PixelFormat.Format32bppArgb, bmp.PixelFormat);
            AssertColor(Color.FromArgb(255, 10, 20, 30), bmp.GetPixel(0, 0));
            AssertColor(Color.FromArgb(128, 200, 100, 50), bmp.GetPixel(1, 0));
            AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(0, 1));
            AssertColor(Color.FromArgb(0, 0, 255, 0), bmp.GetPixel(1, 1));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void NewBitmap_FromScan0_Rgb24_HonoursStridePadding()
    {
        // 2 pixels per row, 3 bytes each = 6, stride 8 (two padding bytes holding garbage).
        var pixels = new byte[]
        {
            30, 20, 10,   3, 2, 1,   0xEE, 0xEE,
            0, 0, 255,    0, 255, 0, 0xEE, 0xEE,
        };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(2, 2, 8, PixelFormat.Format24bppRgb, handle.AddrOfPinnedObject());

            Assert.Equal(PixelFormat.Format24bppRgb, bmp.PixelFormat);
            AssertColor(Color.FromArgb(255, 10, 20, 30), bmp.GetPixel(0, 0));
            AssertColor(Color.FromArgb(255, 1, 2, 3), bmp.GetPixel(1, 0));
            AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(0, 1));
            AssertColor(Color.FromArgb(255, 0, 255, 0), bmp.GetPixel(1, 1));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void NewBitmap_FromScan0_PArgb_UnPremultiplies()
    {
        var pixels = new byte[] { 25, 50, 100, 128 };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(1, 1, 4, PixelFormat.Format32bppPArgb, handle.AddrOfPinnedObject());

            Assert.Equal(PixelFormat.Format32bppPArgb, bmp.PixelFormat);
            AssertColor(Color.FromArgb(128, 200, 100, 50), bmp.GetPixel(0, 0), 1);
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void NewBitmap_FromScan0_Indexed8_UsesTheDefaultPaletteGrayscale()
    {
        // Default palette entry i is the gray (i,i,i) (documented deviation from the GDI+ halftone palette).
        var pixels = new byte[] { 0, 255, 128, 0 };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(3, 1, 4, PixelFormat.Format8bppIndexed, handle.AddrOfPinnedObject());

            Assert.Equal(PixelFormat.Format8bppIndexed, bmp.PixelFormat);
            AssertColor(Color.FromArgb(255, 0, 0, 0), bmp.GetPixel(0, 0));
            AssertColor(Color.FromArgb(255, 255, 255, 255), bmp.GetPixel(1, 0));
            AssertColor(Color.FromArgb(255, 128, 128, 128), bmp.GetPixel(2, 0));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void NewBitmap_FromScan0_Indexed1_ReadsBitsMsbFirst()
    {
        var pixels = new byte[] { 0xA0, 0, 0, 0 };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(3, 1, 4, PixelFormat.Format1bppIndexed, handle.AddrOfPinnedObject());

            Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(0, 0).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(1, 0).ToArgb());
            Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(2, 0).ToArgb());
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void NewBitmap_FromScan0_NegativeStride_IsBottomUp()
    {
        // Negative stride: Scan0 points at the first (top) row, further rows are at lower addresses.
        var pixels = new byte[] { 0, 255, 0, 255,   0, 0, 255, 255 };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(1, 2, -4, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject() + 4);

            AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(0, 0));
            AssertColor(Color.FromArgb(255, 0, 255, 0), bmp.GetPixel(0, 1));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void NewBitmap_FromScan0_CopiesTheSource()
    {
        var pixels = new byte[] { 1, 2, 3, 255 };
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bmp = new Bitmap(1, 1, 4, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject());
            pixels[0] = 99;

            AssertColor(Color.FromArgb(255, 3, 2, 1), bmp.GetPixel(0, 0));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void Palette_SetAfterWritingIndices_RecoloursExistingPixels()
    {
        using var bmp = new Bitmap(3, 1, PixelFormat.Format8bppIndexed);
        LockAndWrite(bmp, PixelFormat.Format8bppIndexed, new byte[] { 1, 2, 3, 0 });

        using var other = new Bitmap(1, 1, PixelFormat.Format8bppIndexed);
        var palette = other.Palette!;
        palette.Entries[1] = Color.FromArgb(255, 255, 0, 0);
        palette.Entries[2] = Color.FromArgb(255, 0, 255, 0);
        palette.Entries[3] = Color.FromArgb(255, 0, 0, 255);
        bmp.Palette = palette;

        AssertColor(Color.FromArgb(255, 255, 0, 0), bmp.GetPixel(0, 0));
        AssertColor(Color.FromArgb(255, 0, 255, 0), bmp.GetPixel(1, 0));
        AssertColor(Color.FromArgb(255, 0, 0, 255), bmp.GetPixel(2, 0));
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppRgb565)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    [InlineData(PixelFormat.Format48bppRgb)]
    public void LockBits_UnsupportedFormat_ThrowsArgumentException(PixelFormat format)
    {
        using var bmp = Sample();

        Assert.Throws<ArgumentException>(() => bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly, format));
    }

    [Fact]
    public void Scan0Constructor_UnsupportedFormat_ThrowsArgumentException()
    {
        var pixels = new byte[16];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            Assert.Throws<ArgumentException>(() => new Bitmap(2, 2, 4, PixelFormat.Format16bppRgb565, handle.AddrOfPinnedObject()));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void Scan0Constructor_TooSmallStride_ThrowsArgumentException()
    {
        var pixels = new byte[32];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            Assert.Throws<ArgumentException>(() => new Bitmap(4, 2, 4, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject()));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void Scan0Constructor_ZeroPointer_KeepsInitialPixels()
    {
        using var bmp = new Bitmap(2, 2, 8, PixelFormat.Format32bppArgb, IntPtr.Zero);

        AssertColor(Color.FromArgb(0, 0, 0, 0), bmp.GetPixel(1, 1));
    }

    [Fact]
    public void UnlockBits_CalledTwice_DoesNotApplyOrFreeTwice()
    {
        using var bmp = Sample();
        var data = bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        Marshal.WriteInt32(data.Scan0, unchecked((int)0xFF112233));
        bmp.UnlockBits(data);

        var exception = Record.Exception(() => bmp.UnlockBits(data));

        Assert.Null(exception);
        AssertColor(Color.FromArgb(255, 0x11, 0x22, 0x33), bmp.GetPixel(0, 0));
    }

    [Fact]
    public void LockBits_ReusedBitmapDataWhileLocked_Throws()
    {
        using var bmp = Sample();
        var data = bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
                bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, data));
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        // After unlocking, the same BitmapData can be locked again.
        var again = bmp.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, data);
        bmp.UnlockBits(again);
    }
}
