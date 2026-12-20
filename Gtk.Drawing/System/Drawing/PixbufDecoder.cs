namespace System.Drawing;

/// <summary>
/// Decodes encoded image bytes into a pixbuf that is always loadable. The Windows GtkSharp4 runtime has no BMP or
/// ICO gdk-pixbuf loader, and a <see cref="GLib.GException" /> ("Unrecognised image file format") that escapes into a
/// GLib callback kills the process, so BMP and ICO data is decoded managed and other formats go through gdk-pixbuf.
/// </summary>
internal static class PixbufDecoder
{
    /// <summary>Decodes <paramref name="data" />, or returns <see langword="null" /> when no decoder can read it.</summary>
    public static Gdk.Pixbuf? TryLoad(byte[]? data)
    {
        if (data == null || data.Length == 0)
        {
            return null;
        }

        if (IsBmp(data) || IsIco(data))
        {
            var managed = IcoImageDecoder.TryDecode(data) ?? BmpImageCodec.TryDecode(data);
            if (managed != null)
            {
                return managed;
            }
        }

        try
        {
            return new Gdk.Pixbuf(data);
        }
        catch (GLib.GException ex)
        {
            System.Diagnostics.GtkLogger.Debug("Native pixbuf load failed; trying the managed ICO/BMP decoders.", ex);
            return IcoImageDecoder.TryDecode(data) ?? BmpImageCodec.TryDecode(data);
        }
    }

    private static bool IsBmp(byte[] data) => data.Length > 2 && data[0] == (byte)'B' && data[1] == (byte)'M';

    private static bool IsIco(byte[] data) => data.Length > 4 && data[0] == 0 && data[1] == 0 && (data[2] == 1 || data[2] == 2) && data[3] == 0;
}
