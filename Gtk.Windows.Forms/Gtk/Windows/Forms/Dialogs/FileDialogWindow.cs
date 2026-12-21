using System.Globalization;
using Res = System.Properties.Resources;

namespace Gtk.Windows.Forms.Dialogs;

/// <summary>Which WinForms dialog a <see cref="FileDialogWindow" /> stands in for.</summary>
internal enum FileDialogMode
{
    Open,
    Save,
    SelectFolder
}

/// <summary>How a <see cref="FileDialogWindow" /> message asks the user.</summary>
internal enum FileDialogMessageKind
{
    /// <summary>A warning with an OK button.</summary>
    Warning,

    /// <summary>A warning asking Yes or No.</summary>
    Question
}

/// <summary>What a <see cref="FileDialogWindow" /> opens with.</summary>
internal sealed class FileDialogWindowOptions
{
    public FileDialogMode Mode { get; set; }

    public string? Title { get; set; }

    public bool Multiselect { get; set; }

    public IReadOnlyList<FileDialogFilterEntry> Filters { get; set; } = Array.Empty<FileDialogFilterEntry>();

    /// <summary>The selected filter, zero-based.</summary>
    public int FilterIndex { get; set; }

    public string? InitialDirectory { get; set; }

    public string? InitialFileName { get; set; }

    public bool ShowReadOnly { get; set; }

    public bool ReadOnlyChecked { get; set; }

    public bool ShowHelp { get; set; }

    public bool ShowNewFolderButton { get; set; } = true;

    public bool ShowHiddenFiles { get; set; }

    /// <summary>
    /// Validates the chosen paths and returns the final ones, or null to keep the dialog open. Called with
    /// the dialog, the resolved paths and the selected filter.
    /// </summary>
    public Func<FileDialogWindow, IReadOnlyList<string>, FileDialogFilterEntry?, IReadOnlyList<string>?>? Accept { get; set; }

    public Action? HelpRequested { get; set; }
}

/// <summary>
/// A file dialog laid out like the Windows common item dialog: back/forward/up and an address box, a
/// navigation pane, a details list (Name, Date modified, Type, Size) and the file name, type and buttons
/// at the bottom. One window serves OpenFileDialog, SaveFileDialog and FolderBrowserDialog.
/// </summary>
internal sealed class FileDialogWindow : Gtk.Dialog
{
    private const int ColIcon = 0;
    private const int ColName = 1;
    private const int ColDate = 2;
    private const int ColType = 3;
    private const int ColSize = 4;
    private const int ColPath = 5;
    private const int ColIsDir = 6;

    private readonly FileDialogWindowOptions _options;
    private readonly Gtk.ListStore _store = new(typeof(string), typeof(string), typeof(string), typeof(string), typeof(string), typeof(string), typeof(bool));
    private readonly Gtk.TreeStore _places = new(typeof(string), typeof(string), typeof(string));
    private readonly Gtk.TreeView _list = new();
    private readonly Gtk.TreeView _placesView = new();
    private readonly Gtk.Entry _address = new();
    private readonly Gtk.SearchEntry _search = new();
    private readonly Gtk.Entry _fileName = new();
    private readonly Gtk.ComboBoxText _filterCombo = new();
    private readonly Gtk.CheckButton? _readOnly;
    private readonly Gtk.Button _back;
    private readonly Gtk.Button _forward;
    private readonly Gtk.Button _up;
    private readonly Gtk.Button _accept;
    private readonly Gtk.CellRendererText _nameRenderer = new();
    private readonly Gtk.TreeViewColumn[] _columns = new Gtk.TreeViewColumn[4];
    private readonly Stack<string> _backHistory = new();
    private readonly Stack<string> _forwardHistory = new();
    private readonly Gtk.IconTheme? _iconTheme;

    private string _currentDirectory = string.Empty;
    private string[]? _typedPatterns;
    private bool _updating;
    private int _sortColumn;
    private bool _sortAscending = true;
    private string? _renamingPath;

