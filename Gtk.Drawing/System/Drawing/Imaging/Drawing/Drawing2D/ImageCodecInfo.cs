
namespace System.Drawing.Imaging;

/// <summary>
/// The
/// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" />
/// class provides the necessary storage members and methods to retrieve all pertinent information about the installed image encoders and decoders (called codecs). Not inheritable.
/// </summary>
public sealed class ImageCodecInfo
{
    private Guid _clsid;

    private string? _codecName;

    private string? _dllName;

    private string? _filenameExtension;

    private ImageCodecFlags _flags;

    private string? _formatDescription;

    private Guid _formatID;

    private string? _mimeType;

    private byte[][]? _signatureMasks;

    private byte[][]? _signaturePatterns;

    private int _version;

    internal ImageCodecInfo()
    {
    }

    /// <summary>
    /// Gets or sets a
    /// <see cref="T:System.Guid" /> structure that contains a GUID that identifies a specific codec.
    /// </summary>
    /// <returns>
    /// A
    /// <see cref="T:System.Guid" /> structure that contains a GUID that identifies a specific codec.
    /// </returns>
    public Guid Clsid
    {
        get
        {
            return _clsid;
        }
        set
        {
            _clsid = value;
        }
    }

    /// <summary>
    /// Gets or sets a string that contains the name of the codec.
    /// </summary>
    /// <returns>
    /// A string that contains the name of the codec.
    /// </returns>
    public string? CodecName
    {
        get
        {
            return _codecName;
        }
        set
        {
            _codecName = value;
        }
    }

    /// <summary>
    /// Gets or sets string that contains the path name of the DLL that holds the codec. If the codec is not in a DLL, this pointer is
    /// <see langword="null" />.
    /// </summary>
    /// <returns>
    /// A string that contains the path name of the DLL that holds the codec.
    /// </returns>
    public string? DllName
    {
        get
        {
            return _dllName;
        }
        set
        {
            _dllName = value;
        }
    }

    /// <summary>
    /// Gets or sets string that contains the file name extension(s) used in the codec. The extensions are separated by semicolons.
    /// </summary>
    /// <returns>
    /// A string that contains the file name extension(s) used in the codec.
    /// </returns>
    public string? FilenameExtension
    {
        get
        {
            return _filenameExtension;
        }
        set
        {
            _filenameExtension = value;
        }
    }

    /// <summary>
    /// Gets or sets 32-bit value used to store additional information about the codec. This property returns a combination of flags from the
    /// <see cref="T:System.Drawing.Imaging.ImageCodecFlags" /> enumeration.
    /// </summary>
    /// <returns>
    /// A 32-bit value used to store additional information about the codec.
    /// </returns>
    public ImageCodecFlags Flags
    {
        get
        {
            return _flags;
        }
        set
        {
            _flags = value;
        }
    }

    /// <summary>
    /// Gets or sets a string that describes the codec's file format.
    /// </summary>
    /// <returns>
    /// A string that describes the codec's file format.
    /// </returns>
    public string? FormatDescription
    {
        get
        {
            return _formatDescription;
        }
        set
        {
            _formatDescription = value;
        }
    }

    /// <summary>
    /// Gets or sets a
    /// <see cref="T:System.Guid" /> structure that contains a GUID that identifies the codec's format.
    /// </summary>
    /// <returns>
    /// A
    /// <see cref="T:System.Guid" /> structure that contains a GUID that identifies the codec's format.
    /// </returns>
    public Guid FormatID
    {
        get
        {
            return _formatID;
        }
        set
        {
            _formatID = value;
        }
    }

    /// <summary>
    /// Gets or sets a string that contains the codec's Multipurpose Internet Mail Extensions (MIME) type.
    /// </summary>
    /// <returns>
    /// A string that contains the codec's Multipurpose Internet Mail Extensions (MIME) type.
    /// </returns>
    public string? MimeType
    {
        get
        {
            return _mimeType;
        }
        set
        {
            _mimeType = value;
        }
    }

    /// <summary>
    /// Gets or sets a two dimensional array of bytes that can be used as a filter.
    /// </summary>
    /// <returns>
    /// A two dimensional array of bytes that can be used as a filter.
    /// </returns>
    [CLSCompliant(false)]
    public byte[][]? SignatureMasks
    {
        get
        {
            return _signatureMasks;
        }
        set
        {
            _signatureMasks = value;
        }
    }

    /// <summary>
    /// Gets or sets a two dimensional array of bytes that represents the signature of the codec.
    /// </summary>
    /// <returns>
    /// A two dimensional array of bytes that represents the signature of the codec.
    /// </returns>
    [CLSCompliant(false)]
    public byte[][]? SignaturePatterns
    {
        get
        {
            return _signaturePatterns;
        }
        set
        {
            _signaturePatterns = value;
        }
    }

    /// <summary>
    /// Gets or sets the version number of the codec.
    /// </summary>
    /// <returns>
    /// The version number of the codec.
    /// </returns>
    public int Version
    {
        get
        {
            return _version;
        }
        set
        {
            _version = value;
        }
    }

