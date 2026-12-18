using System.ComponentModel;
using System.Runtime.Serialization;
using Gdk;

namespace System.Drawing;

/// <summary>
/// Represents a Windows icon, which is a small bitmap image that is used to represent an object. Icons can be thought of as transparent bitmaps, although their size is determined by the system.
/// </summary>
/// <filterpriority>
/// 1
/// </filterpriority>
public sealed class Icon : MarshalByRefObject, ICloneable, IDisposable, ISerializable
{

    private Pixbuf? _Pixbuf;

    private byte[]? _PixbufData;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class and attempts to find a version of the icon that matches the requested size.
    /// </summary>
    /// <param name="original">
    /// The
    /// <see cref="T:System.Drawing.Icon" /> from which to load the newly sized icon.
    /// </param>
    /// <param name="size">
    /// A
    /// <see cref="T:System.Drawing.Size" /> structure that specifies the height and width of the new
    /// <see cref="T:System.Drawing.Icon" />.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// The
    /// <paramref name="original" /> parameter is
    /// <see langword="null" />.
    /// </exception>
    public Icon(Icon original, Size size)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class and attempts to find a version of the icon that matches the requested size.
    /// </summary>
    /// <param name="original">
    /// The icon to load the different size from.
    /// </param>
    /// <param name="width">
    /// The width of the new icon.
    /// </param>
    /// <param name="height">
    /// The height of the new icon.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// The
    /// <paramref name="original" /> parameter is
    /// <see langword="null" />.
    /// </exception>
    public Icon(Icon original, int width, int height)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class.
    /// </summary>
    /// <param name="stream">The stream.
    /// </param>
    public Icon(Stream stream) : this(stream, 0, 0)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class and attempts to find a version of the icon that matches the requested size.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="size">
    /// A
    /// <see cref="T:System.Drawing.Size" /> structure that specifies the height and width of the new
    /// <see cref="T:System.Drawing.Icon" />.
    /// </param>
    public Icon(Stream stream, Size size) : this(stream, size.Width, size.Height)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class and attempts to find a version of the icon that matches the requested size.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="width">
    /// The width of the new icon.
    /// </param>
    /// <param name="height">
    /// The height of the new icon.
    /// </param>
    public Icon(Stream stream, int width, int height)
    {
        stream.Position = 0;
        using (var reader = new BinaryReader(stream))
        {
            byte[] bytes = reader.ReadBytes((int)stream.Length);
            this.PixbufData = bytes;
            this.Pixbuf = DecodePixbuf(bytes, width, height);
            if (this.Pixbuf != null)
            {
                this.Width = this.Pixbuf.Width;
                this.Height = this.Pixbuf.Height;
            }
            else
            {
                this.Width = 0;
                this.Height = 0;
            }
        }
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class from the specified file name.
    /// </summary>
    /// <param name="fileName">
    /// The file to load the
    /// <see cref="T:System.Drawing.Icon" /> from.
    /// </param>
    public Icon(string fileName) : this(fileName, 0, 0)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class of the specified size from the specified file.
    /// </summary>
    /// <param name="fileName">
    /// The name and path to the file that contains the icon data.
    /// </param>
    /// <param name="size">
    /// The desired size of the icon.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// The
    /// string is
    /// <see langword="null" /> or does not contain image data.
    /// </exception>
    public Icon(string fileName, Size size) : this(fileName, size.Width, size.Height)
    {
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class with the specified width and height from the specified file.
    /// </summary>
    /// <param name="fileName">
    /// The name and path to the file that contains the
    /// <see cref="T:System.Drawing.Icon" /> data.
    /// </param>
    /// <param name="width">
    /// The desired width of the
    /// <see cref="T:System.Drawing.Icon" />.
    /// </param>
    /// <param name="height">
    /// The desired height of the
    /// <see cref="T:System.Drawing.Icon" />.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// The
    /// string is
    /// <see langword="null" /> or does not contain image data.
    /// </exception>
    public Icon(string? fileName, int width, int height)
    {
        this.FileName = fileName;
        this.Width = width;
        this.Height = height;
        if (System.IO.File.Exists(fileName))
        {
            // Read the bytes and decode via the native-then-managed path so .ico files still load when the
            // Gtk4 runtime lacks the ICO pixbuf loader (new Gdk.Pixbuf(fileName) would just throw).
            var bytes = System.IO.File.ReadAllBytes(fileName);
            this.PixbufData = bytes;
            this.Pixbuf = DecodePixbuf(bytes, width, height);
            if (this.Pixbuf != null)
            {
                this.Width = this.Pixbuf.Width;
                this.Height = this.Pixbuf.Height;
            }
        }
    }

    /// <summary>
    /// Decodes image bytes to a <see cref="Gdk.Pixbuf" />, scaling to <paramref name="width" /> x
    /// <paramref name="height" /> when both are positive. Falls back to the managed
    /// <see cref="IcoImageDecoder" /> when the native loader cannot handle the data (the Gtk4 runtime often
    /// has no ICO loader); returns <see langword="null" /> when neither can decode it, so callers degrade
    /// gracefully instead of throwing.
    /// </summary>
    private static Gdk.Pixbuf? DecodePixbuf(byte[] bytes, int width, int height)
    {
        Gdk.Pixbuf? pixbuf = null;
        try
        {
            pixbuf = width > 0 && height > 0 ? new Gdk.Pixbuf(bytes, width, height) : new Gdk.Pixbuf(bytes);
        }
        catch (GLib.GException ex)
        {
            System.Diagnostics.GtkLogger.Debug("Native pixbuf load failed; trying the managed ICO/BMP decoders.", ex);
            var decoded = IcoImageDecoder.TryDecode(bytes) ?? BmpImageCodec.TryDecode(bytes);
            if (decoded != null && width > 0 && height > 0 && (decoded.Width != width || decoded.Height != height))
            {
                var scaled = decoded.ScaleSimple(width, height, Gdk.InterpType.Bilinear);
                decoded.Dispose();
                decoded = scaled;
            }

            pixbuf = decoded;
        }

        return pixbuf;
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Drawing.Icon" /> class from a resource in the specified assembly.
    /// </summary>
    /// <param name="type">
    /// A
    /// <see cref="T:System.Type" /> that specifies the assembly in which to look for the resource.
    /// </param>
    /// <param name="resource">
    /// The resource name to load.
    /// </param>
    /// <exception cref="T:System.ArgumentException">
    /// An icon specified by
    /// <paramref name="resource" /> cannot be found in the assembly that contains the specified
    /// <paramref name="type" />.
    /// </exception>
    public Icon(Type type, string resource)
    {

    }

    internal Icon(byte[] bytes)
    {
        if (bytes != null)
        {
            this.PixbufData = bytes;
            this.Pixbuf = DecodePixbuf(bytes, 0, 0);
            if (this.Pixbuf != null)
            {
                this.Width = this.Pixbuf.Width;
                this.Height = this.Pixbuf.Height;
            }
        }
    }

    /// <summary>
    /// Gets or sets the name of the file.
    /// </summary>
    /// <value>
    /// The name of the file.
    /// </value>
    public string? FileName
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the handle.
    /// </summary>
    /// <value>
    /// The handle.
    /// </value>
    [Browsable(false)]
    public IntPtr Handle
    {
        get;

        private set;
    }

    /// <summary>
    /// Gets the height of this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </summary>
    /// <returns>
    /// The height of this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </returns>
    [Browsable(false)]
    public int Height
    {
        get;

        private set;
    }

    /// <summary>
    /// Gets or sets the pixbuf.
    /// </summary>
    /// <value>
    /// The pixbuf.
    /// </value>
    public Pixbuf? Pixbuf
    {
        get
        {
            if (_Pixbuf == null && _PixbufData != null)
            {
                try
                {
                    _Pixbuf = PixbufDecoder.TryLoad(_PixbufData);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }

            return _Pixbuf;
        }
        set
        {
            _Pixbuf = value;
            if (value == null)
                return;

            try
            {
                _PixbufData = value.SaveToBuffer("png");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }
    }

    /// <summary>
    /// Gets or sets the pixbuf data.
    /// </summary>
    /// <value>
    /// The pixbuf data.
    /// </value>
    public byte[]? PixbufData
    {
        get
        {
            if (_PixbufData == null && _Pixbuf != null)
            {
                try
                {
                    _PixbufData = _Pixbuf.SaveToBuffer("png");
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }

            return _PixbufData;
        }
        set
        {
            _PixbufData = value;
            if (value == null)
                return;

            try
            {
                _Pixbuf = PixbufDecoder.TryLoad(value);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }
    }

    /// <summary>
    /// Gets the size of this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </summary>
    /// <returns>
    /// A
    /// <see cref="T:System.Drawing.Size" /> structure that specifies the width and height of this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </returns>
    // Derived from Width/Height: Size was a never-assigned auto-property, so it always reported 0x0 even
    // though Width/Height were populated from the loaded icon.
    public Size Size => new Size(Width, Height);

    /// <summary>
    /// Gets the width of this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </summary>
    /// <returns>
    /// The width of this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </returns>
    [Browsable(false)]
    public int Width
    {
        get;

        private set;
    }

    /// <summary>
    /// Clones the
    /// <see cref="T:System.Drawing.Icon" />, creating a duplicate image.
    /// </summary>
    /// <returns>
    /// An object that can be cast to an
    /// <see cref="T:System.Drawing.Icon" />.
    /// </returns>
    public object Clone()
    {
        return new Icon(this.FileName, this.Width, this.Height) { Pixbuf = this.Pixbuf, PixbufData = (byte[]?)this.PixbufData?.Clone() };
    }

    /// <summary>
    /// Releases all resources used by this
    /// <see cref="T:System.Drawing.Icon" />.
    /// </summary>
    public void Dispose()
    {
        this.PixbufData = null;
        this.Pixbuf = null;
    }

    /// <summary>
    /// Returns an icon representation of an image that is contained in the specified file.
    /// </summary>
    /// <param name="filePath">
    /// The path to the file that contains an image.
    /// </param>
    /// <returns>
    /// The
    /// <see cref="T:System.Drawing.Icon" /> representation of the image that is contained in the specified file.
    /// </returns>
    /// <exception cref="T:System.ArgumentException">
    /// The
    /// <paramref name="filePath" /> does not indicate a valid file. -or-
    /// The
    /// <paramref name="filePath" /> indicates a Universal Naming Convention (UNC) path.
    /// </exception>
    public static Icon ExtractAssociatedIcon(string filePath)
    {
        return new Icon(filePath);
    }

    /// <summary>
    /// Creates a GDI+
    /// <see cref="T:System.Drawing.Icon" /> from the specified Windows handle to an icon (
    /// <see langword="HICON" />).
    /// </summary>
    /// <param name="handle">
    /// A Windows handle to an icon.
    /// </param>
    /// <returns>
    /// The
    /// <see cref="T:System.Drawing.Icon" /> this method creates.
    /// </returns>
    public static Icon FromHandle(IntPtr handle)
    {
        throw new PlatformNotSupportedException(
            "GDI icon handles are not available on this platform; construct an Icon from a file or stream instead.");
    }

    /// <summary>
    /// Saves this
    /// <see cref="T:System.Drawing.Icon" /> to the specified output
    /// <see cref="T:System.IO.Stream" />.
    /// </summary>
    /// <param name="outputStream">
    /// The
    /// <see cref="T:System.IO.Stream" /> to save to.
    /// </param>
    public void Save(Stream outputStream)
    {
        if (PixbufData != null)
            foreach (var data in PixbufData)
                outputStream.WriteByte(data);
        else if (Pixbuf != null)
            foreach (var data in Pixbuf.SaveToBuffer("png"))
                outputStream.WriteByte(data);
        else if (FileName != null && System.IO.File.Exists(FileName))
            foreach (var data in System.IO.File.ReadAllBytes(FileName))
                outputStream.WriteByte(data);
    }

    /// <summary>
    /// Converts this
    /// <see cref="T:System.Drawing.Icon" /> to a GDI+
    /// <see cref="T:System.Drawing.Bitmap" />.
    /// </summary>
    /// <returns>
    /// A
    /// <see cref="T:System.Drawing.Bitmap" /> that represents the converted
    /// <see cref="T:System.Drawing.Icon" />.
    /// </returns>
    public Bitmap ToBitmap()
    {
        return new Bitmap(this.Width, this.Height) { PixbufData = this.PixbufData, Pixbuf = this.Pixbuf, FileName = this.FileName };
    }

    /// <summary>
    /// Gets a human-readable string that describes the
    /// <see cref="T:System.Drawing.Icon" />.
    /// </summary>
    /// <returns>
    /// A string that describes the
    /// <see cref="T:System.Drawing.Icon" />.
    /// </returns>
    public override string ToString()
    {
        return "Icon";
    }

    /// <summary>
    /// Populates a
    /// <see cref="T:System.Runtime.Serialization.SerializationInfo" /> with the data that is required to serialize the target object.
    /// </summary>
    /// <param name="info">The
    /// <see cref="T:System.Runtime.Serialization.SerializationInfo" /> object to populate with data.
    /// </param>
    /// <param name="context">The destination (see
    /// <see cref="T:System.Runtime.Serialization.StreamingContext" />) for this serialization.
    /// </param>
    void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
    {
    }
}