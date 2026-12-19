using System.Runtime.InteropServices;

namespace System.Drawing;

/// <summary>
/// Display-level GTK initialization for the few drawing features that need a display (themed system icons).
/// Images, bitmaps and graphics only use gdk-pixbuf and Cairo, which need no initialization, so creating them
/// must never initialize GTK: on Windows <c>gtk_init</c> calls <c>OleInitialize</c>, which aborts the process
/// on any thread that is not an STA ("OleInitialize failed").
/// </summary>
internal static class GtkRuntime
{
    /// <summary>
    /// Initializes GTK when the current thread can host it and reports whether a default display exists.
    /// On Windows only an STA thread can; elsewhere any thread can.
    /// </summary>
    public static bool TryInitializeDisplay()
    {
        if (Gdk.Display.Default != null)
        {
            return true;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            && Threading.Thread.CurrentThread.GetApartmentState() != Threading.ApartmentState.STA)
        {
            return false;
        }

        Gtk.Application.Init();
        return Gdk.Display.Default != null;
    }
}