    /// <summary>
    /// Returns an array of
    /// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" /> objects that contain information about the image decoders built into GDI+.
    /// </summary>
    /// <returns>
    /// An array of
    /// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" /> objects. Each
    /// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" /> object in the array contains information about one of the built-in image decoders.
    /// </returns>
    public static ImageCodecInfo[] GetImageDecoders()
    {
        return CreateCodecs(ImageCodecFlags.Decoder);
    }

    /// <summary>
    /// Returns an array of
    /// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" /> objects that contain information about the image encoders built into GDI+.
    /// </summary>
    /// <returns>
    /// An array of
    /// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" /> objects. Each
    /// <see cref="T:System.Drawing.Imaging.ImageCodecInfo" /> object in the array contains information about one of the built-in image encoders.
    /// </returns>
    public static ImageCodecInfo[] GetImageEncoders()
    {
        return CreateCodecs(ImageCodecFlags.Encoder);
    }

    // GDI+ identity of the built-in codecs: codec CLSID, image format GUID, names, extensions and MIME type.
    // ICO is listed as an encoder as well (GDI+ only decodes it): this implementation can write icons.
    private static readonly (string Clsid, ImageFormat Format, string Name, string Description, string Extensions, string Mime, string Type)[] s_codecs =
    {
        ("557cf400-1a04-11d3-9a73-0000f81ef32e", ImageFormat.Bmp, "Built-in BMP Codec", "BMP", "*.BMP;*.DIB;*.RLE", "image/bmp", "bmp"),
        ("557cf401-1a04-11d3-9a73-0000f81ef32e", ImageFormat.Jpeg, "Built-in JPEG Codec", "JPEG", "*.JPG;*.JPEG;*.JPE;*.JFIF", "image/jpeg", "jpeg"),
        ("557cf402-1a04-11d3-9a73-0000f81ef32e", ImageFormat.Gif, "Built-in GIF Codec", "GIF", "*.GIF", "image/gif", "gif"),
        ("557cf405-1a04-11d3-9a73-0000f81ef32e", ImageFormat.Tiff, "Built-in TIFF Codec", "TIFF", "*.TIF;*.TIFF", "image/tiff", "tiff"),
        ("557cf406-1a04-11d3-9a73-0000f81ef32e", ImageFormat.Png, "Built-in PNG Codec", "PNG", "*.PNG", "image/png", "png"),
        ("557cf407-1a04-11d3-9a73-0000f81ef32e", ImageFormat.Icon, "Built-in ICO Codec", "ICO", "*.ICO", "image/x-icon", "ico"),
    };

    private static ImageCodecInfo[] CreateCodecs(ImageCodecFlags direction)
    {
        var codecs = new ImageCodecInfo[s_codecs.Length];
        for (var i = 0; i < codecs.Length; i++)
        {
            var c = s_codecs[i];
            codecs[i] = new ImageCodecInfo
            {
                Clsid = new Guid(c.Clsid),
                FormatID = c.Format.Guid,
                CodecName = c.Name,
                FormatDescription = c.Description,
                FilenameExtension = c.Extensions,
                MimeType = c.Mime,
                DllName = null,
                Flags = direction | ImageCodecFlags.SupportBitmap | ImageCodecFlags.Builtin,
                Version = 1,
            };
        }

        return codecs;
    }

    /// <summary>
    /// Resolves which encoding a codec stands for: <c>bmp</c>, <c>jpeg</c>, <c>png</c>, <c>gif</c>, <c>tiff</c> or
    /// <c>ico</c>. The format GUID wins, then the MIME type (either <c>image/png</c> or the <c>.png</c> form
    /// <see cref="ImageFormat.FindEncoder"/> produces), then the first filename extension. Returns null when unknown.
    /// </summary>
    internal static string? ResolveEncoding(ImageCodecInfo? codec)
    {
        if (codec == null)
        {
            return null;
        }

        foreach (var c in s_codecs)
        {
            if (codec.FormatID == c.Format.Guid || (codec.FormatID == ImageFormat.MemoryBmp.Guid && c.Type == "bmp"))
            {
                return c.Type;
            }
        }

        var token = codec.MimeType?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(token))
        {
            token = codec.FilenameExtension?.Split(';')[0].Trim().ToLowerInvariant();
        }

        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        token = token!.StartsWith("image/", StringComparison.Ordinal) ? token.Substring(6) : token.TrimStart('*', '.');
        switch (token)
        {
            case "bmp":
            case "dib":
                return "bmp";
            case "jpeg":
            case "jpg":
                return "jpeg";
            case "png":
                return "png";
            case "gif":
                return "gif";
            case "tiff":
            case "tif":
                return "tiff";
            case "ico":
            case "icon":
            case "x-icon":
            case "vnd.microsoft.icon":
                return "ico";
            default:
                return null;
        }
    }
}