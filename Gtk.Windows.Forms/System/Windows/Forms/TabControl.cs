/*
 * Based on GTK components, it is a cross-platform interface component that is compatible with the native C# control winform interface.
 * Use this component Gtk.Windows.Forms instead of Microsoft.WindowsDesktop.App.WindowsForms, compile once, and run across Windows, Linux, and macOS
 * Technical support 438865652@qq.com，https://www.gtkapp.com, https://gitee.com/easywebfactory, https://github.com/easywebfactory438865652@qq.com，https://www.gtkapp.com, https://gitee.com/easywebfactory, https://github.com/easywebfactory
 * author:chenhongjin
 */

using System.Collections;
using System.ComponentModel;
using System.Drawing;
using Gtk;
using Gtk.Windows.Forms.Controls.ControlBase;

namespace System.Windows.Forms;

/// <summary>
/// Manages a related set of tab pages.
/// </summary>
[DesignerCategory("Component")]
public partial class TabControl : ContainerControl
{
    /// <summary>
    /// The self
    /// </summary>
    public readonly TabControlBase self = new();

    private readonly TabControl.ControlCollection _controls;

    private readonly TabControl.TabPageCollection _tabPageControls;

    /// <summary>
    /// Occurs when draw item.
    /// </summary>
    public virtual event DrawItemEventHandler? DrawItem;

    /// <summary>
    /// Occurs when selected index changed.
    /// </summary>
    public virtual event EventHandler? SelectedIndexChanged;

    /// <summary>Occurs before the selected tab is deselected; the change can be cancelled.</summary>
    public event TabControlCancelEventHandler? Deselecting;

    /// <summary>Occurs after a tab has been deselected.</summary>
    public event TabControlEventHandler? Deselected;

    /// <summary>Occurs before a tab is selected; the change can be cancelled.</summary>
    public event TabControlCancelEventHandler? Selecting;

    /// <summary>Occurs after a tab has been selected.</summary>
    public event TabControlEventHandler? Selected;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Windows.Forms.TabControl" /> class.
    /// </summary>
    public TabControl() : base()
    {
        self.Override.sender = this;
        _controls = new ControlCollection(this);
        _tabPageControls = new TabPageCollection(this);
        self.SwitchPage += Self_SwitchPage;
    }

    /// <summary>
    /// Gets or sets the alignment.
    /// </summary>
    /// <value>
    /// The alignment.
    /// </value>
    public TabAlignment Alignment
    {
        get
        {
            if (self.TabPos == PositionType.Left)
                return TabAlignment.Left;
            else if (self.TabPos == PositionType.Top)
                return TabAlignment.Top;
            else if (self.TabPos == PositionType.Right)
                return TabAlignment.Right;
            else if (self.TabPos == PositionType.Bottom)
                return TabAlignment.Bottom;
            else
                return TabAlignment.Top;
        }
        set
        {
            if (value == TabAlignment.Left)
                self.TabPos = PositionType.Left;
            else if (value == TabAlignment.Top)
                self.TabPos = PositionType.Top;
            else if (value == TabAlignment.Right)
                self.TabPos = PositionType.Right;
            else if (value == TabAlignment.Bottom)
                self.TabPos = PositionType.Bottom;
        }
    }

    /// <summary>
    /// Gets the controls.
    /// </summary>
    /// <value>
    /// The controls.
    /// </value>
    public new TabControl.ControlCollection Controls => _controls;

    /// <summary>
    /// Gets or sets the draw mode.
    /// </summary>
    /// <value>
    /// The draw mode.
    /// </value>
    public TabDrawMode DrawMode
    {
        get;
        set;
    }

    /// <summary>
    /// gtk unique menu functionality， provided for those who need it use
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if enable popup; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [Browsable(false)]
    public bool EnablePopup
    {
        set { self.EnablePopup = true; self.PopupEnable(); }
    }

    /// <summary>
    /// Gets the GTK control.
    /// </summary>
    /// <value>
    /// The GTK control.
    /// </value>
    public override object GtkControl => self;

