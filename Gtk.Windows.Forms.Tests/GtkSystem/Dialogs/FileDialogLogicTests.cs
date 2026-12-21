using Gtk.Windows.Forms.Dialogs;

namespace Gtk.Dialogs;

/// <summary>The platform-independent rules of the WinForms-style file dialogs.</summary>
public class FileDialogLogicTests
{
    [Fact]
    public void ParseFilter_SplitsNamesAndPatterns()
    {
        var entries = FileDialogLogic.ParseFilter("Text files (*.txt)|*.txt; *.text|All files (*.*)|*.*");

        Assert.Equal(2, entries.Count);
        Assert.Equal("Text files (*.txt)", entries[0].Name);
        Assert.Equal(new[] { "*.txt", "*.text" }, entries[0].Patterns);
        Assert.Equal(new[] { "*.*" }, entries[1].Patterns);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ParseFilter_Empty_GivesNoEntries(string? filter)
    {
        Assert.Empty(FileDialogLogic.ParseFilter(filter));
    }

    [Theory]
    [InlineData("*.txt", "txt")]
    [InlineData("*.tar.gz", "gz")]
    [InlineData("*.*", null)]
    [InlineData("*", null)]
    [InlineData("*.t?t", null)]
    public void DefaultExtension_IsTheFirstConcreteExtension(string pattern, string? expected)
    {
        var entry = new FileDialogFilterEntry("x", new[] { pattern });

        Assert.Equal(expected, entry.DefaultExtension);
    }

    [Theory]
    [InlineData("readme.TXT", "*.txt", true)]
    [InlineData("readme.md", "*.txt", false)]
    [InlineData("Makefile", "*.*", true)]
    [InlineData("data1.csv", "data?.csv", true)]
    [InlineData("data10.csv", "data?.csv", false)]
    [InlineData("a.b(c).txt", "a.b(c).*", true)]
    public void Matches_FollowsWindowsWildcards(string name, string pattern, bool expected)
    {
        Assert.Equal(expected, FileDialogLogic.Matches(name, new[] { pattern }));
    }

    [Fact]
    public void ParseFileNames_SingleUnquotedName_KeepsSpaces()
    {
        Assert.Equal(new[] { "my file.txt" }, FileDialogLogic.ParseFileNames("  my file.txt "));
    }

    [Fact]
    public void ParseFileNames_QuotedNames_GivesEachName()
    {
        Assert.Equal(new[] { "a b.txt", "c.txt" }, FileDialogLogic.ParseFileNames("\"a b.txt\" \"c.txt\""));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void ParseFileNames_Blank_GivesNone(string? text)
    {
        Assert.Empty(FileDialogLogic.ParseFileNames(text));
    }

    [Fact]
    public void FormatFileNames_QuotesOnlySeveralNames()
    {
        Assert.Equal("a.txt", FileDialogLogic.FormatFileNames(new[] { "a.txt" }));
        Assert.Equal("\"a.txt\" \"b.txt\"", FileDialogLogic.FormatFileNames(new[] { "a.txt", "b.txt" }));
    }

    [Fact]
    public void GetExtensionToAdd_PrefersTheSelectedFilter()
    {
        var filter = new FileDialogFilterEntry("Text", new[] { "*.txt" });

        Assert.Equal("txt", FileDialogLogic.GetExtensionToAdd(filter, "md"));
    }

    [Fact]
    public void GetExtensionToAdd_FallsBackToDefaultExt()
    {
        var all = new FileDialogFilterEntry("All", new[] { "*.*" });

        Assert.Equal("md", FileDialogLogic.GetExtensionToAdd(all, ".md"));
        Assert.Null(FileDialogLogic.GetExtensionToAdd(all, null));
        Assert.Null(FileDialogLogic.GetExtensionToAdd(null, "*.*"));
    }

    [Fact]
    public void AddExtension_OnlyWhenThereIsNone()
    {
        Assert.Equal("report.txt", FileDialogLogic.AddExtension("report", "txt"));
        Assert.Equal("report.md", FileDialogLogic.AddExtension("report.md", "txt"));
        Assert.Equal("report", FileDialogLogic.AddExtension("report", null));
    }

    [Theory]
    [InlineData(0L, "0 KB")]
    [InlineData(1L, "1 KB")]
    [InlineData(1024L, "1 KB")]
    [InlineData(1025L, "2 KB")]
    public void FormatSize_RoundsUpToKilobytes(long bytes, string expected)
    {
        var culture = global::System.Globalization.CultureInfo.CurrentCulture;
        global::System.Globalization.CultureInfo.CurrentCulture = global::System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            Assert.Equal(expected, FileDialogLogic.FormatSize(bytes));
        }
        finally
        {
            global::System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void IsValidFileName_RejectsInvalidCharacters()
    {
        Assert.True(FileDialogLogic.IsValidFileName(Path.Combine(Path.GetTempPath(), "ok.txt")));
        Assert.False(FileDialogLogic.IsValidFileName(Path.Combine(Path.GetTempPath(), "bad\0name.txt")));
        if (OperatingSystem.IsWindows())
        {
            Assert.False(FileDialogLogic.IsValidFileName(Path.Combine(Path.GetTempPath(), "bad|name.txt")));
            Assert.False(FileDialogLogic.IsValidFileName(Path.Combine(Path.GetTempPath(), "trailing.")));
        }
    }

    [Fact]
    public void NaturalCompare_OrdersNumbersByValue()
    {
        var names = new List<string> { "file10.txt", "file2.txt", "File1.txt" };

        names.Sort(FileDialogWindow.NaturalCompare);

        Assert.Equal(new[] { "File1.txt", "file2.txt", "file10.txt" }, names);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData(" TRUE ", true)]
    [InlineData("1", true)]
    [InlineData("yes", true)]
    [InlineData("on", true)]
    [InlineData("false", false)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsEnabled_AcceptsTheUsualTrueValues(string? value, bool expected)
    {
        Assert.Equal(expected, CommonDialogSettings.IsEnabled(value));
    }

    [Fact]
    public void Resolve_EnvironmentVariableWinsOverAppSetting()
    {
        Assert.True(CommonDialogSettings.Resolve("true", () => "false"));
        Assert.False(CommonDialogSettings.Resolve("false", () => "true"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Resolve_EmptyEnvironmentVariable_UsesAppSetting(string? environment)
    {
        Assert.True(CommonDialogSettings.Resolve(environment, () => "true"));
        Assert.False(CommonDialogSettings.Resolve(environment, () => null));
        Assert.False(CommonDialogSettings.Resolve(environment, () => string.Empty));
    }

    [Fact]
    public void ReadFromConfigFile_ReadsTheAppSetting()
    {
        var path = WriteConfig("""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <appSettings>
                <add key="Other" value="x" />
                <add key="UseGtkCommonDialog" value="true" />
              </appSettings>
            </configuration>
            """);
        try
        {
            Assert.Equal("true", CommonDialogSettings.ReadFromConfigFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadFromConfigFile_HonoursRemoveAndClear()
    {
        var path = WriteConfig("""
            <configuration>
              <appSettings>
                <add key="UseGtkCommonDialog" value="true" />
                <clear />
              </appSettings>
            </configuration>
            """);
        try
        {
            Assert.Null(CommonDialogSettings.ReadFromConfigFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadFromConfigFile_MissingOrInvalidFile_GivesNull()
    {
        Assert.Null(CommonDialogSettings.ReadFromConfigFile(null));
        Assert.Null(CommonDialogSettings.ReadFromConfigFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".config")));
        var path = WriteConfig("<configuration><appSettings>");
        try
        {
            Assert.Null(CommonDialogSettings.ReadFromConfigFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteConfig(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".config");
        File.WriteAllText(path, content);

        return path;
    }
}