    public FileDialogWindow(FileDialogWindowOptions options, Gtk.Window? parent)
    {
        _options = options;
        Title = options.Title is { Length: > 0 } title ? title : DefaultTitle(options.Mode);
        Modal = true;
        if (parent != null)
        {
            TransientFor = parent;
        }

        SetDefaultSize(900, 560);
        IconName = options.Mode == FileDialogMode.Save ? "document-save" : "document-open";
        try
        {
            _iconTheme = Gtk.IconTheme.GetForDisplay(Gdk.Display.Default);
        }
        catch (Exception ex)
        {
            System.Diagnostics.GtkLogger.Debug("FileDialogWindow: no icon theme: " + ex.Message);
        }

        var root = new Gtk.Box(Gtk.Orientation.Vertical, 6)
        {
            MarginStart = 8,
            MarginEnd = 8,
            MarginTop = 8,
            MarginBottom = 8,
            Vexpand = true,
            Hexpand = true
        };
        ContentArea.Append(root);

        // Navigation bar: back, forward, up, address, refresh, search.
        var navigation = new Gtk.Box(Gtk.Orientation.Horizontal, 4);
        _back = IconButton("go-previous-symbolic", Res.FileDialog_Back, GoBack);
        _forward = IconButton("go-next-symbolic", Res.FileDialog_Forward, GoForward);
        _up = IconButton("go-up-symbolic", Res.FileDialog_Up, GoUp);
        navigation.Append(_back);
        navigation.Append(_forward);
        navigation.Append(_up);
        _address.Hexpand = true;
        _address.Activated += (_, _) => NavigateToTypedAddress();
        navigation.Append(_address);
        navigation.Append(IconButton("view-refresh-symbolic", Res.FileDialog_Refresh, Refresh));
        _search.WidthRequest = 220;
        _search.SearchChanged += (_, _) => Populate();
        navigation.Append(_search);
        root.Append(navigation);

        // Command bar.
        if (options.ShowNewFolderButton)
        {
            var commands = new Gtk.Box(Gtk.Orientation.Horizontal, 4);
            var newFolder = new Gtk.Button();
            var newFolderContent = new Gtk.Box(Gtk.Orientation.Horizontal, 4);
            newFolderContent.Append(Gtk.Image.NewFromIconName("folder-new-symbolic"));
            newFolderContent.Append(new Gtk.Label(Res.FileDialog_NewFolder));
            newFolder.Child = newFolderContent;
            newFolder.HasFrame = false;
            newFolder.Clicked += (_, _) => CreateNewFolder();
            commands.Append(newFolder);
            root.Append(commands);
        }

        // Navigation pane and file list.
        var paned = new Gtk.Paned(Gtk.Orientation.Horizontal) { Vexpand = true, Hexpand = true, Position = 200 };
        BuildPlaces();
        paned.StartChild = new Gtk.ScrolledWindow { Child = _placesView, HasFrame = true };
        paned.ResizeStartChild = false;
        BuildList();
        paned.EndChild = new Gtk.ScrolledWindow { Child = _list, HasFrame = true };
        root.Append(paned);

        // File name, type and buttons.
        var bottom = new Gtk.Grid { ColumnSpacing = 8, RowSpacing = 6, MarginTop = 4 };
        var nameLabel = new Gtk.Label(options.Mode == FileDialogMode.SelectFolder ? Res.FileDialog_Label_Folder : Res.FileDialog_Label_FileName)
        {
            Xalign = 1,
            UseUnderline = true,
            MnemonicWidget = _fileName
        };
        _fileName.Hexpand = true;
        _fileName.Activated += (_, _) => AcceptClicked();
        bottom.Attach(nameLabel, 0, 0, 1, 1);
        bottom.Attach(_fileName, 1, 0, 1, 1);

        var hasTypes = options.Mode != FileDialogMode.SelectFolder && options.Filters.Count > 0;
        if (hasTypes)
        {
            foreach (var filter in options.Filters)
            {
                _filterCombo.AppendText(filter.Name);
            }

            _filterCombo.Active = Math.Max(0, Math.Min(options.FilterIndex, options.Filters.Count - 1));
            _filterCombo.Changed += (_, _) => FilterChanged();
            if (options.Mode == FileDialogMode.Save)
            {
                bottom.Attach(new Gtk.Label(Res.FileDialog_Label_SaveAsType) { Xalign = 1 }, 0, 1, 1, 1);
                bottom.Attach(_filterCombo, 1, 1, 1, 1);
            }
            else
            {
                _filterCombo.WidthRequest = 240;
                bottom.Attach(_filterCombo, 2, 0, 1, 1);
            }
        }

        var buttons = new Gtk.Box(Gtk.Orientation.Horizontal, 8) { Halign = Gtk.Align.End, Hexpand = true };
        if (options.ShowReadOnly && options.Mode == FileDialogMode.Open)
        {
            _readOnly = new Gtk.CheckButton { Label = Res.FileDialog_ReadOnly, Active = options.ReadOnlyChecked };
            buttons.Append(_readOnly);
        }

        if (options.ShowHelp)
        {
            var help = new Gtk.Button { Label = Res.FileDialog_Button_Help };
            help.Clicked += (_, _) => options.HelpRequested?.Invoke();
            buttons.Append(help);
        }

        _accept = new Gtk.Button
        {
            Label = options.Mode switch
            {
                FileDialogMode.Save => Res.FileDialog_Button_Save,
                FileDialogMode.SelectFolder => Res.FileDialog_Button_SelectFolder,
                _ => Res.FileDialog_Button_Open
            },
            WidthRequest = 100
        };
        _accept.AddCssClass("suggested-action");
        _accept.Clicked += (_, _) => AcceptClicked();
        var cancel = new Gtk.Button { Label = Res.FileDialog_Button_Cancel, WidthRequest = 100 };
        cancel.Clicked += (_, _) => Respond((int)Gtk.ResponseType.Cancel);
        buttons.Append(_accept);
        buttons.Append(cancel);
        bottom.Attach(buttons, 0, hasTypes && options.Mode == FileDialogMode.Save ? 2 : 1, 3, 1);
        root.Append(bottom);

        var keys = new Gtk.EventControllerKey { PropagationPhase = Gtk.PropagationPhase.Capture };
        keys.KeyPressed += (_, args) => args.RetVal = HandleKey(args.Keyval, args.State);
        AddController(keys);

        Navigate(ChooseInitialDirectory(), addToHistory: false);
        if (!string.IsNullOrEmpty(options.InitialFileName))
        {
            _fileName.Text = Path.GetFileName(options.InitialFileName);
        }

        _fileName.GrabFocus();
    }

