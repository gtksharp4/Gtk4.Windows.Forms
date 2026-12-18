extern alias gtk;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Xunit.Abstractions;
using Bitmap = gtk::System.Drawing.Bitmap;
using Graphics = gtk::System.Drawing.Graphics;
using GraphicsUnit = gtk::System.Drawing.GraphicsUnit;
using Image = gtk::System.Drawing.Image;
using ImageFormat = gtk::System.Drawing.Imaging.ImageFormat;
using ImageLockMode = gtk::System.Drawing.Imaging.ImageLockMode;
using InterpolationMode = gtk::System.Drawing.Drawing2D.InterpolationMode;
using PixelFormat = gtk::System.Drawing.Imaging.PixelFormat;
using RotateFlipType = gtk::System.Drawing.RotateFlipType;
using SolidBrush = gtk::System.Drawing.SolidBrush;

namespace System.Drawing;

/// <summary>
/// Pixel-level tests of the image pipeline: <c>Graphics.DrawImage*</c> must show the current pixels of its
/// source after <c>LockBits</c>/<c>SetPixel</c>/<c>FromImage</c> edits, scaled and unscaled, with alpha; the
/// encoded bytes are produced lazily and still match the pixels. Run the suite with
/// <c>--filter "Category!=Benchmark"</c> to skip the benchmark; <c>"Category=Benchmark"</c> runs only it.
/// </summary>
[Collection("NonParallelCollection")]
public class GraphicsDrawImagePipelineTests
{
    private readonly ITestOutputHelper _output;

    public GraphicsDrawImagePipelineTests(ITestOutputHelper output) => _output = output;

    private static void FillLocked(Bitmap bmp, Color color)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var row = new byte[data.Width * 4];
        for (var x = 0; x < data.Width; x++)
        {
            row[x * 4] = color.B;
            row[x * 4 + 1] = color.G;
            row[x * 4 + 2] = color.R;
            row[x * 4 + 3] = color.A;
        }

        for (var y = 0; y < data.Height; y++)
        {
            Marshal.Copy(row, 0, data.Scan0 + (y * data.Stride), row.Length);
        }

