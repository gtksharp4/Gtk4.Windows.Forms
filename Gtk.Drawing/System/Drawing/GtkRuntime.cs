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

    private static readonly object InitLock = new object();

    /// <summary>
    /// Initializes GTK once per process on a thread that can host it. On an STA thread, or off Windows, it runs
    /// on the calling thread. On a Windows thread that is not an STA (the multithreaded main thread of a console
    /// application, a thread-pool thread) it runs on a dedicated STA background thread that stays alive for the
    /// process and pumps its window messages: GDK creates a display-change and an IME window on the initializing
    /// thread, and a parked thread leaves their broadcast messages unanswered. Pixbufs and Cairo surfaces can be
    /// used from any thread afterwards; widgets still belong to an STA thread that runs the main loop.
    /// </summary>
    public static void EnsureInitialized()
    {
        if (Gdk.Display.Default != null)
        {
            return;
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            || Threading.Thread.CurrentThread.GetApartmentState() == Threading.ApartmentState.STA)
        {
            Gtk.Application.Init();
            return;
        }

        lock (InitLock)
        {
            if (Gdk.Display.Default != null)
            {
                return;
            }

            Exception? error = null;
            using var ready = new Threading.ManualResetEventSlim();
            var thread = new Threading.Thread(() =>
            {
                try
                {
                    Gtk.Application.Init();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                finally
                {
                    ready.Set();
                }

                if (error == null)
                {
                    PumpMessages();
                }
            })
            { IsBackground = true, Name = "GTK initialization" };
            thread.SetApartmentState(Threading.ApartmentState.STA);
            thread.Start();
            ready.Wait();
            if (error != null)
            {
                Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", EntryPoint = "GetMessageW")]
    private static extern int GetMessage(out Msg msg, IntPtr hwnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg msg);

    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static extern IntPtr DispatchMessage(ref Msg msg);

    private static void PumpMessages()
    {
        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }
}