    /// <summary>The paths the dialog was accepted with.</summary>
    public IReadOnlyList<string> SelectedPaths { get; private set; } = Array.Empty<string>();

    /// <summary>The selected filter, zero-based.</summary>
    public int SelectedFilterIndex => Math.Max(0, _filterCombo.Active);

    /// <summary>Whether "Open as read-only" was checked.</summary>
    public bool ReadOnlyChecked => _readOnly?.Active ?? _options.ReadOnlyChecked;

    /// <summary>The folder shown.</summary>
    public string CurrentDirectory => _currentDirectory;

    /// <summary>The file name box.</summary>
    internal Gtk.Entry FileNameEntry => _fileName;

    /// <summary>The names in the list, in display order.</summary>
    internal IReadOnlyList<string> ListedNames
    {
        get
        {
            var names = new List<string>();
            if (_store.GetIterFirst(out var iter))
            {
                do
                {
                    names.Add((string)_store.GetValue(iter, ColName));
                }
                while (_store.IterNext(ref iter));
            }

            return names;
        }
    }

    /// <summary>The window title the WinForms dialog shows by default.</summary>
    internal static string DefaultTitle(FileDialogMode mode) => mode switch
    {
        FileDialogMode.Save => Res.FileDialog_Title_SaveAs,
        FileDialogMode.SelectFolder => Res.FileDialog_Title_SelectFolder,
        _ => Res.FileDialog_Title_Open
    };

    /// <summary>Runs the dialog modally; true when it was accepted.</summary>
    public bool Run()
    {
        if (Opened != null)
        {
            GLib.Idle.Add(() =>
            {
                Opened?.Invoke(this);

                return false;
            });
        }

        return this.RunDialog() == (int)Gtk.ResponseType.Ok;
    }

    /// <summary>Raised once the dialog runs; tests drive it from here.</summary>
    internal static event Action<FileDialogWindow>? Opened;

    /// <summary>Clicks Cancel, as the user would.</summary>
    internal void CancelClicked() => Respond((int)Gtk.ResponseType.Cancel);

    /// <summary>Types in the search box and lets its search delay pass, as the user would.</summary>
    internal void Search(string text)
    {
        _search.Text = text;
        Populate();
    }

    /// <summary>Whether a name in the list is being edited (a new folder being named).</summary>
    internal bool IsRenaming => _renamingPath != null;

    /// <summary>Selects a filter in the type list, zero-based, as the user would.</summary>
    internal void SelectFilter(int index) => _filterCombo.Active = index;

    /// <summary>Clicks the accept button, as the user would.</summary>
    internal void AcceptClicked()
    {
        if (_renamingPath != null)
        {
            return;
        }

        var text = _fileName.Text?.Trim() ?? string.Empty;
        if (_options.Mode == FileDialogMode.SelectFolder)
        {
            AcceptFolder(text);

            return;
        }

        var names = FileDialogLogic.ParseFileNames(text);
        if (names.Count == 0)
        {
            // An empty name with a folder selected opens the folder, as Windows does.
            var folder = SelectedEntries().FirstOrDefault(e => e.IsDir);
            if (folder.Path != null)
            {
                Navigate(folder.Path);
            }

            return;
        }

        if (names.Count == 1)
        {
            var name = names[0];
            if (FileDialogLogic.IsWildcard(Path.GetFileName(name)))
            {
                ApplyTypedPattern(name);

                return;
            }

            var full = FileDialogLogic.ResolvePath(_currentDirectory, name);
            if (Directory.Exists(full))
            {
                if (Navigate(full))
                {
                    _fileName.Text = string.Empty;
                }

                return;
            }
        }

        var paths = names.Select(n => FileDialogLogic.ResolvePath(_currentDirectory, n)).ToList();
        Finish(paths);
    }

