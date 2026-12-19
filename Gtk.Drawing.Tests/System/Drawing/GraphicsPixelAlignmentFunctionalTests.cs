extern alias gtk;
using Graphics = gtk::System.Drawing.Graphics;
using Bitmap = gtk::System.Drawing.Bitmap;
using Pen = gtk::System.Drawing.Pen;
using SmoothingMode = gtk::System.Drawing.Drawing2D.SmoothingMode;

namespace System.Drawing;

/// <summary>
/// GDI+ draws a one-pixel pen without smoothing exactly on the pixels whose centre is the coordinate: a rectangle from
/// (10, 10) with size 40x30 covers the columns and rows 10..50 and 10..40, in the full pen colour. Cairo centres a line on the
/// coordinate itself, which would smear it over two pixels at half intensity unless the layer shifts it by half a pixel.
/// </summary>
[Collection("NonParallelCollection")]
public class GraphicsPixelAlignmentFunctionalTests
{
    private static Bitmap Render(Action<Graphics> draw)
    {
        var bmp = new Bitmap(80, 60);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            draw(g);
        }

        return bmp;
    }

    [Fact]
    public void DrawRectangle_WithAOnePixelPen_CoversExactlyTheOutlinePixels()
    {
        using var bmp = Render(g => g.DrawRectangle(new Pen(Color.Red), 10, 10, 40, 30));

        Assert.Equal(Color.Red.ToArgb(), bmp.GetPixel(30, 10).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bmp.GetPixel(30, 40).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bmp.GetPixel(10, 25).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bmp.GetPixel(50, 25).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 9).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 11).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 41).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(9, 25).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(51, 25).ToArgb());
    }

    [Fact]
    public void DrawLine_WithAOnePixelPen_CoversExactlyTheRowAndColumn()
    {
        using var bmp = Render(g =>
        {
            g.DrawLine(new Pen(Color.Blue), 5, 20, 60, 20);
            g.DrawLine(new Pen(Color.Blue), 70, 5, 70, 50);
        });

        Assert.Equal(Color.Blue.ToArgb(), bmp.GetPixel(30, 20).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 19).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 21).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), bmp.GetPixel(70, 30).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(69, 30).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(71, 30).ToArgb());
    }

    [Fact]
    public void DrawRectangle_WithSmoothingOn_KeepsTheCoordinateAsTheCentreOfTheLine()
    {
        using var bmp = Render(g =>
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawRectangle(new Pen(Color.Red), 10, 10, 40, 30);
        });

        // Centred on the coordinate: half of the pen on each of the two rows.
        Assert.NotEqual(Color.Red.ToArgb(), bmp.GetPixel(30, 10).ToArgb());
        Assert.NotEqual(Color.White.ToArgb(), bmp.GetPixel(30, 10).ToArgb());
        Assert.NotEqual(Color.White.ToArgb(), bmp.GetPixel(30, 9).ToArgb());
    }

    [Fact]
    public void DrawLine_UnderAScaleTransform_IsNotShiftedByAHalfUserUnit()
    {
        using var bmp = Render(g =>
        {
            g.ScaleTransform(2, 2);
            g.DrawLine(new Pen(Color.Blue), 5, 10, 30, 10);
        });

        // The pen is 2 device pixels wide and centred on device row 20: rows 19 and 20, nothing on row 21.
        Assert.Equal(Color.Blue.ToArgb(), bmp.GetPixel(30, 19).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), bmp.GetPixel(30, 20).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 18).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bmp.GetPixel(30, 21).ToArgb());
    }
}