    /// <summary>
    /// Gets or sets the size of the item.
    /// </summary>
    /// <value>
    /// The size of the item.
    /// </value>
    public Size ItemSize
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether this
    /// <see cref="T:System.Windows.Forms.TabControl" /> is multiline.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if multiline; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public bool Multiline
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the index of the selected.
    /// </summary>
    /// <value>
    /// The index of the selected.
    /// </value>
    public int SelectedIndex
    {
        get { return self.CurrentPage; }
        set { self.CurrentPage = value; }
    }

    /// <summary>
    /// Gets or sets the selected tab.
    /// </summary>
    /// <value>
    /// The selected tab.
    /// </value>
    public TabPage SelectedTab
    {
        get { return _controls[self.CurrentPage]; }
        set
        {
            var index = value == null ? -1 : _controls.IndexOf(value);
            if (index >= 0)
            {
                self.CurrentPage = index;
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether show tabs.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if show tabs; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public bool ShowTabs
    {
        get => self.ShowTabs;
        set => self.ShowTabs = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether show tool tips.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if show tool tips; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public bool ShowToolTips
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the size mode.
    /// </summary>
    /// <value>
    /// The size mode.
    /// </value>
    public TabSizeMode SizeMode
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the tab count.
    /// </summary>
    /// <value>
    /// The tab count.
    /// </value>
    public int TabCount { get => self.NPages; }

    /// <summary>
    /// Gets the tab pages.
    /// </summary>
    /// <value>
    /// The tab pages.
    /// </value>
    public TabPageCollection TabPages { get { return _tabPageControls; } }

    /// <summary>
    /// Gets the tab rect.
    /// </summary>
    /// <param name="index">
    /// The index.
    /// </param>
    /// <returns>
    /// Rectangle.
    /// </returns>
    /// <exception cref="T:System.ArgumentOutOfRangeException">
    /// index - SR.InvalidArgument
    /// </exception>
    public Rectangle GetTabRect(int index)
    {
        if (index < 0 || (index >= TabCount))
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "SR.InvalidArgument");
        }
        var page = TabPages[index];
        var tab = page.TabLabel;
        var rect = tab.Allocation;

        return new Rectangle(0, 0, rect.Width, rect.Height);
    }

    /// <summary>
    /// Raises the DrawItem event.
    /// </summary>
    protected internal virtual void OnDrawItem(System.Windows.Forms.DrawItemEventArgs e)
    {
        DrawItem?.Invoke(this, e);
    }

    /// <summary>Whether a <see cref="DrawItem" /> handler is attached (event null-checks are only legal here).</summary>
    internal bool HasDrawItemHandler => DrawItem != null;

    /// <summary>
    /// Raises the SelectedIndexChanged event.
    /// </summary>
    protected virtual void OnSelectedIndexChanged(EventArgs e)
    {
        SelectedIndexChanged?.Invoke(this, e);
    }

    /// <summary>Raises the <see cref="Deselecting" /> event.</summary>
    protected virtual void OnDeselecting(TabControlCancelEventArgs e) => Deselecting?.Invoke(this, e);

    /// <summary>Raises the <see cref="Deselected" /> event.</summary>
    protected virtual void OnDeselected(TabControlEventArgs e) => Deselected?.Invoke(this, e);

    /// <summary>Raises the <see cref="Selecting" /> event.</summary>
    protected virtual void OnSelecting(TabControlCancelEventArgs e) => Selecting?.Invoke(this, e);

    /// <summary>Raises the <see cref="Selected" /> event.</summary>
    protected virtual void OnSelected(TabControlEventArgs e) => Selected?.Invoke(this, e);

    // The last selected page is tracked by instance: its index goes stale when a page before it is removed
    // or the user reorders the tabs, neither of which emits switch-page.
    private TabPage? _lastSelectedPage;

    private bool _revertingSelection;

    private TabPage? PageAt(int index) => index >= 0 && index < _controls.Count ? _controls[index] : null;

    // GTK has already switched when this runs (the handler is connected after the class handler of the
    // run-last "switch-page" signal), so a cancelled change is undone by switching back. The event order is the one WinForms uses (verified against it):
    // Deselecting, Deselected, Selecting, Selected, SelectedIndexChanged; a cancelled Deselecting stops
    // there, a cancelled Selecting leaves the old page selected after Deselected has been raised.
    private void Self_SwitchPage(object o, SwitchPageArgs args)
    {
        var newIndex = (int)args.PageNum;
        var newPage = PageAt(newIndex);
        var oldPage = _lastSelectedPage != null && _controls.Contains(_lastSelectedPage) ? _lastSelectedPage : null;
        var oldIndex = oldPage != null ? _controls.IndexOf(oldPage) : -1;
        if (_revertingSelection || !self.IsMapped || (oldPage != null && oldPage == newPage))
        {
            _lastSelectedPage = newPage;
            if (!_revertingSelection && self.IsMapped && SelectedIndexChanged != null)
            {
                OnSelectedIndexChanged(new EventArgs());
            }

            return;
        }

        if (oldPage != null)
        {
            var deselecting = new TabControlCancelEventArgs(oldPage, oldIndex, false, TabControlAction.Deselecting);
            OnDeselecting(deselecting);
            if (deselecting.Cancel)
            {
                RevertSelection(oldPage);

                return;
            }

            OnDeselected(new TabControlEventArgs(oldPage, oldIndex, TabControlAction.Deselected));
        }

        if (newPage != null)
        {
            var selecting = new TabControlCancelEventArgs(newPage, newIndex, false, TabControlAction.Selecting);
            OnSelecting(selecting);
            if (selecting.Cancel)
            {
                RevertSelection(oldPage);

                return;
            }
        }

        _lastSelectedPage = newPage;
        if (newPage != null)
        {
            OnSelected(new TabControlEventArgs(newPage, newIndex, TabControlAction.Selected));
        }

        if (SelectedIndexChanged != null)
        {
            OnSelectedIndexChanged(new EventArgs());
        }
    }

    private void RevertSelection(TabPage? page)
    {
        _revertingSelection = true;
        try
        {
            var index = page != null ? _controls.IndexOf(page) : -1;
            if (index >= 0)
            {
                self.CurrentPage = index;
            }
        }
        finally
        {
            _revertingSelection = false;
        }

        _lastSelectedPage = page;
    }

    /// <summary>
    /// Class ControlCollection.
    /// Implements the System.Collections.Generic.List&lt;System.Windows.Forms.TabPage&gt;
    /// </summary>
    public new class ControlCollection : List<TabPage>
    {
        readonly TabControl _owner;

        /// <summary>
        /// Initializes a new instance of the
        /// <see cref="T:System.Windows.Forms.TabControl.ControlCollection" /> class.
        /// </summary>
        /// <param name="owner">
        /// The owner.
        /// </param>
        public ControlCollection(TabControl owner)
        {
            _owner = owner;
            _owner.self.Shown += Self_Shown;
        }

        /// <summary>
        /// Adds the specified item.
        /// </summary>
        /// <param name="item">
        /// The item.
        /// </param>
        /// <returns>
        /// System.Int32.
        /// </returns>
        public new int Add(TabPage item)
        {
            try
            {
                item.Parent = _owner;
                item.TabLabel.Name = $"tablabel{base.Count.ToString()}";
                item.TabLabel.Data["Index"] = base.Count;
                item._tabLabel.WidthRequest = _owner.ItemSize.Width;
                item._tabLabel.HeightRequest = _owner.ItemSize.Height;
                if (_owner.SizeMode == TabSizeMode.Fixed)
                {
                    item._tabLabel.Ellipsize = Pango.EllipsizeMode.End;
                }
                else if (_owner.SizeMode == TabSizeMode.FillToRight)
                {
                    item._tabLabel.Halign = Align.End;
                }
                base.Add(item);

                // Gtk4 removed Widget.Drawn/DrawnArgs. For owner-drawn tabs (DrawMode OwnerDrawFixed with a
                // DrawItem handler) use a Gtk.DrawingArea whose DrawFunc raises OnDrawItem - the WinForms
                // owner-draw contract - instead of the plain label. Normal tabs keep the label so native tab
                // appearance/ellipsize/alignment is preserved.
                Gtk.Widget tabWidget = item.TabLabel;
                if (_owner.DrawMode == TabDrawMode.OwnerDrawFixed && _owner.HasDrawItemHandler)
                {
                    var index = base.Count - 1;
                    var drawArea = new Gtk.DrawingArea
                    {
                        WidthRequest = _owner.ItemSize.Width,
                        HeightRequest = _owner.ItemSize.Height,
                        Name = item.TabLabel.Name,
                        DrawFunc = (area, cr, w, h) =>
                        {
                            var graphics = new Drawing.Graphics(area, cr, new Gdk.Rectangle(0, 0, w, h))
                            {
                                diff_left = -12,
                                diff_top = -2,
                            };
                            _owner.OnDrawItem(new DrawItemEventArgs(graphics, _owner.Font, new Drawing.Rectangle(0, 0, w, h), index, DrawItemState.Default));
                        }
                    };
                    item._tabDrawArea = drawArea;
                    tabWidget = drawArea;
                }

                return _owner.self.AppendPage(item.self, tabWidget);
            }
            catch
            {
                throw;
            }
            finally
            {
                _owner.self.SetTabReorderable(item.self, true);
                if (_owner.Widget?.IsRealized ?? false)
                    item.Widget?.Show();
            }
        }

        /// <summary>
        /// Removes the specified value.
        /// </summary>
        /// <param name="value">
        /// The value.
        /// </param>
        public new void Remove(TabPage value)
        {
            base.Remove(value);
            var widget = ((TabPage)value).Widget;
            if (widget != null) _owner.self.RemoveChild(widget);
        }

        /// <summary>
        /// Removes at.
        /// </summary>
        /// <param name="index">
        /// The zero-based index of the element to remove.
        /// </param>
        public new void RemoveAt(int index)
        {
            base.RemoveAt(index);
            _owner.self.RemovePage(index);
        }

        private void Self_Shown(object sender, EventArgs e)
        {
            foreach (var item in this)
            {
                _owner.self.SetMenuLabelText(item.self, _owner.self.GetTabLabelText(item.self));
            }
        }
    }

    /// <summary>
    /// Class TabPageCollection. Implements the
    /// <see cref="T:System.Collections.IList" />
    /// Implements the
    /// <see cref="T:System.Collections.ICollection" /> Implements the
    /// <see cref="T:System.Collections.IEnumerable" />
    /// </summary>
    /// <seealso cref="T:System.Collections.IList" />
    /// <seealso cref="T:System.Collections.ICollection" />
    /// <seealso cref="T:System.Collections.IEnumerable" />
    public class TabPageCollection : IList, ICollection, IEnumerable
    {

        private readonly TabControl _owner;

        /// <summary>
        /// Initializes a new instance of the
        /// <see cref="T:System.Windows.Forms.TabControl.TabPageCollection" /> class.
        /// </summary>
        /// <param name="owner">
        /// The owner.
        /// </param>
        public TabPageCollection(TabControl owner)
        {
            _owner = owner;
        }

        /// <summary>
        /// Gets the number of elements contained in the
        /// <see cref="T:System.Collections.ICollection">
        /// </see>.
        /// </summary>
        /// <value>
        /// The count.
        /// </value>
        //[Browsable(false)]
        public int Count { get { return _owner.Controls.Count; } }

        /// <summary>
        /// Gets a value indicating whether the
        /// <see cref="T:System.Collections.IList">
        /// </see> is read-only.
        /// </summary>
        /// <value>
        /// <c>
        /// true
        /// </c> if this instance is read only; otherwise,
        /// <c>
        /// false
        /// </c>.
        /// </value>
        public bool IsReadOnly { get { return false; } }

        // The public surface of this collection works, but every explicit IList/ICollection member threw,
        // so anything that reached the pages through the interface - IList list = tabControl.TabPages, a
        // CopyTo, a non-generic enumeration helper - failed. They now delegate to the public members.
        bool IList.IsFixedSize => false;

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => this;

        /// <summary>
        /// Gets the
        /// <see cref="T:System.Windows.Forms.TabPage" /> with the specified key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <returns>
        /// TabPage.
        /// </returns>
        public virtual TabPage this[string key] { get { return _owner.Controls.Find(p => p.Name == key); } }

        /// <summary>
        /// Gets or sets the
        /// <see cref="T:System.Windows.Forms.TabPage" /> at the specified index.
        /// </summary>
        /// <param name="index">
        /// The index.
        /// </param>
        /// <returns>
        /// TabPage.
        /// </returns>
        public virtual TabPage this[int index] { get { return _owner.Controls[index]; } set { Add(value); } }

        object IList.this[int index]
        {
            get => this[index];
            set => this[index] = value as TabPage
                                 ?? throw new ArgumentException("Value must be a TabPage.", nameof(value));
        }

        /// <summary>
        /// Adds the specified key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        /// <param name="imageKey">
        /// The image key.
        /// </param>
        public void Add(string key, string text, string? imageKey)
        {
            var tp = new TabPage
            {
                Name = key,
                Text = text
            };
            this.Add(tp);
        }

        /// <summary>
        /// Adds the specified value.
        /// </summary>
        /// <param name="value">
        /// The value.
        /// </param>
        public void Add(TabPage value)
        {
            value.Parent = _owner;
            _owner.Controls.Add(value);
        }

        /// <summary>
        /// Adds the specified key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        public void Add(string key, string text)
        {
            this.Add(key, text, null);
        }

        /// <summary>
        /// Adds the specified text.
        /// </summary>
        /// <param name="text">
        /// The text.
        /// </param>
        public void Add(string text)
        {
            this.Add($"tabPage{Count}", text, null);
        }

        /// <summary>
        /// Adds the specified key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        /// <param name="imageIndex">
        /// Index of the image.
        /// </param>
        public void Add(string key, string text, int imageIndex)
        {
            this.Add(key, text, null);
        }

        /// <summary>
        /// Adds the range.
        /// </summary>
        /// <param name="pages">
        /// The pages.
        /// </param>
        public void AddRange(TabPage[] pages)
        {
            foreach (var page in pages)
                this.Add(page);
        }

        /// <summary>
        /// Removes all items from the
        /// <see cref="T:System.Collections.IList">
        /// </see>.
        /// </summary>
        public virtual void Clear()
        {
            _owner.Controls.Clear();
        }

        /// <summary>
        /// Determines whether this instance contains the object.
        /// </summary>
        /// <param name="page">
        /// The page.
        /// </param>
        /// <returns>
        /// <c>
        /// true
        /// </c> if contains [the specified page]; otherwise,
        /// <c>
        /// false
        /// </c>.
        /// </returns>
        public bool Contains(TabPage page)
        {
            return _owner.Controls.Contains(page);
        }

        /// <summary>
        /// Determines whether the specified key contains key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <returns>
        /// <c>
        /// true
        /// </c> if the specified key contains key; otherwise,
        /// <c>
        /// false
        /// </c>.
        /// </returns>
        public virtual bool ContainsKey(string key)
        {
            return _owner.Controls.FindIndex(p => p.Name == key) > -1;

        }

        /// <summary>
        /// Returns an enumerator that iterates through a collection.
        /// </summary>
        /// <returns>
        /// An
        /// <see cref="T:System.Collections.IEnumerator">
        /// </see> object that can be used to iterate through the collection.
        /// </returns>
        public IEnumerator GetEnumerator()
        {
            return _owner.Controls.GetEnumerator();
        }

        /// <summary>
        /// Determines the index of a specific item in the
        /// <see cref="T:System.Collections.IList">
        /// </see>.
        /// </summary>
        /// <param name="value">
        /// The object to locate in the
        /// <see cref="T:System.Collections.IList">
        /// </see>.
        /// </param>
        /// <returns>
        /// The index of
        /// <paramref name="value">
        /// value
        /// </paramref> if found in the list; otherwise, -1.
        /// </returns>
        public int IndexOf(object value) => value is TabPage page ? IndexOf(page) : -1;

        /// <summary>
        /// Indexes the of.
        /// </summary>
        /// <param name="page">
        /// The page.
        /// </param>
        /// <returns>
        /// System.Int32.
        /// </returns>
        public int IndexOf(TabPage page)
        {
            return _owner.Controls.IndexOf(page);
        }

        /// <summary>
        /// Indexes the of key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <returns>
        /// System.Int32.
        /// </returns>
        public virtual int IndexOfKey(string key)
        {
            return _owner.Controls.FindIndex(p => p.Name == key);
        }

        /// <summary>
        /// Inserts the specified index.
        /// </summary>
        /// <param name="index">
        /// The index.
        /// </param>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        /// <param name="imageIndex">
        /// Index of the image.
        /// </param>
        public void Insert(int index, string key, string text, int imageIndex)
        {
            _owner.Controls.Insert(index, new TabPage() { Name = key, Text = text }); ;
        }

        /// <summary>
        /// Inserts the specified index.
        /// </summary>
        /// <param name="index">
        /// The index.
        /// </param>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        public void Insert(int index, string key, string text)
        {
            Insert(index, key, text, -1);
        }

        /// <summary>
        /// Inserts the specified index.
        /// </summary>
        /// <param name="index">
        /// The index.
        /// </param>
        /// <param name="tabPage">
        /// The tab page.
        /// </param>
        public void Insert(int index, TabPage tabPage)
        {
            _owner.Controls.Insert(index, tabPage);
        }

        /// <summary>
        /// Inserts the specified index.
        /// </summary>
        /// <param name="index">
        /// The index.
        /// </param>
        /// <param name="key">
        /// The key.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        /// <param name="imageKey">
        /// The image key.
        /// </param>
        public void Insert(int index, string key, string text, string imageKey)
        {
            Insert(index, key, text, -1);
        }

        /// <summary>
        /// Inserts the specified index.
        /// </summary>
        /// <param name="index">
        /// The index.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        public void Insert(int index, string text)
        {
            Insert(index, $"tabPage{Count}", text, -1);
        }

        /// <summary>
        /// Inserts an item to the
        /// <see cref="T:System.Collections.IList">
        /// </see> at the specified index.
        /// </summary>
        /// <param name="index">
        /// The zero-based index at which value should be inserted.
        /// </param>
        /// <param name="value">
        /// The object to insert into the
        /// <see cref="T:System.Collections.IList">
        /// </see>.
        /// </param>
        public void Insert(int index, object value) =>
            Insert(index, value as TabPage ?? throw new ArgumentException("Value must be a TabPage.", nameof(value)));

        /// <summary>
        /// Removes the specified value.
        /// </summary>
        /// <param name="value">
        /// The value.
        /// </param>
        public void Remove(TabPage value)
        {
            _owner.Controls.Remove(value);
        }

        /// <summary>
        /// Removes the
        /// <see cref="T:System.Collections.IList">
        /// </see> item at the specified index.
        /// </summary>
        /// <param name="index">
        /// The zero-based index of the item to remove.
        /// </param>
        public void RemoveAt(int index)
        {
            _owner.Controls.RemoveAt(index);
        }

        /// <summary>
        /// Removes the by key.
        /// </summary>
        /// <param name="key">
        /// The key.
        /// </param>
        public virtual void RemoveByKey(string key)
        {
            _owner.Controls.RemoveAt(_owner.Controls.FindIndex(p => p.Name == key));
        }

        int IList.Add(object value)
        {
            Add(value as TabPage ?? throw new ArgumentException("Value must be a TabPage.", nameof(value)));

            return Count - 1;
        }

        bool IList.Contains(object value) => value is TabPage page && Contains(page);

        /// <summary>
        /// Copies the pages into the given array starting at the given position.
        /// </summary>
        /// <param name="array">The array to copy into.</param>
        /// <param name="index">The position in the array to start at.</param>
        public void CopyTo(Array array, int index)
        {
            if (array == null)
            {
                throw new ArgumentNullException(nameof(array));
            }

            for (var i = 0; i < Count; i++)
            {
                array.SetValue(this[i], index + i);
            }
        }

        void ICollection.CopyTo(Array array, int index) => CopyTo(array, index);

        void IList.Remove(object value)
        {
            if (value is TabPage page)
            {
                Remove(page);
            }
        }
    }
}