    /// <summary>Shows a message over the dialog; for a question, true when the answer is Yes.</summary>
    public bool ShowMessage(string text, FileDialogMessageKind kind)
    {
        var message = new Gtk.Dialog { Title = Title, Modal = true, TransientFor = this, Resizable = false };
        var content = new Gtk.Box(Gtk.Orientation.Vertical, 12)
        {
            MarginStart = 16,
            MarginEnd = 16,
            MarginTop = 16,
            MarginBottom = 12
        };
        var body = new Gtk.Box(Gtk.Orientation.Horizontal, 12);
        var image = Gtk.Image.NewFromIconName("dialog-warning");
        image.PixelSize = 32;
        image.Valign = Gtk.Align.Start;
        body.Append(image);
        body.Append(new Gtk.Label(text) { Xalign = 0, Wrap = true, MaxWidthChars = 60, Selectable = false });
        content.Append(body);

        var buttons = new Gtk.Box(Gtk.Orientation.Horizontal, 8) { Halign = Gtk.Align.End };
        Gtk.Button Add(string label, Gtk.ResponseType response)
        {
            var button = new Gtk.Button { Label = label, UseUnderline = true, WidthRequest = 88 };
            button.Clicked += (_, _) => message.Respond((int)response);
            buttons.Append(button);

            return button;
        }

        Gtk.Button focused;
        if (kind == FileDialogMessageKind.Question)
        {
            Add(Res.FileDialog_Yes, Gtk.ResponseType.Yes);
            // Windows asks with No as the default for a replace, so Enter does not overwrite by accident.
            focused = Add(Res.FileDialog_No, Gtk.ResponseType.No);
        }
        else
        {
            focused = Add(Res.FileDialog_OK, Gtk.ResponseType.Ok);
        }

        content.Append(buttons);
        message.ContentArea.Append(content);
        message.DefaultWidget = focused;
        focused.GrabFocus();
        MessageShown?.Invoke(message);
        var response = message.RunDialog();
        message.Destroy();
        message.Dispose();

        return response == (int)Gtk.ResponseType.Yes || response == (int)Gtk.ResponseType.Ok;
    }

    /// <summary>Raised when a message is shown; tests answer it from here.</summary>
    internal static event Action<Gtk.Dialog>? MessageShown;

    /// <summary>Navigates to a folder; false (with a message) when it cannot be opened.</summary>
    internal bool Navigate(string path, bool addToHistory = true)
    {
        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception)
        {
            ShowMessage(string.Format(Res.FileDialog_PathNotFound, path), FileDialogMessageKind.Warning);

            return false;
        }

        if (!Directory.Exists(full))
        {
            ShowMessage(string.Format(Res.FileDialog_PathNotFound, path), FileDialogMessageKind.Warning);

            return false;
        }

        try
        {
            using var probe = Directory.EnumerateFileSystemEntries(full).GetEnumerator();
            probe.MoveNext();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            ShowMessage(string.Format(Res.FileDialog_AccessDenied, full), FileDialogMessageKind.Warning);

            return false;
        }

        if (addToHistory && _currentDirectory.Length > 0 && !FileDialogLogic.SamePath(_currentDirectory, full))
        {
            _backHistory.Push(_currentDirectory);
            _forwardHistory.Clear();
        }

        _currentDirectory = full;
        _typedPatterns = null;
        _updating = true;
        _search.Text = string.Empty;
        _updating = false;
        _search.PlaceholderText = string.Format(Res.FileDialog_Search, DisplayName(full));
        _address.Text = full;
        UpdateNavigationButtons();
        SyncPlaces();
        Populate();

