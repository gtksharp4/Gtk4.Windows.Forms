using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing;

/// <summary>
/// Encodes a <see cref="Gdk.Pixbuf"/> in one of the GDI+ codec formats. gdk-pixbuf writes PNG, JPEG (with a
/// quality option) and TIFF; BMP, GIF and ICO have no gdk-pixbuf saver on the Gtk4 runtime, so they are written
/// by managed encoders.
/// </summary>
internal static class ImageEncoder
{
    /// <summary>The gdk-pixbuf / libjpeg default when no quality is given.</summary>
    private const int DefaultJpegQuality = 75;

    /// <summary>
    /// Encodes <paramref name="pixbuf"/> as <paramref name="type"/> (<c>bmp</c>, <c>jpeg</c>, <c>png</c>,
    /// <c>gif</c>, <c>tiff</c> or <c>ico</c>; anything else is written as PNG). Only the JPEG encoder uses
    /// <paramref name="parameters"/> (<see cref="Encoder.Quality"/>, 0-100, clamped).
    /// </summary>
    /// <exception cref="GLib.GException">The native gdk-pixbuf saver failed.</exception>
    internal static byte[] Encode(Gdk.Pixbuf pixbuf, string type, EncoderParameters? parameters)
    {
        switch (type)
        {
            case "bmp":
                return BmpImageCodec.Encode(pixbuf);
            case "gif":
                return EncodeGif(pixbuf);
            case "ico":
                return EncodeIcon(pixbuf);
            case "jpeg":
                // JPEG cannot carry alpha (and glycin's saver rejects RGBA), so encode an RGB copy.
                var rgb = WithoutAlpha(pixbuf);
                try
                {
                    var quality = GetQuality(parameters) ?? DefaultJpegQuality;
                    return SaveWithFallback(rgb, "jpeg", "quality", quality.ToString(Globalization.CultureInfo.InvariantCulture));
                }
                finally
                {
                    if (!ReferenceEquals(rgb, pixbuf))
                    {
                        rgb.Dispose();
                    }
                }

            case "tiff":
                // Uncompressed ("1"): the default compression names a codec the Gtk4 runtime's libtiff may lack.
                return SaveWithFallback(pixbuf, "tiff", "compression", "1");
            default:
                return pixbuf.SaveToBuffer("png");
        }
    }

    // Some savers (e.g. the glycin-based one) may reject an option: retry without it before giving up.
    private static byte[] SaveWithFallback(Gdk.Pixbuf pixbuf, string type, string option, string value)
    {
        try
        {
            return pixbuf.SaveToBuffer(type, new[] { option }, new[] { value });
        }
        catch (GLib.GException ex)
        {
            System.Diagnostics.GtkLogger.Debug($"Saving {type} with {option}={value} failed; retrying without options.", ex);
            return pixbuf.SaveToBuffer(type);
        }
    }

    private static int? GetQuality(EncoderParameters? parameters)
    {
        var list = parameters?.Param;
        if (list == null)
        {
            return null;
        }

        foreach (var parameter in list)
        {
            if (parameter != null && parameter.Encoder.Guid == Encoder.Quality.Guid)
            {
                var value = parameter.FirstIntegerValue();
                if (value.HasValue)
                {
                    return (int)Math.Max(0, Math.Min(100, value.Value));
                }
            }
        }

        return null;
    }

    /// <summary>Writes a single-image .ico holding the image as an embedded PNG (Vista+ icon format).</summary>
    private static byte[] EncodeIcon(Gdk.Pixbuf pixbuf)
    {
        var png = pixbuf.SaveToBuffer("png");
        var icon = new byte[22 + png.Length];
        icon[2] = 1;                                  // type: icon
        icon[4] = 1;                                  // one image
        icon[6] = (byte)(pixbuf.Width >= 256 ? 0 : pixbuf.Width);
        icon[7] = (byte)(pixbuf.Height >= 256 ? 0 : pixbuf.Height);
        icon[10] = 1;                                 // colour planes
        icon[12] = 32;                                // bits per pixel
        BitConverter.GetBytes(png.Length).CopyTo(icon, 14);
        BitConverter.GetBytes(22).CopyTo(icon, 18);   // image data offset
        png.CopyTo(icon, 22);
        return icon;
    }

