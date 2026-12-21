using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Gtk.Windows.Forms.Dialogs;

/// <summary>One entry of a WinForms filter string: <c>Text files (*.txt)|*.txt;*.text</c>.</summary>
internal sealed class FileDialogFilterEntry
{
    public FileDialogFilterEntry(string name, string[] patterns)
    {
        Name = name;
        Patterns = patterns;
    }

    /// <summary>The text shown in the type list.</summary>
    public string Name { get; }

    /// <summary>The wildcard patterns, such as <c>*.txt</c>.</summary>
    public string[] Patterns { get; }

    /// <summary>
    /// The extension a file name gets added from this entry (<c>txt</c> for <c>*.txt</c>), or null when its
    /// first pattern has no concrete extension (<c>*.*</c>, <c>*</c>, <c>*.t?t</c>).
    /// </summary>
    public string? DefaultExtension
    {
        get
        {
            foreach (var pattern in Patterns)
            {
                var dot = pattern.LastIndexOf('.');
                if (dot < 0)
                {
                    continue;
                }

                var extension = pattern.Substring(dot + 1);
                if (extension.Length > 0 && extension.IndexOfAny(new[] { '*', '?' }) < 0)
                {
                    return extension;
                }

                return null;
            }

            return null;
        }
    }
}

/// <summary>
/// The platform-independent rules of the WinForms-style file dialogs: filters, wildcard matching, the
/// names typed in the file name box and the extension added to them.
/// </summary>
internal static class FileDialogLogic
{
    private static bool IsWindows => Path.DirectorySeparatorChar == '\\';

    private static StringComparison PathComparison =>
        IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>Parses a WinForms filter string; an empty or null filter gives no entries.</summary>
    public static IReadOnlyList<FileDialogFilterEntry> ParseFilter(string? filter)
    {
        var entries = new List<FileDialogFilterEntry>();
        if (string.IsNullOrEmpty(filter))
        {
            return entries;
        }

        var parts = filter!.Split('|');
        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            var patterns = parts[i + 1]
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToArray();
            entries.Add(new FileDialogFilterEntry(parts[i], patterns.Length == 0 ? new[] { "*.*" } : patterns));
        }

        return entries;
    }

    /// <summary>
    /// Whether a file name matches any of the patterns. As on Windows, <c>*.*</c> also matches a name
    /// without an extension, and the match ignores case.
    /// </summary>
    public static bool Matches(string fileName, IEnumerable<string> patterns)
    {
        foreach (var pattern in patterns)
        {
            if (pattern == "*" || pattern == "*.*")
            {
                return true;
            }

            if (WildcardToRegex(pattern).IsMatch(fileName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the text is a wildcard pattern (contains <c>*</c> or <c>?</c>).</summary>
    public static bool IsWildcard(string text) => text.IndexOfAny(new[] { '*', '?' }) >= 0;

    private static Regex WildcardToRegex(string pattern)
    {
        var builder = new StringBuilder("^");
        foreach (var c in pattern)
        {
            builder.Append(c switch
            {
                '*' => ".*",
                '?' => ".",
                _ => Regex.Escape(c.ToString())
            });
        }

        builder.Append('$');

        return new Regex(builder.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Splits the file name box into names: <c>"a.txt" "b.txt"</c> gives two names, an unquoted text one.
    /// </summary>
    public static IReadOnlyList<string> ParseFileNames(string? text)
    {
        var names = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return names;
        }

        var trimmed = text!.Trim();
        if (!trimmed.StartsWith("\"", StringComparison.Ordinal))
        {
            names.Add(trimmed);

            return names;
        }

        var i = 0;
        while (i < trimmed.Length)
        {
            if (trimmed[i] == '"')
            {
                var end = trimmed.IndexOf('"', i + 1);
                if (end < 0)
                {
                    end = trimmed.Length;
                }

                var name = trimmed.Substring(i + 1, end - i - 1);
                if (name.Length > 0)
                {
                    names.Add(name);
                }

                i = end + 1;
            }
            else if (char.IsWhiteSpace(trimmed[i]))
            {
                i++;
            }
            else
            {
                var end = trimmed.IndexOf(' ', i);
                if (end < 0)
                {
                    end = trimmed.Length;
                }

                names.Add(trimmed.Substring(i, end - i));
                i = end;
            }
        }

        return names;
    }

    /// <summary>Formats names for the file name box: one plain name, or several quoted.</summary>
    public static string FormatFileNames(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : string.Join(" ", names.Select(n => "\"" + n + "\""));

    /// <summary>
    /// Resolves a typed name against the current folder, expanding environment variables and <c>~</c>.
    /// </summary>
    public static string ResolvePath(string currentDirectory, string name)
    {
        var expanded = Environment.ExpandEnvironmentVariables(name.Trim());
        if (expanded == "~" || expanded.StartsWith("~/", StringComparison.Ordinal))
        {
            expanded = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + expanded.Substring(1);
        }

        try
        {
            return Path.GetFullPath(Path.IsPathRooted(expanded) ? expanded : Path.Combine(currentDirectory, expanded));
        }
        catch (Exception)
        {
            return Path.Combine(currentDirectory, expanded);
        }
    }

    /// <summary>
    /// Whether the last segment of the path is a valid file name; invalid characters or a trailing space or
    /// dot make it invalid, as Windows reports.
    /// </summary>
    public static bool IsValidFileName(string path)
    {
        var name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return false;
        }

        if (IsWindows)
        {
            if (name.EndsWith(" ", StringComparison.Ordinal) || name.EndsWith(".", StringComparison.Ordinal)
                || name.IndexOfAny(new[] { '<', '>', ':', '"', '|', '?', '*' }) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The extension to add to a name without one: the selected filter's first concrete extension, else
    /// <paramref name="defaultExt" />; null when neither gives one.
    /// </summary>
    public static string? GetExtensionToAdd(FileDialogFilterEntry? selectedFilter, string? defaultExt)
    {
        var fromFilter = selectedFilter?.DefaultExtension;
        if (!string.IsNullOrEmpty(fromFilter))
        {
            return fromFilter;
        }

        var ext = defaultExt?.Trim().TrimStart('*').TrimStart('.');

        return string.IsNullOrEmpty(ext) || IsWildcard(ext!) ? null : ext;
    }

    /// <summary>Appends <paramref name="extension" /> to a path without one.</summary>
    public static string AddExtension(string path, string? extension)
    {
        if (string.IsNullOrEmpty(extension) || Path.HasExtension(path))
        {
            return path;
        }

        return path.TrimEnd('.') + "." + extension;
    }

    /// <summary>Formats a size in kilobytes, rounded up, as Explorer does: <c>1 KB</c> for 1 byte.</summary>
    public static string FormatSize(long bytes)
    {
        var kilobytes = (bytes + 1023) / 1024;

        return kilobytes.ToString("N0", CultureInfo.CurrentCulture) + " KB";
    }

    /// <summary>Whether two paths name the same file system entry.</summary>
    public static bool SamePath(string? a, string? b) =>
        a != null && b != null
        && string.Equals(a.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            b.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), PathComparison);
}
