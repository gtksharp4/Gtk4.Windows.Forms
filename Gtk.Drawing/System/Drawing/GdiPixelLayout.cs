using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing;

/// <summary>
/// Converts between the straight RGBA(RGB) pixels of a <see cref="Gdk.Pixbuf"/> and the in-memory layouts GDI+
/// defines for <see cref="PixelFormat"/>: B,G,R(,A) byte order, rows padded to 4-byte boundaries, top-down.
/// </summary>
internal static class GdiPixelLayout
{
    /// <summary>Returns <c>true</c> when <c>LockBits</c> style access is implemented for the format.</summary>
    internal static bool IsSupported(PixelFormat format)
    {
        return format is PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb or PixelFormat.Format32bppRgb
            or PixelFormat.Format24bppRgb or PixelFormat.Format8bppIndexed or PixelFormat.Format1bppIndexed;
    }

    /// <summary>Maps <see cref="PixelFormat.Undefined"/> (an image with no GDI format) to 32bpp ARGB.</summary>
    internal static PixelFormat Normalize(PixelFormat format)
    {
        return format == PixelFormat.Undefined ? PixelFormat.Format32bppArgb : format;
    }

    /// <summary>Bits per pixel of a supported format.</summary>
    internal static int BitsPerPixel(PixelFormat format)
    {
        switch (format)
        {
            case PixelFormat.Format24bppRgb:
                return 24;
            case PixelFormat.Format8bppIndexed:
                return 8;
            case PixelFormat.Format1bppIndexed:
                return 1;
            default:
                return 32;
        }
    }

    /// <summary>Row size in bytes, padded to a multiple of four as GDI+ does.</summary>
    internal static int GetStride(int width, PixelFormat format)
    {
        return (((width * BitsPerPixel(format)) + 31) / 32) * 4;
    }

    /// <summary>Whether pixels of the format carry their own alpha.</summary>
    internal static bool HasAlpha(PixelFormat format)
    {
        return format is PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb or PixelFormat.Format16bppArgb1555
            or PixelFormat.Format64bppArgb or PixelFormat.Format64bppPArgb;
    }

    /// <summary>Whether the format stores palette indices.</summary>
    internal static bool IsIndexed(PixelFormat format)
    {
        return format is PixelFormat.Format8bppIndexed or PixelFormat.Format1bppIndexed or PixelFormat.Format4bppIndexed;
    }

    /// <summary>
    /// Creates the default palette: black and white for 1bpp, 256 grays for 8bpp (GDI+ uses a halftone palette for
    /// 8bpp; a gray ramp is deterministic and round-trips gray values exactly), empty otherwise.
    /// </summary>
    internal static ColorPalette CreateDefaultPalette(PixelFormat format)
    {
        ColorPalette palette;
        switch (format)
        {
            case PixelFormat.Format1bppIndexed:
                palette = new ColorPalette(2);
                palette.Entries[0] = Color.FromArgb(255, 0, 0, 0);
                palette.Entries[1] = Color.FromArgb(255, 255, 255, 255);
                break;
            case PixelFormat.Format8bppIndexed:
                palette = new ColorPalette(256);
                for (var i = 0; i < 256; i++)
                {
                    palette.Entries[i] = Color.FromArgb(255, i, i, i);
                }

                break;
            default:
                palette = new ColorPalette(0);
                break;
        }

        return palette;
    }

    /// <summary>
    /// Reads a rectangle of <paramref name="pixbuf"/> and writes it, in the layout of <paramref name="format"/>,
    /// to <paramref name="destination"/> (row <c>r</c> at <c>destination + r * stride</c>).
    /// </summary>
    internal static void Export(Gdk.Pixbuf pixbuf, Rectangle rect, PixelFormat format, ColorPalette? palette,
        IntPtr destination, int stride)
    {
        var channels = pixbuf.NChannels;
        var rowLength = Math.Abs(stride);
        var source = new byte[rect.Width * channels];
        var row = new byte[rowLength];
        var lookup = IsIndexed(format) ? new PaletteLookup(palette, format) : null;

        for (var r = 0; r < rect.Height; r++)
        {
            Marshal.Copy(pixbuf.Pixels + ((rect.Y + r) * pixbuf.Rowstride) + (rect.X * channels), source, 0, source.Length);
            Array.Clear(row, 0, row.Length);
            for (var x = 0; x < rect.Width; x++)
            {
                var s = x * channels;
                byte red = source[s];
                byte green = source[s + 1];
                byte blue = source[s + 2];
                byte alpha = channels >= 4 ? source[s + 3] : (byte)255;
                switch (format)
                {
                    case PixelFormat.Format32bppArgb:
                        WriteBgra(row, x * 4, blue, green, red, alpha);
                        break;
                    case PixelFormat.Format32bppPArgb:
                        WriteBgra(row, x * 4, Premultiply(blue, alpha), Premultiply(green, alpha), Premultiply(red, alpha), alpha);
                        break;
                    case PixelFormat.Format32bppRgb:
                        WriteBgra(row, x * 4, blue, green, red, 255);
                        break;
                    case PixelFormat.Format24bppRgb:
                        row[x * 3] = blue;
                        row[(x * 3) + 1] = green;
                        row[(x * 3) + 2] = red;
                        break;
                    case PixelFormat.Format8bppIndexed:
                        row[x] = lookup!.IndexOf(red, green, blue);
                        break;
                    case PixelFormat.Format1bppIndexed:
                        if (lookup!.IndexOf(red, green, blue) != 0)
                        {
                            row[x >> 3] |= (byte)(0x80 >> (x & 7));
                        }

                        break;
                }
            }

            Marshal.Copy(row, 0, destination + (r * stride), rowLength);
        }
    }

