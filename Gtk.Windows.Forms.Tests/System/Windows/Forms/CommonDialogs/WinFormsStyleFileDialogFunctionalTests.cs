using System.ComponentModel;
using Gtk.Windows.Forms.Dialogs;

namespace System.Windows.Forms.CommonDialogs;

/// <summary>
/// Drives the WinForms-style Open, Save and folder dialogs (used when <c>UseGtkCommonDialog</c> is not set)
/// the way a user would: typing in the file name box, choosing a type, answering prompts.
/// </summary>
[Collection("NonParallelCollection")]
public sealed class WinFormsStyleFileDialogFunctionalTests : IDisposable
{
    private readonly string _root;
    private readonly string? _previousSetting;

    public WinFormsStyleFileDialogFunctionalTests()
    {
        _previousSetting = Environment.GetEnvironmentVariable(CommonDialogSettings.SettingName);
        // "false" decides the switch without falling back to the test host's configuration file.
        Environment.SetEnvironmentVariable(CommonDialogSettings.SettingName, "false");
        _ = new Form(); // initialises GTK
        _root = Path.Combine(Path.GetTempPath(), "WinFormsStyleFileDialog_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "sub"));
        File.WriteAllText(Path.Combine(_root, "a.txt"), "a");
        File.WriteAllText(Path.Combine(_root, "b.md"), "b");
        File.WriteAllText(Path.Combine(_root, "sub", "c.txt"), "c");
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(CommonDialogSettings.SettingName, _previousSetting);
        try
        {
            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Open_TypedExistingName_ReturnsOkWithFullPath()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "a.txt";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(Path.Combine(_root, "a.txt"), dialog.FileName);
        Assert.Equal(new[] { Path.Combine(_root, "a.txt") }, dialog.FileNames);
    }

    [Fact]
    public void Open_ListsFoldersAndTheFilesOfTheSelectedType()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, Filter = "Text|*.txt|Markdown|*.md", FilterIndex = 1 };
        IReadOnlyList<string>? listed = null;

        Run(dialog, window =>
        {
            listed = window.ListedNames;
            window.CancelClicked();
        });

        Assert.Equal(new[] { "sub", "a.txt" }, listed);
    }

