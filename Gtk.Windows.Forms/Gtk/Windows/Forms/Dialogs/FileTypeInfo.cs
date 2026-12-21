using System.Runtime.InteropServices;
using System.Text;
using Gtk.Windows.Forms.Controls.ControlBase;

namespace Gtk.Windows.Forms.Dialogs;

/// <summary>
/// The type description and icon of a file. On Windows the description is the shell's own ("Text
/// Document"), elsewhere GIO's from shared-mime-info; the icon follows the MIME type. Cached per extension.
/// </summary>
internal static class FileTypeInfo
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr d_g_content_type_guess(byte[] filename, IntPtr data, UIntPtr dataSize, IntPtr uncertain);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr d_g_content_type_string(IntPtr type);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void d_g_free(IntPtr mem);

    private static readonly Dictionary<string, (string Description, string Icon)> s_cache = new(StringComparer.OrdinalIgnoreCase);
    private static bool s_loaded;
    private static d_g_content_type_guess? s_guess;
    private static d_g_content_type_string? s_description;
    private static d_g_content_type_string? s_iconName;
    private static d_g_content_type_string? s_mimeType;
    private static d_g_free? s_free;

    private const int AssocStrFriendlyDocName = 3;
    private const int AssocFInitIgnoreUnknown = 0x400;

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, EntryPoint = "AssocQueryStringW")]
    private static extern int AssocQueryString(int flags, int str, string assoc, string? extra, StringBuilder? output, ref uint outputLength);

    private static readonly Dictionary<string, string> s_iconsByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".zip"] = "package-x-generic", [".7z"] = "package-x-generic", [".rar"] = "package-x-generic",
        [".tar"] = "package-x-generic", [".gz"] = "package-x-generic", [".tgz"] = "package-x-generic",
        [".bz2"] = "package-x-generic", [".xz"] = "package-x-generic", [".cab"] = "package-x-generic",
        [".nupkg"] = "package-x-generic",
        [".exe"] = "application-x-executable", [".msi"] = "application-x-executable", [".com"] = "application-x-executable",
        [".bat"] = "text-x-script", [".cmd"] = "text-x-script", [".ps1"] = "text-x-script", [".sh"] = "text-x-script",
        [".py"] = "text-x-script", [".js"] = "text-x-script",
        [".dll"] = "application-x-sharedlib", [".so"] = "application-x-sharedlib", [".dylib"] = "application-x-sharedlib",
        [".doc"] = "x-office-document", [".docx"] = "x-office-document", [".odt"] = "x-office-document",
        [".rtf"] = "x-office-document", [".pdf"] = "x-office-document",
        [".xls"] = "x-office-spreadsheet", [".xlsx"] = "x-office-spreadsheet", [".ods"] = "x-office-spreadsheet",
        [".csv"] = "x-office-spreadsheet",
        [".ppt"] = "x-office-presentation", [".pptx"] = "x-office-presentation", [".odp"] = "x-office-presentation",
        [".htm"] = "text-html", [".html"] = "text-html",
        [".ttf"] = "font-x-generic", [".otf"] = "font-x-generic", [".woff"] = "font-x-generic",
        [".cer"] = "application-certificate", [".crt"] = "application-certificate", [".pfx"] = "application-certificate"
    };

    /// <summary>Gets the type description and themed icon name of a file.</summary>
    /// <param name="fileName">The file name; only its extension is looked at.</param>
    /// <param name="hasIcon">Whether the icon theme has an icon, used to fall back to a generic one.</param>
    public static (string Description, string Icon) Get(string fileName, Func<string, bool> hasIcon)
    {
        var extension = Path.GetExtension(fileName);
        if (s_cache.TryGetValue(extension, out var cached))
        {
            return cached;
        }

        var description = FallbackDescription(extension);
        var shellDescription = extension.Length > 0 ? ShellDescription(extension) : null;
        var icon = s_iconsByExtension.TryGetValue(extension, out var known) && hasIcon(known) ? known : "text-x-generic";
        var iconFound = icon != "text-x-generic";
        if (extension.Length > 0 && Load())
        {
            var type = IntPtr.Zero;
            try
            {
                type = s_guess!(ToUtf8("file" + extension), IntPtr.Zero, UIntPtr.Zero, IntPtr.Zero);
                if (type != IntPtr.Zero)
                {
                    var text = TakeString(s_description!(type));
                    // Win32 GIO answers with the bare extension when the registry has no description.
                    if (!string.IsNullOrWhiteSpace(text) && !text!.StartsWith(".", StringComparison.Ordinal)
                        && !text.Equals(extension, StringComparison.OrdinalIgnoreCase))
                    {
                        description = text;
                    }

                    if (!iconFound)
                    {
                        var name = TakeString(s_iconName!(type));
                        if (!string.IsNullOrEmpty(name) && name != "text-x-generic" && hasIcon(name!))
                        {
                            icon = name!;
                            iconFound = true;
                        }
                    }

                    if (!iconFound && s_mimeType != null && IconForMimeType(TakeString(s_mimeType(type))) is { } byMime && hasIcon(byMime))
                    {
                        icon = byMime;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.GtkLogger.Debug("FileTypeInfo: " + ex.Message);
            }
            finally
            {
                if (type != IntPtr.Zero)
                {
                    s_free!(type);
                }
            }
        }

        var result = (shellDescription ?? description, icon);
        s_cache[extension] = result;

        return result;
    }

    /// <summary>The generic icon for a MIME type's top-level kind, or null.</summary>
    internal static string? IconForMimeType(string? mimeType)
    {
        var kind = mimeType?.Split('/')[0];

        return kind switch
        {
            "image" => "image-x-generic",
            "audio" => "audio-x-generic",
            "video" => "video-x-generic",
            "font" => "font-x-generic",
            "text" => "text-x-generic",
            _ => null
        };
    }

    /// <summary>Explorer's type name for an extension (Windows only), or null.</summary>
    private static string? ShellDescription(string extension)
    {
        if (Path.DirectorySeparatorChar != '\\')
        {
            return null;
        }

        try
        {
            uint length = 260;
            var buffer = new StringBuilder((int)length);
            var result = AssocQueryString(AssocFInitIgnoreUnknown, AssocStrFriendlyDocName, extension, null, buffer, ref length);

            return result == 0 && buffer.Length > 0 ? buffer.ToString() : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Explorer's description for a type it does not know: <c>TXT File</c>, or <c>File</c>.</summary>
    internal static string FallbackDescription(string extension) =>
        extension.Length > 1
            ? string.Format(System.Properties.Resources.FileDialog_Type_File, extension.Substring(1).ToUpperInvariant())
            : System.Properties.Resources.FileDialog_Type_Generic;

    private static bool Load()
    {
        if (s_loaded)
        {
            return s_guess != null && s_description != null && s_iconName != null && s_free != null;
        }

        s_loaded = true;
        try
        {
            var gio = GLibrary.Load(Library.Gio);
            var glib = GLibrary.Load(Library.GLib);
            if (gio == IntPtr.Zero || glib == IntPtr.Zero)
            {
                return false;
            }

            s_guess = FuncLoader.LoadFunction<d_g_content_type_guess>(FuncLoader.GetProcAddress(gio, "g_content_type_guess"));
            s_description = FuncLoader.LoadFunction<d_g_content_type_string>(FuncLoader.GetProcAddress(gio, "g_content_type_get_description"));
            s_iconName = FuncLoader.LoadFunction<d_g_content_type_string>(FuncLoader.GetProcAddress(gio, "g_content_type_get_generic_icon_name"));
            s_mimeType = FuncLoader.LoadFunction<d_g_content_type_string>(FuncLoader.GetProcAddress(gio, "g_content_type_get_mime_type"));
            s_free = FuncLoader.LoadFunction<d_g_free>(FuncLoader.GetProcAddress(glib, "g_free"));
        }
        catch (Exception ex)
        {
            System.Diagnostics.GtkLogger.Debug("FileTypeInfo: GIO content types unavailable: " + ex.Message);
        }

        return s_guess != null && s_description != null && s_iconName != null && s_free != null;
    }

    private static byte[] ToUtf8(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Array.Resize(ref bytes, bytes.Length + 1);

        return bytes;
    }

    /// <summary>Reads a UTF-8 string GLib allocated and frees it.</summary>
    private static string? TakeString(IntPtr native)
    {
        if (native == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var length = 0;
            while (Marshal.ReadByte(native, length) != 0)
            {
                length++;
            }

            var bytes = new byte[length];
            Marshal.Copy(native, bytes, 0, length);

            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            s_free!(native);
        }
    }
}
