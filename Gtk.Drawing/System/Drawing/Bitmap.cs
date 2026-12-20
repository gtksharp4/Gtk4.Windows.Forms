using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;

namespace System.Drawing;

/// <summary>
/// Encapsulates a GDI+ bitmap, which consists of the pixel data for a graphics image and its attributes. A
/// <see cref="T:System.Drawing.Bitmap" />
/// is an object used to work with images defined by pixel data.
/// </summary>
/// <filterpriority>
/// 1
/// </filterpriority>
[Serializable]
public class Bitmap : Image
{
    private static readonly Color s_defaultTransparentColor = Color.LightGray;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified file.
    /// </summary>
    /// <param name="filename">
    /// The bitmap file name and path.
    /// </param>
    /// <exception cref="T:System.IO.FileNotFoundException">
    /// The specified file is not found.
    /// </exception>
    public Bitmap(string filename)
        : this(filename, useIcm: false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified file.
    /// </summary>
    /// <param name="filename">
    /// The name of the bitmap file.
    /// </param>
    /// <param name="useIcm">
    /// <see langword="true" /> to use color correction for this
    /// <see cref="T:System.Drawing.Bitmap" />; otherwise,
    /// <see langword="false" />.
    /// </param>
    public Bitmap(string filename, bool useIcm)
    {
        this.FileName = filename;
        var bytes = System.IO.File.ReadAllBytes(filename);
        this.PixbufData = bytes;
        try
        {
            this.Pixbuf = PixbufDecoder.TryLoad(bytes);
        }
        catch (GLib.GException ex)
        {
            // The Gtk4 runtime may lack the ICO/BMP loaders; decode those formats ourselves so the file
            // still loads (e.g. Image.FromFile on a .bmp/.ico) instead of throwing.
            System.Diagnostics.GtkLogger.Debug($"Native load of '{filename}' failed; trying managed ICO/BMP decoders.", ex);
            this.Pixbuf = IcoImageDecoder.TryDecode(bytes) ?? BmpImageCodec.TryDecode(bytes);
        }
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified data stream.
    /// </summary>
    /// <param name="stream">
    /// The data stream used to load the image.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// <paramref name="stream" /> does not contain image data or is
    /// <see langword="null" />.
    /// -or-
    /// <paramref name="stream" /> contains a PNG image file with a single dimension greater than 65,535 pixels.
    /// </exception>
    public Bitmap(Stream stream)
        : this(stream, useIcm: false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified data stream.
    /// </summary>
    /// <param name="stream">
    /// The data stream used to load the image.
    /// </param>
    /// <param name="useIcm">
    /// <see langword="true" /> to use color correction for this
    /// <see cref="T:System.Drawing.Bitmap" />; otherwise,
    /// <see langword="false" />.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// <paramref name="stream" /> does not contain image data or is
    /// <see langword="null" />.
    /// -or-
    /// <paramref name="stream" /> contains a PNG image file with a single dimension greater than 65,535 pixels.
    /// </exception>
    public Bitmap(Stream stream, bool useIcm)
    {
        stream.Position = 0;
        using (BinaryReader reader = new BinaryReader(stream))
        {
            var bytes = reader.ReadBytes((int)stream.Length);

            // Setting PixbufData decodes the bytes - through the native gdk-pixbuf loader, or the managed
            // ICO/BMP decoders when the Gtk4 runtime lacks those loaders - and neither that setter nor the
            // Pixbuf getter throws on unsupported data (invalid images must not throw out of the constructor;
            // callers like ImageConverter.ConvertFrom rely on a Bitmap still being produced). Read the
            // dimensions back from the decoded pixbuf. The previous eager re-decode here re-threw for BMP/ICO
            // and reset the pixbuf/size to empty, discarding a perfectly good managed decode.
            this.PixbufData = bytes;
            this.Width = this.Pixbuf?.Width ?? 0;
            this.Height = this.Pixbuf?.Height ?? 0;
        }
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from a specified resource.
    /// </summary>
    /// <param name="type">
    /// The class used to extract the resource.
    /// </param>
    /// <param name="resource">
    /// The name of the resource.
    /// </param>
    public Bitmap(Type type, string resource)
        : this(GetResourceStream(type, resource))
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class with the specified size.
    /// </summary>
    /// <param name="width">
    /// The width, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="height">
    /// The height, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public Bitmap(int width, int height)
        : this(width, height, PixelFormat.Format32bppArgb)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class.
    /// </summary>
    /// <param name="width">The width.
    /// </param>
    /// <param name="height">The height.
    /// </param>
    /// <param name="g">The g.
    /// </param>
    public Bitmap(int width, int height, Graphics g) : this(width, height, PixelFormat.Format32bppArgb)
    {

    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class with the specified size, pixel format, and pixel data.
    /// </summary>
    /// <param name="width">
    /// The width, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="height">
    /// The height, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="stride">
    /// Integer that specifies the byte offset between the beginning of one scan line and the next. This is usually (but not necessarily) the number of bytes in the pixel format (for example, 2 for 16 bits per pixel) multiplied by the width of the bitmap. The value passed to this parameter must be a multiple of four.
    /// </param>
    /// <param name="format">
    /// The pixel format for the new
    /// <see cref="T:System.Drawing.Bitmap" />. This must specify a value that begins with
    /// <c>
    /// Format
    /// </c>.
    /// </param>
    /// <param name="scan0">
    /// Pointer to an array of bytes that contains the pixel data. Unlike GDI+, the pixels are copied into the
    /// new bitmap; the memory is not wrapped, so later changes to it are not reflected in the bitmap.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// A
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> value is specified whose name does not start with Format. For example, specifying
    /// <see cref="T:System.Drawing.Imaging.PixelFormat.Gdi" /> will cause an
    /// <see cref="T:System.ArgumentException" />, but
    /// <see cref="T:System.Drawing.Imaging.PixelFormat.Format48bppRgb" /> will not.
    /// </exception>
    public Bitmap(int width, int height, int stride, PixelFormat format, IntPtr scan0) : this(width, height, format)
    {
        // GDI+ wraps the caller's memory; this implementation copies it, interpreting it in the layout of 'format'.
        if (scan0 == IntPtr.Zero || this.Pixbuf == null)
        {
            return;
        }

        var normalized = GdiPixelLayout.Normalize(format);
        if (!GdiPixelLayout.IsSupported(normalized))
        {
            throw new ArgumentException($"The pixel format {format} is not supported with a scan0 buffer.", nameof(format));
        }

        var minimumStride = GdiPixelLayout.GetStride(width, normalized);
        if (Math.Abs(stride) < minimumStride)
        {
            throw new ArgumentException("The stride is too small for the width and pixel format.", nameof(stride));
        }

        GdiPixelLayout.Import(this.Pixbuf, new Rectangle(0, 0, width, height), normalized, this.Palette, scan0, stride);
        InvalidatePixbufDataCache();
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class with the specified size and format.
    /// </summary>
    /// <param name="width">
    /// The width, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="height">
    /// The height, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="format">
    /// The pixel format for the new
    /// <see cref="T:System.Drawing.Bitmap" />. This must specify a value that begins with
    /// <c>
    /// Format
    /// </c>.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// A
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> value is specified whose name does not start with Format. For example, specifying
    /// <see cref="T:System.Drawing.Imaging.PixelFormat.Gdi" /> will cause an
    /// <see cref="T:System.ArgumentException" />, but
    /// <see cref="T:System.Drawing.Imaging.PixelFormat.Format48bppRgb" /> will not.
    /// </exception>
    public Bitmap(int width, int height, PixelFormat format)
    {
        this.Width = width;
        this.Height = height;
        this.PixelFormat = format;
        this.Palette = GdiPixelLayout.CreateDefaultPalette(format);

        // Allocate a real, writable pixel buffer so GetPixel/SetPixel and Save operate on actual pixels rather
        // than an empty image. As in GDI+, formats with alpha start fully transparent and the others opaque
        // black (index 0 of the default palette is black). Invalid (non-positive) dimensions are left without a
        // pixbuf so that consumers such as Graphics.FromImage still reject them.
        if (width > 0 && height > 0)
        {
            var pixbuf = new Gdk.Pixbuf(Gdk.Colorspace.Rgb, true, 8, width, height);
            pixbuf.Fill(format == PixelFormat.Undefined || GdiPixelLayout.HasAlpha(format) ? 0x00000000u : 0x000000FFu);
            this.Pixbuf = pixbuf;
        }
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified existing image.
    /// </summary>
    /// <param name="original">
    /// The
    /// <see cref="T:System.Drawing.Image" /> from which to create the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    public Bitmap(Image original)
        : this(original, original.Width, original.Height)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified existing image, scaled to the specified size.
    /// </summary>
    /// <param name="original">
    /// The
    /// <see cref="T:System.Drawing.Image" /> from which to create the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="newSize">
    /// The
    /// <see cref="T:System.Drawing.Size" /> structure that represent the size of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public Bitmap(Image original, Size newSize)
        : this(original, newSize.Width, newSize.Height)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Bitmap" /> class from the specified existing image, scaled to the specified size.
    /// </summary>
    /// <param name="original">
    /// The
    /// <see cref="T:System.Drawing.Image" /> from which to create the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="width">
    /// The width, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="height">
    /// The height, in pixels, of the new
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public Bitmap(Image original, int width, int height)
        : this(width, height, PixelFormat.Format32bppArgb)
    {
        // Actually scale the source to the requested size rather than copying its raw data unchanged.
        var source = original.Pixbuf;
        if (source != null)
        {
            this.Pixbuf = source.ScaleSimple(Math.Max(1, width), Math.Max(1, height), Gdk.InterpType.Bilinear);
        }
        else
        {
            this.PixbufData = original.PixbufData;
        }
    }

    internal Bitmap(byte[]? pixbuf) : base(pixbuf)
    {

    }

    internal Bitmap(IntPtr ptr)
    {
        SetNativeImage(ptr);
    }

    private Bitmap(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
    }

    static Bitmap()
    {
        typeof(Image).GetMembers();
        typeof(Bitmap).GetMembers();
    }

    /// <summary>
    /// Creates a copy of the section of this
    /// <see cref="T:System.Drawing.Bitmap" /> defined with a specified
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> enumeration.
    /// </summary>
    /// <param name="rect">
    /// Defines the portion of this
    /// <see cref="T:System.Drawing.Bitmap" /> to copy.
    /// </param>
    /// <param name="format">
    /// Specifies the
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> enumeration for the destination
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <returns>
    /// The
    /// <see cref="T:System.Drawing.Bitmap" /> that this method creates.
    /// </returns>
    /// <exception cref="T:System.OutOfMemoryException">
    /// <paramref name="rect" /> is outside of the source bitmap bounds.
    /// </exception>
    /// <exception cref="T:System.ArgumentException">
    /// The height or width of
    /// <paramref name="rect" /> is 0.
    /// </exception>
    public Bitmap Clone(RectangleF rect, PixelFormat format)
    {
        return new Bitmap((int)rect.Width, (int)rect.Height, format) { PixbufData = (byte[]?)this.PixbufData?.Clone() };
    }

    /// <summary>
    /// Creates a copy of the section of this
    /// <see cref="T:System.Drawing.Bitmap" /> defined by
    /// <see cref="T:System.Drawing.Rectangle" /> structure and with a specified
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> enumeration.
    /// </summary>
    /// <param name="rect">
    /// Defines the portion of this
    /// <see cref="T:System.Drawing.Bitmap" /> to copy. Coordinates are relative to this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="format">
    /// The pixel format for the new
    /// <see cref="T:System.Drawing.Bitmap" />. This must specify a value that begins with
    /// <c>
    /// Format
    /// </c>.
    /// </param>
    /// <returns>
    /// The new
    /// <see cref="T:System.Drawing.Bitmap" /> that this method creates.
    /// </returns>
    /// <exception cref="T:System.OutOfMemoryException">
    /// <paramref name="rect" /> is outside of the source bitmap bounds.
    /// </exception>
    /// <exception cref="T:System.ArgumentException">
    /// The height or width of
    /// <paramref name="rect" /> is 0. -or-
    /// A
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> value is specified whose name does not start with Format. For example, specifying
    /// <see cref="T:System.Drawing.Imaging.PixelFormat.Gdi" /> will cause an
    /// <see cref="T:System.ArgumentException" />, but
    /// <see cref="T:System.Drawing.Imaging.PixelFormat.Format48bppRgb" /> will not.
    /// </exception>
    public Bitmap Clone(Rectangle rect, PixelFormat format)
    {
        // Previously this copied the WHOLE source buffer into the clone, which also reset the clone's
        // size back to the source's - so the requested sub-rectangle was ignored entirely.
        var clone = new Bitmap(rect.Width, rect.Height, format);
        var source = this.Pixbuf;
        var target = clone.Pixbuf;

        if (source == null || target == null || rect.Width <= 0 || rect.Height <= 0)
        {
            clone.PixbufData = (byte[]?)this.PixbufData?.Clone();
            return clone;
        }

        var x = Math.Max(0, Math.Min(rect.X, source.Width));
        var y = Math.Max(0, Math.Min(rect.Y, source.Height));
        var width = Math.Min(rect.Width, source.Width - x);
        var height = Math.Min(rect.Height, source.Height - y);
        if (width > 0 && height > 0)
        {
            source.CopyArea(x, y, width, height, target, 0, 0);
            clone.InvalidatePixbufDataCache();
        }

        return clone;
    }

    /// <summary>
    /// Creates a
    /// <see cref="T:System.Drawing.Bitmap" /> from a Windows handle to an icon.
    /// </summary>
    /// <param name="hicon">
    /// A handle to an icon.
    /// </param>
    /// <returns>
    /// The
    /// <see cref="T:System.Drawing.Bitmap" /> that this method creates.
    /// </returns>
    public static Bitmap FromHicon(IntPtr hicon)
    {

        return new Bitmap(hicon);
    }

    /// <summary>
    /// Creates a
    /// <see cref="T:System.Drawing.Bitmap" /> from the specified Windows resource.
    /// </summary>
    /// <param name="hinstance">
    /// A handle to an instance of the executable file that contains the resource.
    /// </param>
    /// <param name="bitmapName">
    /// A string that contains the name of the resource bitmap.
    /// </param>
    /// <returns>
    /// The
    /// <see cref="T:System.Drawing.Bitmap" /> that this method creates.
    /// </returns>
    public static Bitmap FromResource(IntPtr hinstance, string bitmapName)
    {
        var intPtr = Marshal.StringToHGlobalUni(bitmapName);
        try
        {

            return new Bitmap(hinstance);
        }
        finally
        {
            Marshal.FreeHGlobal(intPtr);
        }
    }

    /// <summary>
    /// Gets the hbitmap.
    /// </summary>
    /// <returns>
    /// </returns>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public IntPtr GetHbitmap()
    {
        return GetHbitmap(Color.LightGray);
    }

    /// <summary>
    /// Gets the hbitmap.
    /// </summary>
    /// <param name="background">The background.
    /// </param>
    /// <returns>
    /// </returns>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public IntPtr GetHbitmap(Color background)
    {

        return IntPtr.Zero;
    }

    /// <summary>
    /// Returns the handle to an icon.
    /// </summary>
    /// <returns>
    /// A Windows handle to an icon with the same image as the
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </returns>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public IntPtr GetHicon()
    {
        var hicon=IntPtr.Zero;

        return hicon;
    }

    /// <summary>
    /// Gets the color of the specified pixel in this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </summary>
    /// <param name="x">
    /// The x-coordinate of the pixel to retrieve.
    /// </param>
    /// <param name="y">
    /// The y-coordinate of the pixel to retrieve.
    /// </param>
    /// <returns>
    /// A
    /// <see cref="T:System.Drawing.Color" /> structure that represents the color of the specified pixel.
    /// </returns>
    /// <exception cref="T:System.ArgumentOutOfRangeException">
    /// <paramref name="x" /> is less than 0, or greater than or equal to
    /// <see cref="T:System.Drawing.Image.Width" />.
    /// -or-
    /// <paramref name="y" /> is less than 0, or greater than or equal to
    /// <see cref="T:System.Drawing.Image.Height" />.
    /// </exception>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public Color GetPixel(int x, int y)
    {
        var pixbuf = this.Pixbuf;
        if (pixbuf == null)
        {
            return Color.Empty;
        }

        if (x < 0 || y < 0 || x >= pixbuf.Width || y >= pixbuf.Height)
        {
            throw new ArgumentOutOfRangeException(x < 0 || x >= pixbuf.Width ? nameof(x) : nameof(y));
        }

        var channels = pixbuf.NChannels;
        var offset = (y * pixbuf.Rowstride) + (x * channels);
        var pixels = pixbuf.Pixels;
        byte r = Marshal.ReadByte(pixels, offset);
        byte g = Marshal.ReadByte(pixels, offset + 1);
        byte b = Marshal.ReadByte(pixels, offset + 2);
        byte a = channels >= 4 ? Marshal.ReadByte(pixels, offset + 3) : (byte)255;
        return Color.FromArgb(a, r, g, b);
    }

    /// <summary>
    /// Locks a
    /// <see cref="T:System.Drawing.Bitmap" /> into system memory.
    /// </summary>
    /// <param name="rect">
    /// A
    /// <see cref="T:System.Drawing.Rectangle" /> structure that specifies the portion of the
    /// <see cref="T:System.Drawing.Bitmap" /> to lock.
    /// </param>
    /// <param name="flags">
    /// An
    /// <see cref="T:System.Drawing.Imaging.ImageLockMode" /> enumeration that specifies the access level (read/write) for the
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="format">
    /// A
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> enumeration that specifies the data format of this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <returns>
    /// A
    /// <see cref="T:System.Drawing.Imaging.BitmapData" /> that contains information about this lock operation.
    /// </returns>
    /// <exception cref="T:System.ArgumentException">
    /// The
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> is not a specific bits-per-pixel value.
    /// -or-
    /// The incorrect
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> is passed in for a bitmap.
    /// </exception>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, PixelFormat format)
    {
        return LockBits(rect, flags, format, new BitmapData());
    }

    /// <summary>
    /// Locks a
    /// <see cref="T:System.Drawing.Bitmap" /> into system memory.
    /// </summary>
    /// <param name="rect">
    /// A rectangle structure that specifies the portion of the
    /// <see cref="T:System.Drawing.Bitmap" /> to lock.
    /// </param>
    /// <param name="flags">
    /// One of the
    /// <see cref="T:System.Drawing.Imaging.ImageLockMode" /> values that specifies the access level (read/write) for the
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="format">
    /// One of the
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> values that specifies the data format of the
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="bitmapData">
    /// A
    /// <see cref="T:System.Drawing.Imaging.BitmapData" /> that contains information about the lock operation.
    /// </param>
    /// <returns>
    /// A
    /// <see cref="T:System.Drawing.Imaging.BitmapData" /> that contains information about the lock operation.
    /// </returns>
    /// <exception cref="T:System.ArgumentException">
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> value is not a specific bits-per-pixel value.
    /// -or-
    /// The incorrect
    /// <see cref="T:System.Drawing.Imaging.PixelFormat" /> is passed in for a bitmap.
    /// </exception>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, PixelFormat format, BitmapData bitmapData)
    {
        bitmapData ??= new BitmapData();

        var pixbuf = this.Pixbuf;
        if (pixbuf == null)
        {
            return bitmapData;
        }

        var x = Math.Max(0, Math.Min(rect.X, pixbuf.Width));
        var y = Math.Max(0, Math.Min(rect.Y, pixbuf.Height));
        var width = rect.Width <= 0 ? pixbuf.Width - x : Math.Min(rect.Width, pixbuf.Width - x);
        var height = rect.Height <= 0 ? pixbuf.Height - y : Math.Min(rect.Height, pixbuf.Height - y);
        width = Math.Max(0, width);
        height = Math.Max(0, height);

        // Undefined (the format of an image loaded from a file) is exposed as 32bpp ARGB. Other formats than
        // the ones below are not converted; fail loudly instead of handing out a buffer in the wrong layout.
        var layout = GdiPixelLayout.Normalize(format == PixelFormat.Undefined ? this.PixelFormat : format);
        if (!GdiPixelLayout.IsSupported(layout))
        {
            throw new ArgumentException($"LockBits does not support the pixel format {format}.", nameof(format));
        }

        if (s_locks.TryGetValue(bitmapData, out _))
        {
            throw new InvalidOperationException("Bitmap region is already locked.");
        }

        var region = new Rectangle(x, y, width, height);
        var userBuffer = (flags & ImageLockMode.UserInputBuffer) != 0 && bitmapData.Scan0 != IntPtr.Zero;
        var stride = userBuffer && bitmapData.Stride != 0 ? bitmapData.Stride : GdiPixelLayout.GetStride(width, layout);
        if (userBuffer && Math.Abs(stride) < GdiPixelLayout.GetStride(width, layout))
        {
            throw new ArgumentException("The stride of the user buffer is too small for the region and pixel format.", nameof(bitmapData));
        }

        var scan0 = userBuffer ? bitmapData.Scan0 : Marshal.AllocHGlobal(Math.Max(1, Math.Abs(stride) * height));

        try
        {
            GdiPixelLayout.Export(pixbuf, region, layout, this.Palette, scan0, stride);
        }
        catch
        {
            if (!userBuffer)
            {
                Marshal.FreeHGlobal(scan0);
            }

            throw;
        }

        bitmapData.Width = width;
        bitmapData.Height = height;
        bitmapData.Stride = stride;
        bitmapData.PixelFormat = layout;
        bitmapData.Scan0 = scan0;
        s_locks.Add(bitmapData, new LockState(region, flags, layout, this.Palette, scan0, stride, ownsBuffer: !userBuffer));
        return bitmapData;
    }

    /// <summary>
    /// Makes the default transparent color transparent for this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </summary>
    /// <exception cref="T:System.InvalidOperationException">
    /// The image format of the
    /// <see cref="T:System.Drawing.Bitmap" /> is an icon format.
    /// </exception>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public void MakeTransparent()
    {
        var pixel = s_defaultTransparentColor;
        if (base.Height > 0 && base.Width > 0)
        {
            pixel = GetPixel(0, base.Size.Height - 1);
        }
        if (pixel.A >= byte.MaxValue)
        {
            MakeTransparent(pixel);
        }
    }

    /// <summary>
    /// Makes the specified color transparent for this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </summary>
    /// <param name="transparentColor">
    /// The
    /// <see cref="T:System.Drawing.Color" /> structure that represents the color to make transparent.
    /// </param>
    /// <exception cref="T:System.InvalidOperationException">
    /// The image format of the
    /// <see cref="T:System.Drawing.Bitmap" /> is an icon format.
    /// </exception>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public void MakeTransparent(Color transparentColor)
    {
        // Was a no-op, so the requested colour never became transparent.
        var pixbuf = this.Pixbuf;
        if (pixbuf == null)
        {
            return;
        }

        for (var y = 0; y < pixbuf.Height; y++)
        {
            for (var x = 0; x < pixbuf.Width; x++)
            {
                var c = GetPixel(x, y);
                if (c.R == transparentColor.R && c.G == transparentColor.G && c.B == transparentColor.B)
                {
                    SetPixel(x, y, Color.FromArgb(0, c.R, c.G, c.B));
                }
            }
        }
    }

    /// <summary>
    /// Sets the color of the specified pixel in this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </summary>
    /// <param name="x">
    /// The x-coordinate of the pixel to set.
    /// </param>
    /// <param name="y">
    /// The y-coordinate of the pixel to set.
    /// </param>
    /// <param name="color">
    /// A
    /// <see cref="T:System.Drawing.Color" /> structure that represents the color to assign to the specified pixel.
    /// </param>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public void SetPixel(int x, int y, Color color)
    {
        var pixbuf = this.Pixbuf;
        if (pixbuf == null)
        {
            return;
        }

        if (x < 0 || y < 0 || x >= pixbuf.Width || y >= pixbuf.Height)
        {
            throw new ArgumentOutOfRangeException(x < 0 || x >= pixbuf.Width ? nameof(x) : nameof(y));
        }

        var channels = pixbuf.NChannels;
        var offset = (y * pixbuf.Rowstride) + (x * channels);
        var pixels = pixbuf.Pixels;
        Marshal.WriteByte(pixels, offset, color.R);
        Marshal.WriteByte(pixels, offset + 1, color.G);
        Marshal.WriteByte(pixels, offset + 2, color.B);
        if (channels >= 4)
        {
            Marshal.WriteByte(pixels, offset + 3, color.A);
        }

        // Pixels were mutated in place; drop only the cached encoding (not the live pixbuf) so
        // PixbufData/Save re-encode from the current pixels.
        InvalidatePixbufDataCache();
    }

    /// <summary>
    /// Sets the resolution for this
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </summary>
    /// <param name="xDpi">
    /// The horizontal resolution, in dots per inch, of the
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <param name="yDpi">
    /// The vertical resolution, in dots per inch, of the
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </param>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public void SetResolution(float xDpi, float yDpi)
    {
        // Was empty, so HorizontalResolution/VerticalResolution never reflected the requested DPI.
        SetResolutionCore(xDpi, yDpi);
    }

    /// <summary>
    /// Unlocks this
    /// <see cref="T:System.Drawing.Bitmap" /> from system memory.
    /// </summary>
    /// <param name="bitmapdata">
    /// A
    /// <see cref="T:System.Drawing.Imaging.BitmapData" /> that specifies information about the lock operation.
    /// </param>
    /// <exception cref="T:System.Exception">
    /// The operation failed.
    /// </exception>
    public void UnlockBits(BitmapData bitmapdata)
    {
        if (bitmapdata == null || !s_locks.TryGetValue(bitmapdata, out var state))
        {
            // Not locked through this implementation: the caller may still have written, so drop the cache.
            InvalidatePixbufDataCache();
            return;
        }

        s_locks.Remove(bitmapdata);
        try
        {
            var pixbuf = this.Pixbuf;
            if ((state.Mode & ImageLockMode.WriteOnly) != 0 && pixbuf != null && state.Region.Width > 0 && state.Region.Height > 0)
            {
                GdiPixelLayout.Import(pixbuf, state.Region, state.Format, state.Palette, state.Scan0, state.Stride);
            }
        }
        finally
        {
            if (state.OwnsBuffer)
            {
                Marshal.FreeHGlobal(state.Scan0);
            }

            InvalidatePixbufDataCache();
        }
    }

    private static Stream GetResourceStream(Type type, string resource)
    {

        var manifestResourceStream = type.Module.Assembly.GetManifestResourceStream(type, resource);

        return manifestResourceStream;
    }

    internal override void OnPaletteChanged(ColorPalette? oldPalette)
    {
        var pixbuf = this.Pixbuf;
        var format = GdiPixelLayout.Normalize(this.PixelFormat);
        if (pixbuf == null || oldPalette == null || !GdiPixelLayout.IsIndexed(format) || pixbuf.Width <= 0 || pixbuf.Height <= 0)
        {
            return;
        }

        // Pixels are stored as RGBA: recover the indices through the old palette, then colour them with the new one.
        var rect = new Rectangle(0, 0, pixbuf.Width, pixbuf.Height);
        var stride = GdiPixelLayout.GetStride(rect.Width, format);
        var buffer = Marshal.AllocHGlobal(Math.Max(1, stride * rect.Height));
        try
        {
            GdiPixelLayout.Export(pixbuf, rect, format, oldPalette, buffer, stride);
            GdiPixelLayout.Import(pixbuf, rect, format, this.Palette, buffer, stride);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        InvalidatePixbufDataCache();
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapData, LockState> s_locks =
        new System.Runtime.CompilerServices.ConditionalWeakTable<BitmapData, LockState>();

    /// <summary>The pixels handed out by one LockBits call, kept until the matching UnlockBits.</summary>
    private sealed class LockState
    {
        internal LockState(Rectangle region, ImageLockMode mode, PixelFormat format, ColorPalette? palette, IntPtr scan0, int stride, bool ownsBuffer)
        {
            Region = region;
            Mode = mode;
            Format = format;
            Palette = palette;
            Scan0 = scan0;
            Stride = stride;
            OwnsBuffer = ownsBuffer;
        }

        internal Rectangle Region { get; }

        internal ImageLockMode Mode { get; }

        internal PixelFormat Format { get; }

        internal ColorPalette? Palette { get; }

        internal IntPtr Scan0 { get; }

        internal int Stride { get; }

        internal bool OwnsBuffer { get; }
    }
}