        bmp.UnlockBits(data);
    }

    private static Bitmap Target(int w, int h, Color background)
    {
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.Clear(background);
        return bmp;
    }

    private static void AssertNear(Color expected, Color actual, int tolerance = 3)
    {
        Assert.True(
            Math.Abs(expected.A - actual.A) <= tolerance && Math.Abs(expected.R - actual.R) <= tolerance &&
            Math.Abs(expected.G - actual.G) <= tolerance && Math.Abs(expected.B - actual.B) <= tolerance,
            $"expected {expected} but was {actual}");
    }

    [Fact]
    public void DrawImage_AfterLockBitsWrite_ShowsTheWrittenPixels()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.FromArgb(255, 0, 0, 255));
        using var target = Target(10, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        AssertNear(Color.FromArgb(255, 0, 0, 255), target.GetPixel(5, 5));
    }

    [Fact]
    public void DrawImage_AfterSecondLockBitsWrite_ShowsTheNewPixels()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Blue);
        using var target = Target(10, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        FillLocked(source, Color.Red);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        AssertNear(Color.Red, target.GetPixel(5, 5));
    }

    [Fact]
    public void DrawImage_AfterSetPixel_ShowsTheNewPixel()
    {
        using var source = new Bitmap(4, 4, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Blue);
        using var target = Target(4, 4, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        source.SetPixel(1, 1, Color.Lime);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        AssertNear(Color.Lime, target.GetPixel(1, 1));
        AssertNear(Color.Blue, target.GetPixel(2, 2));
    }

    [Fact]
    public void DrawImage_AfterDrawingOntoTheSourceWithFromImage_ShowsTheDrawnPixels()
    {
        using var source = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(source))
        {
            g.Clear(Color.Blue);
        }

        using var target = Target(10, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        using (var g = Graphics.FromImage(source))
        using (var brush = new SolidBrush(Color.Red))
        {
            g.FillRectangle(brush, 0, 0, 5, 10);
        }

        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        AssertNear(Color.Red, target.GetPixel(2, 5));
        AssertNear(Color.Blue, target.GetPixel(8, 5));
    }

    [Fact]
    public void DrawImage_Unscaled_AtIntegerOffset_CopiesPixelsAndLeavesTheRestAlone()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Red);
        using var target = Target(30, 30, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 5, 7);
        }

        AssertNear(Color.White, target.GetPixel(4, 8));
        AssertNear(Color.Red, target.GetPixel(5, 7));
        AssertNear(Color.Red, target.GetPixel(14, 16));
        AssertNear(Color.White, target.GetPixel(15, 8));
        AssertNear(Color.White, target.GetPixel(8, 17));
    }

    [Fact]
    public void DrawImage_SourceRectangleAtIntegerOffset_CopiesOnlyThatPart()
    {
        using var source = new Bitmap(20, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Blue);
        for (var y = 0; y < 10; y++)
        {
            for (var x = 10; x < 20; x++)
            {
                source.SetPixel(x, y, Color.Red);
            }
        }

        using var target = Target(30, 30, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, new Rectangle(3, 4, 10, 10), new Rectangle(10, 0, 10, 10), GraphicsUnit.Pixel);
        }

        AssertNear(Color.Red, target.GetPixel(3, 4));
        AssertNear(Color.Red, target.GetPixel(12, 13));
        AssertNear(Color.White, target.GetPixel(2, 4));
        AssertNear(Color.White, target.GetPixel(13, 4));
        AssertNear(Color.White, target.GetPixel(3, 14));
    }

    [Fact]
    public void DrawImage_Scaled_Up_WithNearestNeighbour_KeepsHardEdges()
    {
        using var source = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
        source.SetPixel(0, 0, Color.Red);
        source.SetPixel(1, 0, Color.Blue);
        using var target = Target(20, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(source, new Rectangle(0, 0, 20, 10), new Rectangle(0, 0, 2, 1), GraphicsUnit.Pixel);
        }

        AssertNear(Color.Red, target.GetPixel(2, 5));
        AssertNear(Color.Red, target.GetPixel(8, 5));
        AssertNear(Color.Blue, target.GetPixel(12, 5));
        AssertNear(Color.Blue, target.GetPixel(18, 5));
    }

    [Fact]
    public void DrawImage_DestinationRectangleOnly_ScalesTheWholeImage()
    {
        using var source = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
        source.SetPixel(0, 0, Color.Red);
        source.SetPixel(1, 0, Color.Blue);
        using var target = Target(20, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(source, new Rectangle(0, 0, 20, 10));
            g.DrawImage(source, 0, 0, 20, 10);
        }

        AssertNear(Color.Red, target.GetPixel(3, 5));
        AssertNear(Color.Blue, target.GetPixel(17, 5));
    }

    [Fact]
    public void DrawImage_Scaled_Down_AveragesToTheUniformColour()
    {
        using var source = new Bitmap(40, 40, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.FromArgb(255, 10, 200, 30));
        using var target = Target(10, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, new Rectangle(0, 0, 10, 10), new Rectangle(0, 0, 40, 40), GraphicsUnit.Pixel);
        }

        AssertNear(Color.FromArgb(255, 10, 200, 30), target.GetPixel(0, 0));
        AssertNear(Color.FromArgb(255, 10, 200, 30), target.GetPixel(5, 5));
        AssertNear(Color.FromArgb(255, 10, 200, 30), target.GetPixel(9, 9));
    }

    [Fact]
    public void DrawImage_WithAlpha_BlendsOverTheBackground()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.FromArgb(128, 255, 0, 0));
        foreach (var scaled in new[] { false, true })
        {
            using var target = Target(20, 20, Color.White);
            using (var g = Graphics.FromImage(target))
            {
                if (scaled)
                {
                    g.DrawImage(source, new Rectangle(0, 0, 20, 20), new Rectangle(0, 0, 10, 10), GraphicsUnit.Pixel);
                }
                else
                {
                    g.DrawImage(source, 5, 5);
                }
            }

            var p = target.GetPixel(scaled ? 10 : 8, scaled ? 10 : 8);
            Assert.Equal(255, p.A);
            Assert.InRange(p.R, 250, 255);
            Assert.InRange(p.G, 120, 135);
            Assert.InRange(p.B, 120, 135);
        }
    }

    [Fact]
    public void DrawImage_TransparentSourcePixels_LeaveTheBackground()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        using var target = Target(10, 10, Color.Lime);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        AssertNear(Color.Lime, target.GetPixel(5, 5));
    }

    [Fact]
    public void DrawImage_SourceRectangleOutsideTheImage_DrawsNothingThere()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Red);
        using var target = Target(30, 30, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, new Rectangle(0, 0, 20, 20), new Rectangle(0, 0, 20, 20), GraphicsUnit.Pixel);
        }

        AssertNear(Color.Red, target.GetPixel(5, 5));
        AssertNear(Color.White, target.GetPixel(15, 15));
    }

    [Fact]
    public void DrawImage_UnscaledCrop_ClipsToTheRequestedSize()
    {
        using var source = new Bitmap(20, 20, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Red);
        using var target = Target(30, 30, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, new Rectangle(2, 2, 8, 8));
            g.DrawImageUnscaledAndClipped(source, new Rectangle(12, 12, 6, 6));
        }

        AssertNear(Color.Red, target.GetPixel(12, 12));
        AssertNear(Color.Red, target.GetPixel(17, 17));
        AssertNear(Color.White, target.GetPixel(18, 18));
    }

    [Fact]
    public void EncodedBytes_AreProducedLazilyAndMatchTheCurrentPixels()
    {
        using var bmp = new Bitmap(8, 8, PixelFormat.Format32bppArgb);
        FillLocked(bmp, Color.Blue);
        using (var g = Graphics.FromImage(bmp))
        using (var brush = new SolidBrush(Color.Red))
        {
            g.FillRectangle(brush, 0, 0, 4, 8);
        }

        using var stream = new MemoryStream();
        bmp.Save(stream, ImageFormat.Png);
        stream.Position = 0;
        using var reloaded = new Bitmap(stream);
        AssertNear(Color.Red, reloaded.GetPixel(1, 1));
        AssertNear(Color.Blue, reloaded.GetPixel(6, 6));
        Assert.NotNull(bmp.PixbufData);
    }

    [Fact]
    public void DrawImage_RectangleF_ScalesTheWholeImageAtTheOffset()
    {
        using var source = new Bitmap(10, 10, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Red);
        using var target = Target(30, 30, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, new RectangleF(5, 5, 10, 10));
        }

        AssertNear(Color.Red, target.GetPixel(6, 6));
        AssertNear(Color.Red, target.GetPixel(14, 14));
        AssertNear(Color.White, target.GetPixel(2, 2));
    }

    [Fact]
    public void DrawImage_DestPointsWithSourceRectangle_ReadsFromTheSourceOffset()
    {
        using var source = new Bitmap(4, 2, PixelFormat.Format32bppArgb);
        source.SetPixel(0, 0, Color.Red);
        source.SetPixel(1, 0, Color.Red);
        source.SetPixel(2, 0, Color.Blue);
        source.SetPixel(3, 0, Color.Blue);
        source.SetPixel(0, 1, Color.Red);
        source.SetPixel(1, 1, Color.Red);
        source.SetPixel(2, 1, Color.Blue);
        source.SetPixel(3, 1, Color.Blue);
        using var target = Target(10, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(source, new[] { new Point(0, 0), new Point(2, 0), new Point(0, 2) }, new Rectangle(2, 0, 2, 2), GraphicsUnit.Pixel);
        }

        AssertNear(Color.Blue, target.GetPixel(0, 0));
        AssertNear(Color.Blue, target.GetPixel(1, 1));
    }

    [Fact]
    public void DrawImage_AfterRotateFlip_ShowsTheRotatedPixels()
    {
        using var source = new Bitmap(4, 2, PixelFormat.Format32bppArgb);
        FillLocked(source, Color.Red);
        source.SetPixel(0, 0, Color.Blue);
        using var target = Target(10, 10, Color.White);
        using (var g = Graphics.FromImage(target))
        {
            g.DrawImage(source, 0, 0);
        }

        source.RotateFlip(RotateFlipType.Rotate90FlipNone);
        Assert.Equal(2, source.Width);
        using (var g = Graphics.FromImage(target))
        {
            g.Clear(Color.White);
            g.DrawImage(source, 0, 0);
        }

        // Rotating 90 degrees clockwise moves the top-left pixel to the top-right.
        AssertNear(Color.Blue, target.GetPixel(1, 0));
        AssertNear(Color.Red, target.GetPixel(0, 0));
        AssertNear(Color.Red, target.GetPixel(1, 3));
    }

    [Fact]
    public void FromStream_KeepsTheOriginalEncodedBytesAndRawFormat()
    {
        using var bmp = new Bitmap(6, 6, PixelFormat.Format32bppArgb);
        FillLocked(bmp, Color.Red);
        using var png = new MemoryStream();
        bmp.Save(png, ImageFormat.Png);
        var original = png.ToArray();

        using var loaded = Image.FromStream(new MemoryStream(original))!;
        Assert.Equal(ImageFormat.Png.Guid, loaded.RawFormat.Guid);
        using (var g = Graphics.FromImage(loaded))
        using (var brush = new SolidBrush(Color.Blue))
        {
            g.FillRectangle(brush, 0, 0, 3, 6);
        }

        using var again = new MemoryStream();
        loaded.Save(again, ImageFormat.Png);
        again.Position = 0;
        using var reloaded = new Bitmap(again);
        AssertNear(Color.Blue, reloaded.GetPixel(1, 1));
        AssertNear(Color.Red, reloaded.GetPixel(5, 5));
        Assert.Equal(ImageFormat.Png.Guid, loaded.RawFormat.Guid);
    }

    [Fact]
    public void Clone_AfterEdits_CopiesTheCurrentPixels()
    {
        using var bmp = new Bitmap(6, 6, PixelFormat.Format32bppArgb);
        FillLocked(bmp, Color.Red);
        using var clone = (Bitmap)bmp.Clone();
        AssertNear(Color.Red, clone.GetPixel(3, 3));
        FillLocked(bmp, Color.Blue);
        AssertNear(Color.Red, clone.GetPixel(3, 3));
        using var clone2 = (Bitmap)bmp.Clone();
        AssertNear(Color.Blue, clone2.GetPixel(3, 3));
    }

    [Fact]
    [Trait("Category", "Benchmark")]
    public void Benchmark_ImagePipeline()
    {
        const int W = 1587, H = 2245, VW = 800, VH = 1000;
        var sw = new Stopwatch();

        using (new Bitmap(64, 64)) { } // load native libraries before timing

        var create = new List<double>();
        for (var i = 0; i < 5; i++)
        {
            sw.Restart();
            using var b = new Bitmap(W, H);
            create.Add(sw.Elapsed.TotalMilliseconds);
        }

        using var page = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using var target = Target(VW, VH, Color.White);

        var editThenDraw = new List<double>();
        var edit = new List<double>();
        var dispose = new List<double>();
        for (var i = 0; i < 3; i++)
        {
            sw.Restart();
            FillLocked(page, Color.FromArgb(255, 10 + i, 20, 30));
            edit.Add(sw.Elapsed.TotalMilliseconds);
            var g = Graphics.FromImage(target);
            sw.Restart();
            g.DrawImage(page, new Rectangle(0, 0, VW, VH), new Rectangle(0, 0, VW, VH), GraphicsUnit.Pixel);
            editThenDraw.Add(sw.Elapsed.TotalMilliseconds);
            sw.Restart();
            g.Dispose();
            dispose.Add(sw.Elapsed.TotalMilliseconds);
        }

        var crop = new List<double>();
        var scaled = new List<double>();
        using (var g = Graphics.FromImage(target))
        {
            for (var i = 0; i < 10; i++)
            {
                sw.Restart();
                g.DrawImage(page, new Rectangle(0, 0, VW, VH), new Rectangle(0, 0, VW, VH), GraphicsUnit.Pixel);
                crop.Add(sw.Elapsed.TotalMilliseconds);
            }

            for (var i = 0; i < 10; i++)
            {
                sw.Restart();
                g.DrawImage(page, new Rectangle(0, 0, VW, VH), new Rectangle(0, 0, W, H), GraphicsUnit.Pixel);
                scaled.Add(sw.Elapsed.TotalMilliseconds);
            }
        }

        string Fmt(List<double> v) => $"min {v.Min():F1} ms, median {v.OrderBy(x => x).ElementAt(v.Count / 2):F1} ms, max {v.Max():F1} ms (n={v.Count})";
        var report =
            $"BENCH new Bitmap({W},{H}): {Fmt(create)}\n" +
            $"BENCH LockBits fill {W}x{H}: {Fmt(edit)}\n" +
            $"BENCH first DrawImage after an edit (crop {VW}x{VH}): {Fmt(editThenDraw)}\n" +
            $"BENCH Graphics.Dispose on {VW}x{VH} target: {Fmt(dispose)}\n" +
            $"BENCH repeated DrawImage {VW}x{VH} 1:1 crop: {Fmt(crop)}\n" +
            $"BENCH repeated DrawImage page scaled to {VW}x{VH}: {Fmt(scaled)}";
        _output.WriteLine(report);
        Console.WriteLine(report);
        var outFile = Environment.GetEnvironmentVariable("GTKDRAWING_BENCH_OUT");
        if (!string.IsNullOrEmpty(outFile))
        {
            File.AppendAllText(outFile, report + "\n");
        }
    }
}