    /// <summary>
    /// Writes a GIF89a. Images with at most 255 (256 when fully opaque) distinct colours keep them exactly;
    /// others are quantised to a 6x6x6 colour cube. Pixels with alpha below 128 become the transparent index.
    /// </summary>
    private static byte[] EncodeGif(Gdk.Pixbuf pixbuf)
    {
        var width = pixbuf.Width;
        var height = pixbuf.Height;
        var channels = pixbuf.NChannels;
        var rgba = new byte[width * height * 4];
        var row = new byte[width * channels];
        for (var y = 0; y < height; y++)
        {
            Marshal.Copy(pixbuf.Pixels + (y * pixbuf.Rowstride), row, 0, row.Length);
            for (var x = 0; x < width; x++)
            {
                var d = ((y * width) + x) * 4;
                rgba[d] = row[x * channels];
                rgba[d + 1] = row[(x * channels) + 1];
                rgba[d + 2] = row[(x * channels) + 2];
                rgba[d + 3] = channels >= 4 ? row[(x * channels) + 3] : (byte)255;
            }
        }

        var hasTransparency = false;
        var colours = new Dictionary<int, int>();
        var exact = true;
        for (var i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] < 128)
            {
                hasTransparency = true;
                continue;
            }

            var key = (rgba[i] << 16) | (rgba[i + 1] << 8) | rgba[i + 2];
            if (exact && !colours.ContainsKey(key))
            {
                colours[key] = colours.Count;
                exact = colours.Count <= (hasTransparency ? 255 : 256);
            }
        }

        // The transparent index is reserved after the colours were counted, so re-check the limit.
        if (exact && hasTransparency && colours.Count > 255)
        {
            exact = false;
        }

        var palette = new List<byte>();
        var indices = new byte[width * height];
        int transparentIndex = -1;
        if (exact)
        {
            var ordered = new int[colours.Count];
            foreach (var entry in colours)
            {
                ordered[entry.Value] = entry.Key;
            }

            foreach (var key in ordered)
            {
                palette.Add((byte)(key >> 16));
                palette.Add((byte)(key >> 8));
                palette.Add((byte)key);
            }

            if (hasTransparency)
            {
                transparentIndex = ordered.Length;
                palette.AddRange(new byte[3]);
            }

            for (var p = 0; p < indices.Length; p++)
            {
                var i = p * 4;
                indices[p] = rgba[i + 3] < 128
                    ? (byte)transparentIndex
                    : (byte)colours[(rgba[i] << 16) | (rgba[i + 1] << 8) | rgba[i + 2]];
            }
        }
        else
        {
            for (var level = 0; level < 216; level++)
            {
                palette.Add((byte)(level / 36 * 51));
                palette.Add((byte)(level / 6 % 6 * 51));
                palette.Add((byte)(level % 6 * 51));
            }

            if (hasTransparency)
            {
                transparentIndex = 216;
                palette.AddRange(new byte[3]);
            }

            for (var p = 0; p < indices.Length; p++)
            {
                var i = p * 4;
                indices[p] = rgba[i + 3] < 128
                    ? (byte)transparentIndex
                    : (byte)((((rgba[i] + 25) / 51) * 36) + (((rgba[i + 1] + 25) / 51) * 6) + ((rgba[i + 2] + 25) / 51));
            }
        }

        var colourCount = palette.Count / 3;
        var tableBits = 1;
        while ((1 << tableBits) < colourCount)
        {
            tableBits++;
        }

        palette.AddRange(new byte[((1 << tableBits) - colourCount) * 3]);

        var output = new List<byte>();
        output.AddRange(System.Text.Encoding.ASCII.GetBytes("GIF89a"));
        AddUInt16(output, width);
        AddUInt16(output, height);
        output.Add((byte)(0x80 | ((tableBits - 1) << 4) | (tableBits - 1)));
        output.Add(0);
        output.Add(0);
        output.AddRange(palette);

        if (transparentIndex >= 0)
        {
            output.AddRange(new byte[] { 0x21, 0xF9, 4, 0x01, 0, 0, (byte)transparentIndex, 0 });
        }

        output.Add(0x2C);
        AddUInt16(output, 0);
        AddUInt16(output, 0);
        AddUInt16(output, width);
        AddUInt16(output, height);
        output.Add(0);

        var minimumCodeSize = Math.Max(2, tableBits);
        output.Add((byte)minimumCodeSize);
        var compressed = LzwCompress(indices, minimumCodeSize);
        for (var offset = 0; offset < compressed.Length; offset += 255)
        {
            var length = Math.Min(255, compressed.Length - offset);
            output.Add((byte)length);
            for (var i = 0; i < length; i++)
            {
                output.Add(compressed[offset + i]);
            }
        }

        output.Add(0);
        output.Add(0x3B);
        return output.ToArray();
    }

    private static void AddUInt16(List<byte> output, int value)
    {
        output.Add((byte)(value & 0xFF));
        output.Add((byte)((value >> 8) & 0xFF));
    }

    /// <summary>Variable-width LZW as used by GIF (LSB-first bit packing, clear/end-of-information codes).</summary>
    private static byte[] LzwCompress(byte[] pixels, int minimumCodeSize)
    {
        var clear = 1 << minimumCodeSize;
        var end = clear + 1;
        var output = new List<byte>();
        var dictionary = new Dictionary<int, int>();
        var codeSize = minimumCodeSize + 1;
        var next = end + 1;
        var bitBuffer = 0;
        var bitCount = 0;

        void Write(int code)
        {
            bitBuffer |= code << bitCount;
            bitCount += codeSize;
            while (bitCount >= 8)
            {
                output.Add((byte)(bitBuffer & 0xFF));
                bitBuffer >>= 8;
                bitCount -= 8;
            }
        }

        Write(clear);
        if (pixels.Length == 0)
        {
            Write(end);
            if (bitCount > 0)
            {
                output.Add((byte)bitBuffer);
            }

            return output.ToArray();
        }

        var prefix = (int)pixels[0];
        for (var i = 1; i < pixels.Length; i++)
        {
            var value = pixels[i];
            var key = (prefix << 8) | value;
            if (dictionary.TryGetValue(key, out var code))
            {
                prefix = code;
                continue;
            }

            Write(prefix);
            if (next < 4096)
            {
                dictionary[key] = next;
                if (next == (1 << codeSize) && codeSize < 12)
                {
                    codeSize++;
                }

                next++;
            }
            else
            {
                Write(clear);
                dictionary.Clear();
                codeSize = minimumCodeSize + 1;
                next = end + 1;
            }

            prefix = value;
        }

        Write(prefix);
        if (next < 4096 && next == (1 << codeSize) && codeSize < 12)
        {
            codeSize++;
        }

        Write(end);
        if (bitCount > 0)
        {
            output.Add((byte)bitBuffer);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Returns <paramref name="pixbuf"/> unchanged when it has no alpha channel, otherwise a new RGB copy with
    /// the alpha channel dropped.
    /// </summary>
    /// <remarks>
    /// JPEG has no alpha. The classic gdk-pixbuf JPEG saver silently ignored it, but the glycin-based saver
    /// (gdk-pixbuf on Ubuntu 26.04+) rejects RGBA input with "The encoder or decoder for Jpeg does not support
    /// the color type Rgba8". Dropping alpha - rather than compositing onto a background - matches GDI+, which
    /// also just writes the RGB channels of a 32bpp ARGB bitmap when encoding JPEG.
    /// </remarks>
    internal static Gdk.Pixbuf WithoutAlpha(Gdk.Pixbuf pixbuf)
    {
        if (!pixbuf.HasAlpha)
        {
            return pixbuf;
        }

        var width = pixbuf.Width;
        var height = pixbuf.Height;
        var channels = pixbuf.NChannels;
        var srcStride = pixbuf.Rowstride;
        var rgb = new Gdk.Pixbuf(Gdk.Colorspace.Rgb, false, 8, width, height);
        var dstStride = rgb.Rowstride;

        // gdk-pixbuf does not pad the last row to the full rowstride, so copy row by row.
        var srcRow = new byte[width * channels];
        var dstRow = new byte[width * 3];
        for (var y = 0; y < height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixbuf.Pixels + y * srcStride, srcRow, 0, srcRow.Length);
            for (int x = 0, s = 0, d = 0; x < width; x++, s += channels, d += 3)
            {
                dstRow[d] = srcRow[s];
                dstRow[d + 1] = srcRow[s + 1];
                dstRow[d + 2] = srcRow[s + 2];
            }

            System.Runtime.InteropServices.Marshal.Copy(dstRow, 0, rgb.Pixels + y * dstStride, dstRow.Length);
        }

        return rgb;
    }
}