    [Fact]
    public void Open_ChangingTheType_RefiltersAndIsReturnedAsFilterIndex()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, Filter = "Text|*.txt|Markdown|*.md", FilterIndex = 1 };
        IReadOnlyList<string>? listed = null;

        var result = Run(dialog, window =>
        {
            window.SelectFilter(1);
            listed = window.ListedNames;
            window.FileNameEntry.Text = "b.md";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(new[] { "sub", "b.md" }, listed);
        Assert.Equal(2, dialog.FilterIndex);
    }

    [Fact]
    public void Open_MissingFile_WarnsAndStaysOpen()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };
        var messages = new List<string>();

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "missing.txt";
            window.AcceptClicked();
            Assert.True(window.IsVisible, "The dialog closed on a file that does not exist.");
            window.CancelClicked();
        }, messages);

        Assert.Equal(DialogResult.Cancel, result);
        Assert.Single(messages);
        Assert.Contains("missing.txt", messages[0]);
        Assert.Null(dialog.FileName);
    }

    [Fact]
    public void Open_CheckFileExistsOff_AcceptsAMissingFile()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, CheckFileExists = false };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "new.txt";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(Path.Combine(_root, "new.txt"), dialog.FileName);
    }

    [Fact]
    public void Open_NameWithoutExtension_GetsTheTypeExtension()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, Filter = "Text|*.txt" };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "a";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(Path.Combine(_root, "a.txt"), dialog.FileName);
    }

    [Fact]
    public void Open_Multiselect_ReturnsEveryQuotedName()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, Multiselect = true };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "\"a.txt\" \"b.md\"";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(new[] { Path.Combine(_root, "a.txt"), Path.Combine(_root, "b.md") }, dialog.FileNames);
        Assert.Equal(new[] { "a.txt", "b.md" }, dialog.SafeFileNames);
    }

    [Fact]
    public void Open_TypedFolderName_NavigatesIntoIt()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };
        string? directory = null;
        string? text = null;
        IReadOnlyList<string>? listed = null;

        Run(dialog, window =>
        {
            window.FileNameEntry.Text = "sub";
            window.AcceptClicked();
            directory = window.CurrentDirectory;
            text = window.FileNameEntry.Text;
            listed = window.ListedNames;
            window.CancelClicked();
        });

        Assert.Equal(Path.Combine(_root, "sub"), directory);
        Assert.Equal(string.Empty, text);
        Assert.Equal(new[] { "c.txt" }, listed);
    }

    [Fact]
    public void Open_TypedWildcard_FiltersTheList()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };
        IReadOnlyList<string>? listed = null;

        Run(dialog, window =>
        {
            window.FileNameEntry.Text = "*.md";
            window.AcceptClicked();
            listed = window.ListedNames;
            window.CancelClicked();
        });

        Assert.Equal(new[] { "sub", "b.md" }, listed);
    }

    [Fact]
    public void Open_GoUp_ShowsTheParentFolder()
    {
        var dialog = new OpenFileDialog { InitialDirectory = Path.Combine(_root, "sub") };
        string? directory = null;

        Run(dialog, window =>
        {
            window.GoUp();
            directory = window.CurrentDirectory;
            window.CancelClicked();
        });

        Assert.Equal(_root, directory);
    }

    [Fact]
    public void Open_FileOkCancelled_KeepsTheDialogOpenAndTheOldName()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, FileName = "previous" };
        var fileOkCalls = 0;
        string? nameDuringFileOk = null;
        dialog.FileOk += (_, e) =>
        {
            fileOkCalls++;
            nameDuringFileOk = dialog.FileName;
            e.Cancel = true;
        };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "a.txt";
            window.AcceptClicked();
            Assert.True(window.IsVisible, "A cancelled FileOk closed the dialog.");
            window.CancelClicked();
        });

        Assert.Equal(DialogResult.Cancel, result);
        Assert.Equal(1, fileOkCalls);
        Assert.Equal(Path.Combine(_root, "a.txt"), nameDuringFileOk);
        Assert.Equal("previous", dialog.FileName);
    }

    [Fact]
    public void Open_ShowReadOnly_ReturnsTheCheckBox()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, ShowReadOnly = true, ReadOnlyChecked = true };

        var result = Run(dialog, window =>
        {
            Assert.True(window.ReadOnlyChecked);
            window.FileNameEntry.Text = "a.txt";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.True(dialog.ReadOnlyChecked);
    }

    [Fact]
    public void Open_DefaultTitle_IsOpen()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };
        string? title = null;

        Run(dialog, window =>
        {
            title = window.Title;
            window.CancelClicked();
        });

        Assert.Equal(FileDialogWindow.DefaultTitle(FileDialogMode.Open), title);
    }

    [Fact]
    public void Save_NewName_GetsTheTypeExtension()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root, Filter = "Text|*.txt|All|*.*" };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "report";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(Path.Combine(_root, "report.txt"), dialog.FileName);
        Assert.False(File.Exists(dialog.FileName), "The dialog itself must not create the file.");
    }

    [Fact]
    public void Save_AllFilesType_UsesDefaultExt()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root, Filter = "All|*.*", DefaultExt = "log" };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "trace";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(Path.Combine(_root, "trace.log"), dialog.FileName);
    }

    [Fact]
    public void Save_ChangingTheType_ChangesTheTypedExtension()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root, Filter = "Text|*.txt|Markdown|*.md", FileName = "notes.txt" };
        string? text = null;

        Run(dialog, window =>
        {
            window.SelectFilter(1);
            text = window.FileNameEntry.Text;
            window.CancelClicked();
        });

        Assert.Equal("notes.md", text);
    }

    [Fact]
    public void Save_ExistingFile_AnsweringNo_KeepsTheDialogOpen()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root };
        var messages = new List<string>();

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "a.txt";
            window.AcceptClicked();
            Assert.True(window.IsVisible, "Answering No to the replace prompt closed the dialog.");
            window.CancelClicked();
        }, messages, answerYes: false);

        Assert.Equal(DialogResult.Cancel, result);
        Assert.Single(messages);
        Assert.Contains("a.txt", messages[0]);
    }

    [Fact]
    public void Save_ExistingFile_AnsweringYes_Accepts()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root };
        var messages = new List<string>();

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "a.txt";
            window.AcceptClicked();
        }, messages, answerYes: true);

        Assert.Equal(DialogResult.OK, result);
        Assert.Single(messages);
        Assert.Equal(Path.Combine(_root, "a.txt"), dialog.FileName);
    }

    [Fact]
    public void Save_OverwritePromptOff_DoesNotAsk()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root, OverwritePrompt = false };
        var messages = new List<string>();

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "a.txt";
            window.AcceptClicked();
        }, messages);

        Assert.Equal(DialogResult.OK, result);
        Assert.Empty(messages);
    }

    [Fact]
    public void Save_CreatePrompt_AsksForANewFile()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root, CreatePrompt = true };
        var messages = new List<string>();

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "new.txt";
            window.AcceptClicked();
        }, messages, answerYes: true);

        Assert.Equal(DialogResult.OK, result);
        Assert.Single(messages);
        Assert.Contains("new.txt", messages[0]);
    }

    [Fact]
    public void Save_MissingFolder_WarnsAndStaysOpen()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root };
        var messages = new List<string>();

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = Path.Combine("nowhere", "x.txt");
            window.AcceptClicked();
            Assert.True(window.IsVisible);
            window.CancelClicked();
        }, messages);

        Assert.Equal(DialogResult.Cancel, result);
        Assert.Single(messages);
    }

    [Fact]
    public void Save_InitialFileName_FillsTheNameBox()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root, FileName = "draft.txt" };
        string? text = null;

        Run(dialog, window =>
        {
            text = window.FileNameEntry.Text;
            window.CancelClicked();
        });

        Assert.Equal("draft.txt", text);
    }

    [Fact]
    public void Folder_EmptyName_SelectsTheCurrentFolder()
    {
        var dialog = new FolderBrowserDialog { SelectedPath = _root };
        IReadOnlyList<string>? listed = null;

        var result = Run(dialog, window =>
        {
            listed = window.ListedNames;
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(_root, dialog.SelectedPath);
        Assert.Equal(new[] { "sub" }, listed);
    }

    [Fact]
    public void Folder_TypedName_SelectsThatFolder()
    {
        var dialog = new FolderBrowserDialog { SelectedPath = _root };

        var result = Run(dialog, window =>
        {
            window.FileNameEntry.Text = "sub";
            window.AcceptClicked();
        });

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(Path.Combine(_root, "sub"), dialog.SelectedPath);
    }

    [Fact]
    public void Folder_UseDescriptionForTitle_SetsTheTitle()
    {
        var dialog = new FolderBrowserDialog { SelectedPath = _root, Description = "Pick the output folder", UseDescriptionForTitle = true };
        string? title = null;

        Run(dialog, window =>
        {
            title = window.Title;
            window.CancelClicked();
        });

        Assert.Equal("Pick the output folder", title);
    }

    [Fact]
    public void Cancel_LeavesTheResultsUnchanged()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root, FileName = "keep", FilterIndex = 1, Filter = "Text|*.txt|All|*.*" };

        var result = Run(dialog, window =>
        {
            window.SelectFilter(1);
            window.CancelClicked();
        });

        Assert.Equal(DialogResult.Cancel, result);
        Assert.Equal("keep", dialog.FileName);
        Assert.Equal(1, dialog.FilterIndex);
    }

    [Fact]
    public void NewFolder_CreatesAndStartsNamingIt()
    {
        var dialog = new SaveFileDialog { InitialDirectory = _root };
        IReadOnlyList<string>? listed = null;
        var renaming = false;

        Run(dialog, window =>
        {
            window.CreateNewFolder();
            listed = window.ListedNames;
            renaming = window.IsRenaming;
            window.CancelClicked();
        });

        var created = Directory.GetDirectories(_root).Select(Path.GetFileName).Where(n => n != "sub").ToList();
        Assert.Single(created);
        Assert.Contains(created[0]!, listed!);
        Assert.True(renaming, "The new folder is not being named.");
    }

    [Fact]
    public void SortByName_SecondClick_ReversesWithFoldersLast()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };
        IReadOnlyList<string>? ascending = null;
        IReadOnlyList<string>? descending = null;

        Run(dialog, window =>
        {
            ascending = window.ListedNames;
            window.SortBy(0);
            descending = window.ListedNames;
            window.CancelClicked();
        });

        Assert.Equal(new[] { "sub", "a.txt", "b.md" }, ascending);
        Assert.Equal(new[] { "b.md", "a.txt", "sub" }, descending);
    }

    [Fact]
    public void Search_ShowsOnlyMatchingNames()
    {
        var dialog = new OpenFileDialog { InitialDirectory = _root };
        IReadOnlyList<string>? listed = null;

        Run(dialog, window =>
        {
            window.Search("B.");
            listed = window.ListedNames;
            window.CancelClicked();
        });

        Assert.Equal(new[] { "b.md" }, listed);
    }

    [Fact]
    public void Places_HighlightTheCurrentFolderOnly()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!Directory.Exists(documents))
        {
            return; // the Quick access entry exists only for an existing folder
        }

        var dialog = new OpenFileDialog { InitialDirectory = documents };
        string? atDocuments = null;
        string? elsewhere = "unset";

        Run(dialog, window =>
        {
            atDocuments = window.SelectedPlace;
            window.Navigate(_root);
            elsewhere = window.SelectedPlace;
            window.CancelClicked();
        });

        Assert.True(FileDialogLogic.SamePath(documents, atDocuments), $"Documents is not highlighted: {atDocuments}");
        Assert.Null(elsewhere);
    }

    [Fact]
    public void Defaults_MatchWinForms()
    {
        var open = new OpenFileDialog();
        var save = new SaveFileDialog();

        Assert.True(open.CheckFileExists);
        Assert.True(open.CheckPathExists);
        Assert.True(open.AddExtension);
        Assert.True(open.ValidateNames);
        Assert.Equal(1, open.FilterIndex);
        Assert.False(save.CheckFileExists);
        Assert.True(save.OverwritePrompt);
        Assert.False(save.CreatePrompt);
    }

    [Fact]
    public void Reset_RestoresTheOpenAndSaveDefaults()
    {
        var open = new OpenFileDialog { CheckFileExists = false, Multiselect = true, ShowReadOnly = true, ValidateNames = false };
        var save = new SaveFileDialog { OverwritePrompt = false, CreatePrompt = true, CheckPathExists = false };

        open.Reset();
        save.Reset();

        Assert.True(open.CheckFileExists);
        Assert.False(open.Multiselect);
        Assert.False(open.ShowReadOnly);
        Assert.True(open.ValidateNames);
        Assert.True(save.OverwritePrompt);
        Assert.False(save.CreatePrompt);
        Assert.True(save.CheckPathExists);
    }

    /// <summary>
    /// Shows the dialog and runs <paramref name="script" /> once it is up. Messages are recorded and
    /// answered; a watchdog cancels a dialog the script left open.
    /// </summary>
    private static DialogResult Run(CommonDialog dialog, Action<FileDialogWindow> script, List<string>? messages = null, bool answerYes = true)
    {
        Exception? failure = null;
        FileDialogWindow? shown = null;

        void OnOpened(FileDialogWindow window)
        {
            shown = window;
            try
            {
                script(window);
            }
            catch (Exception ex)
            {
                failure = ex;
                window.CancelClicked();
            }
        }

        void OnMessage(Gtk.Dialog message)
        {
            messages?.Add(MessageText(message));
            GLib.Idle.Add(() =>
            {
                message.Respond((int)(answerYes ? Gtk.ResponseType.Yes : Gtk.ResponseType.No));

                return false;
            });
        }

        var watchdogFired = false;
        var watchdog = GLib.Timeout.Add(15000, () =>
        {
            watchdogFired = true;
            failure ??= new TimeoutException("The dialog was left open.");
            shown?.CancelClicked();

            return false;
        });

        FileDialogWindow.Opened += OnOpened;
        FileDialogWindow.MessageShown += OnMessage;
        try
        {
            var result = dialog.ShowDialog();
            if (failure != null)
            {
                throw new InvalidOperationException("The dialog script failed.", failure);
            }

            return result;
        }
        finally
        {
            FileDialogWindow.Opened -= OnOpened;
            FileDialogWindow.MessageShown -= OnMessage;
            if (!watchdogFired)
            {
                GLib.Source.Remove(watchdog);
            }
        }
    }

    private static string MessageText(Gtk.Widget widget)
    {
        if (widget is Gtk.Label label)
        {
            return label.Text ?? string.Empty;
        }

        var text = new global::System.Text.StringBuilder();
        for (var child = widget.FirstChild; child != null; child = child.NextSibling)
        {
            text.Append(MessageText(child));
        }

        return text.ToString();
    }
}