    /// <summary>
    /// Writes pixels laid out as <paramref name="format"/> at <paramref name="source"/> (row <c>r</c> at
    /// <c>source + r * stride</c>) into a rectangle of <paramref name="pixbuf"/>.
    /// </summary>
    internal static void Import(Gdk.Pixbuf pixbuf, Rectangle rect, PixelFormat format, ColorPalette? palette,
        IntPtr source, int stride)
    {
        var channels = pixbuf.NChannels;
        var row = new byte[Math.Abs(stride)];
        var target = new byte[rect.Width * channels];
        var entries = IsIndexed(format) ? PaletteEntries(palette, format) : null;

        for (var r = 0; r < rect.Height; r++)
        {
            Marshal.Copy(source + (r * stride), row, 0, row.Length);
            for (var x = 0; x < rect.Width; x++)
            {
                byte red, green, blue, alpha = 255;
                switch (format)
                {
                    case PixelFormat.Format32bppArgb:
                        blue = row[x * 4];
                        green = row[(x * 4) + 1];
                        red = row[(x * 4) + 2];
                        alpha = row[(x * 4) + 3];
                        break;
                    case PixelFormat.Format32bppPArgb:
                        alpha = row[(x * 4) + 3];
                        blue = Unpremultiply(row[x * 4], alpha);
                        green = Unpremultiply(row[(x * 4) + 1], alpha);
                        red = Unpremultiply(row[(x * 4) + 2], alpha);
                        break;
                    case PixelFormat.Format32bppRgb:
                        blue = row[x * 4];
                        green = row[(x * 4) + 1];
                        red = row[(x * 4) + 2];
                        break;
                    case PixelFormat.Format24bppRgb:
                        blue = row[x * 3];
                        green = row[(x * 3) + 1];
                        red = row[(x * 3) + 2];
                        break;
                    default:
                        var index = format == PixelFormat.Format8bppIndexed
                            ? row[x]
                            : (row[x >> 3] >> (7 - (x & 7))) & 1;
                        var color = index < entries!.Length ? entries[index] : Color.Black;
                        red = color.R;
                        green = color.G;
                        blue = color.B;
                        alpha = color.A;
                        break;
                }

                var t = x * channels;
                target[t] = red;
                target[t + 1] = green;
                target[t + 2] = blue;
                if (channels >= 4)
                {
                    target[t + 3] = alpha;
                }
            }

            Marshal.Copy(target, 0, pixbuf.Pixels + ((rect.Y + r) * pixbuf.Rowstride) + (rect.X * channels), target.Length);
        }
    }

    internal static byte Premultiply(byte value, byte alpha)
    {
        return (byte)(((value * alpha) + 127) / 255);
    }

    internal static byte Unpremultiply(byte value, byte alpha)
    {
        if (alpha == 0)
        {
            return 0;
        }

        return (byte)Math.Min(255, ((value * 255) + (alpha / 2)) / alpha);
    }

    private static void WriteBgra(byte[] row, int offset, byte blue, byte green, byte red, byte alpha)
    {
        row[offset] = blue;
        row[offset + 1] = green;
        row[offset + 2] = red;
        row[offset + 3] = alpha;
    }

    private static Color[] PaletteEntries(ColorPalette? palette, PixelFormat format)
    {
        const int minimum = 2;
        return palette != null && palette.Entries.Length >= minimum
            ? palette.Entries
            : CreateDefaultPalette(format).Entries;
    }

    /// <summary>Finds the palette index closest to an RGB colour (exact matches win, the lowest index on ties).</summary>
    private sealed class PaletteLookup
    {
        private readonly Color[] _entries;
        private readonly Dictionary<int, byte> _cache = new Dictionary<int, byte>();

        internal PaletteLookup(ColorPalette? palette, PixelFormat format)
        {
            _entries = PaletteEntries(palette, format);
            var limit = format == PixelFormat.Format1bppIndexed ? 2 : 256;
            if (_entries.Length > limit)
            {
                Array.Resize(ref _entries, limit);
            }
        }

        internal byte IndexOf(byte red, byte green, byte blue)
        {
            var key = (red << 16) | (green << 8) | blue;
            if (_cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var best = 0;
            var bestDistance = int.MaxValue;
            for (var i = 0; i < _entries.Length; i++)
            {
                var dr = _entries[i].R - red;
                var dg = _entries[i].G - green;
                var db = _entries[i].B - blue;
                var distance = (dr * dr) + (dg * dg) + (db * db);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                    if (distance == 0)
                    {
                        break;
                    }
                }
            }

            _cache[key] = (byte)best;
            return (byte)best;
        }
    }
}
