using System.Reflection;
using System.Xml;

namespace Gtk.Windows.Forms.Dialogs;

/// <summary>
/// Chooses between the WinForms-style file dialogs and the native GTK file chooser.
/// </summary>
/// <remarks>
/// The GTK chooser is used when the <c>UseGtkCommonDialog</c> environment variable, or else the
/// <c>UseGtkCommonDialog</c> appSetting of the application's configuration file, is <c>true</c>, <c>1</c>,
/// <c>yes</c> or <c>on</c>. Anything else, including an empty or missing value, selects the WinForms-style
/// dialogs. A non-empty environment variable takes precedence over the appSetting.
/// </remarks>
internal static class CommonDialogSettings
{
    /// <summary>The name of the environment variable and of the appSetting.</summary>
    internal const string SettingName = "UseGtkCommonDialog";

    private static string? s_appSetting;
    private static bool s_appSettingRead;

    /// <summary>Gets whether the file dialogs use the native GTK file chooser.</summary>
    internal static bool UseGtkCommonDialog => Resolve(Environment.GetEnvironmentVariable(SettingName), ReadAppSetting);

    /// <summary>
    /// Resolves the switch from the environment variable value and, when that is empty, the appSetting.
    /// </summary>
    internal static bool Resolve(string? environmentValue, Func<string?> appSetting)
    {
        var value = string.IsNullOrWhiteSpace(environmentValue) ? appSetting() : environmentValue;

        return IsEnabled(value);
    }

    /// <summary>Whether a setting value turns the GTK chooser on.</summary>
    internal static bool IsEnabled(string? value)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "true":
            case "1":
            case "yes":
            case "on":
                return true;
            default:
                return false;
        }
    }

    private static string? ReadAppSetting()
    {
        if (!s_appSettingRead)
        {
            s_appSetting = ReadFromConfigurationManager(out var available)
                ?? (available ? null : ReadFromConfigFile(GetConfigFilePath()));
            s_appSettingRead = true;
        }

        return s_appSetting;
    }

    /// <summary>
    /// Reads the appSetting through System.Configuration when the application has it loaded (always on .NET
    /// Framework; on .NET when it references System.Configuration.ConfigurationManager), so external
    /// <c>file=</c> sections and machine configuration are honoured. The library does not reference it.
    /// </summary>
    private static string? ReadFromConfigurationManager(out bool available)
    {
        available = false;
        try
        {
            var type = Type.GetType("System.Configuration.ConfigurationManager, System.Configuration.ConfigurationManager", false)
                ?? Type.GetType("System.Configuration.ConfigurationManager, System.Configuration, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false);
            var settings = type?.GetProperty("AppSettings", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                as System.Collections.Specialized.NameValueCollection;
            if (settings == null)
            {
                return null;
            }

            available = true;

            return settings[SettingName];
        }
        catch (Exception ex)
        {
            System.Diagnostics.GtkLogger.Debug("UseGtkCommonDialog: ConfigurationManager unavailable: " + ex.Message);

            return null;
        }
    }

    /// <summary>
    /// The application's configuration file: <c>app.dll.config</c> on .NET, <c>app.exe.config</c> on .NET Framework.
    /// </summary>
    private static string? GetConfigFilePath()
    {
        try
        {
            var location = Assembly.GetEntryAssembly()?.Location;

            return string.IsNullOrEmpty(location) ? null : location + ".config";
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Reads the appSetting from a configuration file, applying its add/remove/clear entries in order.</summary>
    internal static string? ReadFromConfigFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(path!, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
            {
                document.Load(reader);
            }

            string? value = null;
            var entries = document.SelectNodes("/configuration/appSettings/*");
            if (entries == null)
            {
                return null;
            }

            foreach (XmlNode entry in entries)
            {
                var key = entry.Attributes?["key"]?.Value;
                switch (entry.Name)
                {
                    case "add" when string.Equals(key, SettingName, StringComparison.OrdinalIgnoreCase):
                        value = entry.Attributes?["value"]?.Value;
                        break;
                    case "remove" when string.Equals(key, SettingName, StringComparison.OrdinalIgnoreCase):
                    case "clear":
                        value = null;
                        break;
                }
            }

            return value;
        }
        catch (Exception ex)
        {
            System.Diagnostics.GtkLogger.Debug("UseGtkCommonDialog: cannot read " + path + ": " + ex.Message);

            return null;
        }
    }
}
