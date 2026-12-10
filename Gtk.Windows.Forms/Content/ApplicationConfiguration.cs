// Stands in for the ApplicationConfiguration class that the WindowsDesktop SDK source-generates when
// UseWindowsForms is true. The Gtk conversion removes UseWindowsForms, so without this file the
// `ApplicationConfiguration.Initialize()` call in the WinForms project template no longer compiles.
// It is in the global namespace so that a call from any namespace resolves to it.

/// <summary>
/// Bootstraps the application, in place of the class the WindowsDesktop SDK generates.
/// </summary>
internal static partial class ApplicationConfiguration
{
    /// <summary>
    /// Applies the default application configuration: visual styles, GDI+ text rendering off
    /// and system-aware high DPI mode.
    /// </summary>
    public static void Initialize()
    {
        global::System.Windows.Forms.Application.EnableVisualStyles();
        global::System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        global::System.Windows.Forms.Application.SetHighDpiMode(global::System.Windows.Forms.HighDpiMode.SystemAware);
    }
}
