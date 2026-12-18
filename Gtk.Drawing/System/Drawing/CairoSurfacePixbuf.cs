namespace System.Drawing;

/// <summary>
/// Gtk 4 removed <c>gdk_pixbuf_get_from_surface</c> — the Gtk 3 <c>new Gdk.Pixbuf(surface, srcX, srcY,
/// width, height)</c> path this shim used to snapshot a Cairo surface into a <see cref="Gdk.Pixbuf" />.
/// This helper reproduces it by hand: it paints the requested region into a tightly-controlled ARGB32
/// image surface, then converts Cairo's <b>premultiplied, native-endian</b> ARGB (byte order B,G,R,A on
/// little-endian) into the pixbuf's <b>straight</b> RGBA. <see cref="ToSurface" /> does the reverse.
/// </summary>
internal static class CairoSurfacePixbuf
{
    /// <summary>
    /// Copies the pixels of <paramref name="pixbuf" /> (straight RGB/RGBA) into a new Cairo ARGB32 surface
    /// (premultiplied BGRA). The surface owns its memory, so no managed buffer has to stay pinned.
    /// </summary>
    public static unsafe Cairo.ImageSurface ToSurface(Gdk.Pixbuf pixbuf)
    {
        var width = pixbuf.Width;
        var height = pixbuf.Height;
        var surface = new Cairo.ImageSurface(Cairo.Format.Argb32, width, height);
        try
        {
            surface.Flush();
            var channels = pixbuf.NChannels;
            var srcStride = pixbuf.Rowstride;
            var dstStride = surface.Stride;
            var srcBase = (byte*)pixbuf.Pixels;
            var dstBase = (byte*)surface.DataPtr;
            for (var y = 0; y < height; y++)
            {
                var s = srcBase + ((long)y * srcStride);
                var d = (uint*)(dstBase + ((long)y * dstStride));
                if (channels >= 4)
                {
                    for (var x = 0; x < width; x++, s += 4)
                    {
                        uint a = s[3];
                        uint r = s[0], g = s[1], b = s[2];
                        if (a != 255)
                        {
                            r = ((r * a) + 127) / 255;
                            g = ((g * a) + 127) / 255;
                            b = ((b * a) + 127) / 255;
                        }

                        d[x] = (a << 24) | (r << 16) | (g << 8) | b;
                    }
                }
                else
                {
                    for (var x = 0; x < width; x++, s += channels)
                    {
                        d[x] = 0xFF000000u | ((uint)s[0] << 16) | ((uint)s[1] << 8) | s[2];
                    }
                }
            }

            surface.MarkDirty();
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    /// <summary>Snapshots a region of a Cairo surface into a straight-alpha RGBA <see cref="Gdk.Pixbuf" />.</summary>
    /// <param name="surface">The source Cairo surface.</param>
    /// <param name="srcX">Left of the region to copy, in <paramref name="surface" /> coordinates.</param>
    /// <param name="srcY">Top of the region to copy.</param>
    /// <param name="width">Region width in pixels.</param>
    /// <param name="height">Region height in pixels.</param>
    /// <returns>A newly allocated 8-bit-per-channel RGBA pixbuf of the requested size.</returns>
    public static unsafe Gdk.Pixbuf ToPixbuf(this Cairo.Surface surface, int srcX, int srcY, int width, int height)
    {
        // A whole ARGB32 image surface is already in the layout to convert: skip the copy.
        var direct = surface as Cairo.ImageSurface;
        var reuse = direct != null && srcX == 0 && srcY == 0 && direct.Width == width && direct.Height == height
            && direct.Format == Cairo.Format.Argb32;
        using var copy = reuse ? null : new Cairo.ImageSurface(Cairo.Format.Argb32, width, height);
        var img = reuse ? direct! : copy!;
        if (!reuse)
        {
            using var cr = new Cairo.Context(img);
            cr.SetSourceSurface(surface, -srcX, -srcY);
            cr.Paint();
        }

        img.Flush();

        var stride = img.Stride;
        var pixbuf = new Gdk.Pixbuf(Gdk.Colorspace.Rgb, true, 8, width, height);
        var rowstride = pixbuf.Rowstride;
        var srcBase = (byte*)img.DataPtr;          // premultiplied B,G,R,A
        var dstBase = (byte*)pixbuf.Pixels;         // straight R,G,B,A

        for (var y = 0; y < height; y++)
        {
            var s = srcBase + ((long)y * stride);
            var d = dstBase + ((long)y * rowstride);
            for (var x = 0; x < width; x++, s += 4, d += 4)
            {
                byte b = s[0], g = s[1], r = s[2], a = s[3];
                if (a != 0 && a != 255)
                {
                    r = (byte)(r * 255 / a);
                    g = (byte)(g * 255 / a);
                    b = (byte)(b * 255 / a);
                }

                d[0] = r;
                d[1] = g;
                d[2] = b;
                d[3] = a;
            }
        }

        return pixbuf;
    }
}