        return true;
    }

    /// <summary>
    /// Highlights the place the current folder is, or none, so clicking a place always navigates to it.
    /// </summary>
    private void SyncPlaces()
    {
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            _placesView.Selection.UnselectAll();
            if (_places.GetIterFirst(out var group))
            {
                do
                {
                    if (_places.IterChildren(out var place, group))
                    {
                        do
                        {
                            if (FileDialogLogic.SamePath((string)_places.GetValue(place, 2), _currentDirectory))
                            {
                                _placesView.Selection.SelectIter(place);

                                return;
                            }
                        }
                        while (_places.IterNext(ref place));
                    }
                }
                while (_places.IterNext(ref group));
            }
        }
        finally
        {
            _updating = wasUpdating;
        }
    }

    /// <summary>The place highlighted in the navigation pane, or null.</summary>
    internal string? SelectedPlace =>
        _placesView.Selection.GetSelected(out var model, out var iter) ? (string)model.GetValue(iter, 2) : null;

    private void AcceptFolder(string text)
    {
        string path;
        if (text.Length == 0)
        {
            path = _currentDirectory;
        }
        else
        {
            path = FileDialogLogic.ResolvePath(_currentDirectory, text);
            if (!Directory.Exists(path))
            {
                ShowMessage(string.Format(Res.FileDialog_PathNotFound, text), FileDialogMessageKind.Warning);

                return;
            }
        }

        Finish(new[] { path });
    }

    private void Finish(IReadOnlyList<string> paths)
    {
        var selectedFilter = _filterCombo.Active >= 0 && _filterCombo.Active < _options.Filters.Count
            ? _options.Filters[_filterCombo.Active]
            : null;
        var accepted = _options.Accept == null ? paths : _options.Accept(this, paths, selectedFilter);
        if (accepted == null)
        {
            return;
        }

        SelectedPaths = accepted;
        Respond((int)Gtk.ResponseType.Ok);
    }

    private string ChooseInitialDirectory()
    {
        var fromFileName = _options.InitialFileName is { Length: > 0 } name && Path.IsPathRooted(name)
            ? SafeDirectoryName(name)
            : null;
        foreach (var candidate in new[]
                 {
                     fromFileName,
                     _options.InitialDirectory,
                     Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                     Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                     Environment.CurrentDirectory
                 })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
            {
                return candidate!;
            }
        }

        return Path.GetPathRoot(Environment.CurrentDirectory) ?? Environment.CurrentDirectory;
    }

    private static string? SafeDirectoryName(string path)
    {
        try
        {
            return Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string DisplayName(string path)
    {
        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        return string.IsNullOrEmpty(name) ? path : name;
    }

    private Gtk.Button IconButton(string icon, string tooltip, Action action)
    {
        var button = Gtk.Button.NewFromIconName(icon);
        button.TooltipText = tooltip;
        button.HasFrame = false;
        button.Clicked += (_, _) => action();

        return button;
    }

    private void UpdateNavigationButtons()
    {
        _back.Sensitive = _backHistory.Count > 0;
        _forward.Sensitive = _forwardHistory.Count > 0;
        _up.Sensitive = Directory.GetParent(_currentDirectory) != null;
    }

    private void GoBack()
    {
        if (_backHistory.Count == 0)
        {
            return;
        }

        var target = _backHistory.Pop();
        var from = _currentDirectory;
        if (Navigate(target, addToHistory: false))
        {
            _forwardHistory.Push(from);
            UpdateNavigationButtons();
        }
    }

    private void GoForward()
    {
        if (_forwardHistory.Count == 0)
        {
            return;
        }

        var target = _forwardHistory.Pop();
        var from = _currentDirectory;
        if (Navigate(target, addToHistory: false))
        {
            _backHistory.Push(from);
            UpdateNavigationButtons();
        }
    }

    internal void GoUp()
    {
        var parent = Directory.GetParent(_currentDirectory);
        if (parent != null)
        {
            Navigate(parent.FullName);
        }
    }

    private void Refresh() => Populate();

    private void NavigateToTypedAddress()
    {
        var text = _address.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return;
        }

        var full = FileDialogLogic.ResolvePath(_currentDirectory, text);
        if (Directory.Exists(full))
        {
            Navigate(full);
        }
        else
        {
            ShowMessage(string.Format(Res.FileDialog_PathNotFound, text), FileDialogMessageKind.Warning);
            _address.Text = _currentDirectory;
        }
    }

    private void ApplyTypedPattern(string text)
    {
        var directoryPart = Path.GetDirectoryName(text);
        if (!string.IsNullOrEmpty(directoryPart))
        {
            var directory = FileDialogLogic.ResolvePath(_currentDirectory, directoryPart!);
            if (!Navigate(directory))
            {
                return;
            }
        }

        _typedPatterns = Path.GetFileName(text).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        Populate();
    }

    private void FilterChanged()
    {
        _typedPatterns = null;
        if (_options.Mode == FileDialogMode.Save && _filterCombo.Active >= 0 && _filterCombo.Active < _options.Filters.Count)
        {
            // Switching "Save as type" changes the extension of the typed name, as Windows does.
            var extension = _options.Filters[_filterCombo.Active].DefaultExtension;
            var text = _fileName.Text ?? string.Empty;
            if (extension != null && text.Length > 0 && !text.StartsWith("\"", StringComparison.Ordinal) && Path.HasExtension(text))
            {
                _fileName.Text = Path.ChangeExtension(text, extension);
            }
        }

        Populate();
    }

    private string[] ActivePatterns()
    {
        if (_typedPatterns != null)
        {
            return _typedPatterns;
        }

        if (_filterCombo.Active >= 0 && _filterCombo.Active < _options.Filters.Count)
        {
            return _options.Filters[_filterCombo.Active].Patterns;
        }

        return new[] { "*.*" };
    }

    private bool IsHidden(FileSystemInfo info)
    {
        if (_options.ShowHiddenFiles)
        {
            return false;
        }

        try
        {
            return (info.Attributes & FileAttributes.Hidden) != 0
                || (Path.DirectorySeparatorChar == '/' && info.Name.StartsWith(".", StringComparison.Ordinal));
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>Re-reads the current folder into the list.</summary>
    internal void Populate()
    {
        if (_updating || _currentDirectory.Length == 0)
        {
            return;
        }

        var patterns = ActivePatterns();
        var search = _search.Text?.Trim() ?? string.Empty;
        var entries = new List<FileSystemInfo>();
        try
        {
            foreach (var info in new DirectoryInfo(_currentDirectory).EnumerateFileSystemInfos())
            {
                if (IsHidden(info))
                {
                    continue;
                }

                var isDir = info is DirectoryInfo;
                if (!isDir && (_options.Mode == FileDialogMode.SelectFolder || !FileDialogLogic.Matches(info.Name, patterns)))
                {
                    continue;
                }

                if (search.Length > 0 && info.Name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) < 0)
                {
                    continue;
                }

                entries.Add(info);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            System.Diagnostics.GtkLogger.Debug("FileDialogWindow: cannot list " + _currentDirectory + ": " + ex.Message);
        }

        entries.Sort(CompareEntries);

        _updating = true;
        _list.Model = null;
        _store.Clear();
        foreach (var info in entries)
        {
            var isDir = info is DirectoryInfo;
            string date;
            try
            {
                date = info.LastWriteTime.ToString("g", CultureInfo.CurrentCulture);
            }
            catch (Exception)
            {
                date = string.Empty;
            }

            if (isDir)
            {
                _store.AppendValues("folder", info.Name, date, Res.FileDialog_Type_Folder, string.Empty, info.FullName, true);
            }
            else
            {
                var type = FileTypeInfo.Get(info.Name, HasIcon);
                var size = info is FileInfo file ? FileDialogLogic.FormatSize(SafeLength(file)) : string.Empty;
                _store.AppendValues(type.Icon, info.Name, date, type.Description, size, info.FullName, false);
            }
        }

        _list.Model = _store;
        _updating = false;
        UpdateSortIndicators();
    }

    private static long SafeLength(FileInfo file)
    {
        try
        {
            return file.Length;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private bool HasIcon(string name)
    {
        try
        {
            return _iconTheme?.HasIcon(name) ?? false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private int CompareEntries(FileSystemInfo a, FileSystemInfo b)
    {
        var aDir = a is DirectoryInfo;
        var bDir = b is DirectoryInfo;
        if (aDir != bDir)
        {
            // Folders come first in ascending order and last in descending order, as in Explorer.
            return (aDir ? -1 : 1) * (_sortAscending ? 1 : -1);
        }

        var result = _sortColumn switch
        {
            1 => a.LastWriteTime.CompareTo(b.LastWriteTime),
            2 => string.Compare(aDir ? string.Empty : FileTypeInfo.Get(a.Name, HasIcon).Description,
                bDir ? string.Empty : FileTypeInfo.Get(b.Name, HasIcon).Description, StringComparison.CurrentCultureIgnoreCase),
            3 => (a is FileInfo fa ? SafeLength(fa) : 0).CompareTo(b is FileInfo fb ? SafeLength(fb) : 0),
            _ => 0
        };
        if (result == 0)
        {
            result = NaturalCompare(a.Name, b.Name);
        }

        return _sortAscending ? result : -result;
    }

    /// <summary>Compares names with runs of digits taken as numbers ("file2" before "file10"), as Explorer does.</summary>
    internal static int NaturalCompare(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
            {
                var si = i;
                var sj = j;
                while (i < a.Length && char.IsDigit(a[i]))
                {
                    i++;
                }

                while (j < b.Length && char.IsDigit(b[j]))
                {
                    j++;
                }

                var na = a.Substring(si, i - si).TrimStart('0');
                var nb = b.Substring(sj, j - sj).TrimStart('0');
                var byLength = na.Length.CompareTo(nb.Length);
                if (byLength != 0)
                {
                    return byLength;
                }

                var byDigits = string.CompareOrdinal(na, nb);
                if (byDigits != 0)
                {
                    return byDigits;
                }
            }
            else
            {
                var byChar = string.Compare(a[i].ToString(), b[j].ToString(), StringComparison.CurrentCultureIgnoreCase);
                if (byChar != 0)
                {
                    return byChar;
                }

                i++;
                j++;
            }
        }

        return (a.Length - i).CompareTo(b.Length - j);
    }

    private void BuildList()
    {
        _list.Model = _store;
        _list.HeadersVisible = true;
        _list.HeadersClickable = true;
        _list.EnableSearch = true;
        _list.SearchColumn = ColName;
        _list.Hexpand = true;
        _list.Vexpand = true;
        _list.Selection.Mode = _options.Mode == FileDialogMode.Open && _options.Multiselect
            ? Gtk.SelectionMode.Multiple
            : Gtk.SelectionMode.Single;

        var name = new Gtk.TreeViewColumn { Title = Res.FileDialog_Column_Name, Resizable = true, Expand = true, Clickable = true, MinWidth = 220 };
        var icon = new Gtk.CellRendererPixbuf();
        name.PackStart(icon, false);
        name.AddAttribute(icon, "icon-name", ColIcon);
        _nameRenderer.Ellipsize = Pango.EllipsizeMode.End;
        _nameRenderer.Edited += NameEdited;
        _nameRenderer.EditingCanceled += (_, _) => StopRenaming();
        name.PackStart(_nameRenderer, true);
        name.AddAttribute(_nameRenderer, "text", ColName);
        _columns[0] = name;
        _columns[1] = TextColumn(Res.FileDialog_Column_DateModified, ColDate, 150, 0f);
        _columns[2] = TextColumn(Res.FileDialog_Column_Type, ColType, 150, 0f);
        _columns[3] = TextColumn(Res.FileDialog_Column_Size, ColSize, 90, 1f);
        for (var i = 0; i < _columns.Length; i++)
        {
            var index = i;
            _columns[i].Clicked += (_, _) => SortBy(index);
            if (_options.Mode == FileDialogMode.SelectFolder && i == 3)
            {
                _columns[i].Visible = false;
            }

            _list.AppendColumn(_columns[i]);
        }

        _list.Selection.Changed += (_, _) => SelectionChanged();
        _list.RowActivated += (_, args) => RowActivated(args.Path);
    }

    private static Gtk.TreeViewColumn TextColumn(string title, int modelColumn, int width, float xalign)
    {
        var column = new Gtk.TreeViewColumn { Title = title, Resizable = true, Clickable = true, FixedWidth = width, Sizing = Gtk.TreeViewColumnSizing.Fixed };
        var renderer = new Gtk.CellRendererText { Xalign = xalign };
        renderer.Ellipsize = Pango.EllipsizeMode.End;
        column.PackStart(renderer, true);
        column.AddAttribute(renderer, "text", modelColumn);

        return column;
    }

    internal void SortBy(int column)
    {
        _sortAscending = column != _sortColumn || !_sortAscending;
        _sortColumn = column;
        Populate();
    }

    private void UpdateSortIndicators()
    {
        for (var i = 0; i < _columns.Length; i++)
        {
            _columns[i].SortIndicator = i == _sortColumn;
            _columns[i].SortOrder = _sortAscending ? Gtk.SortType.Ascending : Gtk.SortType.Descending;
        }
    }

    private IEnumerable<(string Path, string Name, bool IsDir)> SelectedEntries()
    {
        foreach (var path in _list.Selection.GetSelectedRows())
        {
            if (_store.GetIter(out var iter, path))
            {
                yield return ((string)_store.GetValue(iter, ColPath), (string)_store.GetValue(iter, ColName), (bool)_store.GetValue(iter, ColIsDir));
            }
        }
    }

    private void SelectionChanged()
    {
        if (_updating || _renamingPath != null)
        {
            return;
        }

        var selected = SelectedEntries().ToList();
        if (_options.Mode == FileDialogMode.SelectFolder)
        {
            var folder = selected.FirstOrDefault(e => e.IsDir);
            if (folder.Name != null)
            {
                _fileName.Text = folder.Name;
            }

            return;
        }

        var files = selected.Where(e => !e.IsDir).Select(e => e.Name).ToList();
        if (files.Count > 0)
        {
            _fileName.Text = FileDialogLogic.FormatFileNames(files);
        }
    }

    private void RowActivated(Gtk.TreePath path)
    {
        if (!_store.GetIter(out var iter, path))
        {
            return;
        }

        var fullPath = (string)_store.GetValue(iter, ColPath);
        if ((bool)_store.GetValue(iter, ColIsDir))
        {
            if (Navigate(fullPath))
            {
                _fileName.Text = string.Empty;
            }

            return;
        }

        _fileName.Text = (string)_store.GetValue(iter, ColName);
        AcceptClicked();
    }

    private bool HandleKey(uint keyval, Gdk.ModifierType state)
    {
        var alt = (state & Gdk.ModifierType.AltMask) != 0;
        var control = (state & Gdk.ModifierType.ControlMask) != 0;
        var key = (Gdk.Key)keyval;
        if (alt && key == Gdk.Key.Left)
        {
            GoBack();

            return true;
        }

        if (alt && key == Gdk.Key.Right)
        {
            GoForward();

            return true;
        }

        if (alt && key == Gdk.Key.Up)
        {
            GoUp();

            return true;
        }

        if (key == Gdk.Key.F5)
        {
            Refresh();

            return true;
        }

        if ((alt && (key == Gdk.Key.d || key == Gdk.Key.D)) || (control && (key == Gdk.Key.l || key == Gdk.Key.L)))
        {
            _address.GrabFocus();

            return true;
        }

        if (key == Gdk.Key.BackSpace && _list.HasFocus && _renamingPath == null)
        {
            GoUp();

            return true;
        }

        return false;
    }

    internal void CreateNewFolder()
    {
        var baseName = Res.FileDialog_NewFolderName;
        var path = Path.Combine(_currentDirectory, baseName);
        for (var n = 2; Directory.Exists(path) || File.Exists(path); n++)
        {
            path = Path.Combine(_currentDirectory, $"{baseName} ({n})");
        }

        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception ex)
        {
            ShowMessage(string.Format(Res.FileDialog_CreateFolderFailed, ex.Message), FileDialogMessageKind.Warning);

            return;
        }

        _search.Text = string.Empty;
        Populate();
        var row = FindRow(path);
        if (row == null)
        {
            return;
        }

        // Start renaming the new folder in place, as Explorer does.
        _renamingPath = path;
        _nameRenderer.Editable = true;
        _list.GrabFocus();
        _list.SetCursor(row, _columns[0], true);
    }

    private Gtk.TreePath? FindRow(string fullPath)
    {
        if (!_store.GetIterFirst(out var iter))
        {
            return null;
        }

        do
        {
            if (FileDialogLogic.SamePath((string)_store.GetValue(iter, ColPath), fullPath))
            {
                return _store.GetPath(iter);
            }
        }
        while (_store.IterNext(ref iter));

        return null;
    }

    private void NameEdited(object sender, Gtk.EditedArgs args)
    {
        var from = _renamingPath;
        StopRenaming();
        var newName = args.NewText?.Trim();
        if (from == null || string.IsNullOrEmpty(newName) || newName == Path.GetFileName(from))
        {
            return;
        }

        var to = Path.Combine(Path.GetDirectoryName(from) ?? _currentDirectory, newName!);
        try
        {
            if (!FileDialogLogic.IsValidFileName(to))
            {
                throw new IOException(string.Format(Res.FileDialog_InvalidName, newName));
            }

            Directory.Move(from, to);
        }
        catch (Exception ex)
        {
            ShowMessage(string.Format(Res.FileDialog_CreateFolderFailed, ex.Message), FileDialogMessageKind.Warning);

            return;
        }

        Populate();
        if (FindRow(to) is { } row)
        {
            _list.SetCursor(row, _columns[0], false);
        }
    }

    private void StopRenaming()
    {
        _renamingPath = null;
        _nameRenderer.Editable = false;
    }

    private void BuildPlaces()
    {
        _placesView.Model = _places;
        _placesView.HeadersVisible = false;
        _placesView.Selection.Mode = Gtk.SelectionMode.Single;
        var column = new Gtk.TreeViewColumn();
        var icon = new Gtk.CellRendererPixbuf();
        column.PackStart(icon, false);
        column.AddAttribute(icon, "icon-name", 0);
        var text = new Gtk.CellRendererText { Ellipsize = Pango.EllipsizeMode.End };
        column.PackStart(text, true);
        column.AddAttribute(text, "text", 1);
        _placesView.AppendColumn(column);

        var quickAccess = _places.AppendValues("starred-symbolic", Res.FileDialog_Nav_QuickAccess, string.Empty);
        void AddPlace(string iconName, string label, string? path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                _places.AppendValues(quickAccess, iconName, label, path!);
            }
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        AddPlace("user-desktop", Res.FileDialog_Nav_Desktop, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        AddPlace("folder-download", Res.FileDialog_Nav_Downloads, DownloadsFolder(home));
        AddPlace("folder-documents", Res.FileDialog_Nav_Documents, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        AddPlace("folder-pictures", Res.FileDialog_Nav_Pictures, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        AddPlace("folder-music", Res.FileDialog_Nav_Music, Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
        AddPlace("folder-videos", Res.FileDialog_Nav_Videos, Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        AddPlace("user-home", DisplayName(home), home);

        var computer = _places.AppendValues("computer", Res.FileDialog_Nav_ThisPC, string.Empty);
        foreach (var (iconName, label, path) in Drives())
        {
            _places.AppendValues(computer, iconName, label, path);
        }

        _placesView.ExpandAll();
        _placesView.Selection.Changed += (_, _) =>
        {
            if (_updating || !_placesView.Selection.GetSelected(out var model, out var iter))
            {
                return;
            }

            var path = (string)model.GetValue(iter, 2);
            if (!string.IsNullOrEmpty(path) && !FileDialogLogic.SamePath(path, _currentDirectory))
            {
                Navigate(path);
            }
        };
    }

    private static string? DownloadsFolder(string home)
    {
        var path = Path.Combine(home, "Downloads");

        return Directory.Exists(path) ? path : null;
    }

    private static IEnumerable<(string Icon, string Label, string Path)> Drives()
    {
        DriveInfo[] drives;
        try
        {
            drives = DriveInfo.GetDrives();
        }
        catch (Exception)
        {
            yield break;
        }

        var windows = Path.DirectorySeparatorChar == '\\';
        foreach (var drive in drives)
        {
            string root;
            string label;
            string iconName;
            try
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                root = drive.RootDirectory.FullName;
                if (!windows && root != "/" && !IsUserMount(root))
                {
                    continue;
                }

                iconName = drive.DriveType switch
                {
                    DriveType.Removable => "drive-removable-media",
                    DriveType.CDRom => "drive-optical",
                    DriveType.Network => "folder-remote",
                    _ => "drive-harddisk"
                };
                var volume = drive.VolumeLabel;
                if (windows)
                {
                    var letter = root.TrimEnd('\\');
                    var name = string.IsNullOrWhiteSpace(volume)
                        ? (drive.DriveType == DriveType.Fixed ? Res.FileDialog_LocalDisk : string.Empty)
                        : volume;
                    label = string.IsNullOrEmpty(name) ? letter : $"{name} ({letter})";
                }
                else
                {
                    label = root == "/" ? Res.FileDialog_FileSystem : (string.IsNullOrWhiteSpace(volume) ? DisplayName(root) : volume);
                }
            }
            catch (Exception)
            {
                continue;
            }

            yield return (iconName, label, root);
        }
    }

    private static bool IsUserMount(string root) =>
        root.StartsWith("/media/", StringComparison.Ordinal)
        || root.StartsWith("/run/media/", StringComparison.Ordinal)
        || root.StartsWith("/mnt/", StringComparison.Ordinal)
        || root.StartsWith("/Volumes/", StringComparison.Ordinal);
}
