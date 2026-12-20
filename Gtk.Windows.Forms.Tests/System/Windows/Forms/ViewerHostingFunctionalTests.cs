extern alias gtk;
#pragma warning disable CS0612

using System.Diagnostics;
using System.Reflection;

namespace System.Windows.Forms;

/// <summary>
/// Members and behaviour a document viewer hosted on the layer relies on: finding strip items by name, key events from a
/// strip text box, and node bounds in a tree. These tests show real windows and pump the main loop.
/// </summary>
[Collection("NonParallelCollection")]
public class ViewerHostingFunctionalTests
{
    private static bool PumpUntil(Func<bool> condition, int timeoutMs = 5000)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs)
        {
            Application.DoEvents();
            if (condition())
            {
                return true;
            }

            Threading.Thread.Sleep(15);
        }

        return condition();
    }

    private static void Describe(Gtk.Widget widget, Text.StringBuilder into)
    {
        into.Append(widget.GetType().Name).Append(':').Append(widget.AllocatedWidth).Append('x').Append(widget.AllocatedHeight).Append(';');
        for (var child = widget.FirstChild; child != null; child = child.NextSibling)
        {
            Describe(child, into);
        }
    }

    /// <summary>
    /// Waits for the layout of a shown form to come to rest: the form is mapped and allocated, and the allocation of
    /// every widget in it (and its client size) stayed the same for <paramref name="restMs" />. A fixed pump is not
    /// enough, because GTK settles the allocation over several frames and a display such as Broadway is slow to do it.
    /// </summary>
    private static void Settle(Form form, int restMs = 500, int timeoutMs = 20000)
    {
        var root = (Gtk.Widget)form.GtkControl;
        string Snapshot()
        {
            var text = new Text.StringBuilder();
            Describe(root, text);
            return text.Append(form.ClientSize).ToString();
        }

        Assert.True(PumpUntil(() => root.IsMapped && root.AllocatedWidth > 1 && root.AllocatedHeight > 1, timeoutMs), "the form was not mapped and allocated");
        var last = Snapshot();
        var rest = Stopwatch.StartNew();
        var total = Stopwatch.StartNew();
        while (rest.ElapsedMilliseconds < restMs)
        {
            Assert.True(total.ElapsedMilliseconds < timeoutMs, "the layout of the form did not come to rest: " + last);
            Application.DoEvents();
            Threading.Thread.Sleep(15);
            var now = Snapshot();
            if (now != last)
            {
                last = now;
                rest.Restart();
            }
        }
    }

    // The area a control really occupies in its container, from the GTK allocation (Control.Bounds does not follow a docked layout).
    private static Drawing.Rectangle OnScreenIn(Control control, Control container)
    {
        var widget = (Gtk.Widget)control.GtkControl;
        widget.TranslateCoordinates((Gtk.Widget)container.GtkControl, 0, 0, out var x, out var y);
        return new Drawing.Rectangle((int)x, (int)y, widget.AllocatedWidth, widget.AllocatedHeight);
    }

    [Fact]
    public void Margin_RaisesMarginChangedOnlyWhenTheValueChanges()
    {
        var control = new Panel();
        var raised = 0;
        control.MarginChanged += (s, e) => raised++;

        control.Margin = new Padding(30);
        control.Margin = new Padding(30);

        Assert.Equal(new Padding(30), control.Margin);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Padding_RaisesPaddingChangedOnlyWhenTheValueChanges()
    {
        var control = new Panel();
        var raised = 0;
        control.PaddingChanged += (s, e) => raised++;

        control.Padding = new Padding(4);
        control.Padding = new Padding(4);

        Assert.Equal(new Padding(4), control.Padding);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void ControlsFind_SearchesThePanelsOfASplitContainerAndThePagesOfATabControl()
    {
        var form = new Form();
        var split = new SplitContainer { Name = "split" };
        var inPanel1 = new Button { Name = "inPanel1" };
        var inPanel2 = new Button { Name = "inPanel2" };
        split.Panel1.Controls.Add(inPanel1);
        split.Panel2.Controls.Add(inPanel2);
        var tabs = new TabControl { Name = "tabs" };
        var page = new TabPage { Name = "page" };
        var inPage = new Button { Name = "inPage" };
        page.Controls.Add(inPage);
        tabs.TabPages.Add(page);
        split.Panel2.Controls.Add(tabs);
        form.Controls.Add(split);

        Assert.Same(inPanel1, Assert.Single(form.Controls.Find("inPanel1", true)));
        Assert.Same(inPanel2, Assert.Single(form.Controls.Find("inPanel2", true)));
        Assert.Same(page, Assert.Single(form.Controls.Find("page", true)));
        Assert.Same(inPage, Assert.Single(form.Controls.Find("inPage", true)));
        Assert.Empty(form.Controls.Find("inPage", false));
    }

    private sealed class LoadProbe : UserControl
    {
        public int Loads;
        public bool HadParentForm;

        protected override void OnLoad(EventArgs e)
        {
            Loads++;
            HadParentForm = ParentForm != null;
            base.OnLoad(e);
        }
    }

    [Fact]
    public void UserControl_RaisesLoadOnceWhenItsFormIsShown()
    {
        var form = new Form();
        var control = new LoadProbe();
        var loadEvents = 0;
        control.Load += (s, e) => loadEvents++;
        form.Controls.Add(control);
        try
        {
            Assert.Equal(0, control.Loads);

            form.Show();
            Assert.True(PumpUntil(() => control.Loads > 0));
            for (var i = 0; i < 20; i++)
            {
                Application.DoEvents();
            }

            Assert.Equal(1, control.Loads);
            Assert.Equal(1, loadEvents);
            Assert.True(control.HadParentForm);
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void ColorConverter_ParsesTheNamesAResourceStores()
    {
        _ = new Panel();

        var converter = global::System.ComponentModel.TypeDescriptor.GetConverter(typeof(global::System.Drawing.Color));

        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.Equal(global::System.Drawing.Color.Blue, converter.ConvertFromInvariantString("Blue"));
        Assert.Equal(global::System.Drawing.Color.FromArgb(255, 1, 2, 3), converter.ConvertFromInvariantString("255, 1, 2, 3"));
    }

    [Fact]
    public void TableLayoutSettings_CanBeReadFromTheTextADesignerResourceStores()
    {
        const string text = "<?xml version=\"1.0\" encoding=\"utf-16\"?><TableLayoutSettings><Controls /><Columns Styles=\"Percent,100\" /><Rows Styles=\"Percent,100\" /></TableLayoutSettings>";
        var converter = global::System.ComponentModel.TypeDescriptor.GetConverter(typeof(TableLayoutSettings));

        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.IsType<TableLayoutSettings>(converter.ConvertFromInvariantString(text));
    }

    [Fact]
    public void Dock_FillAddedBeforeTopAndBottomStrips_LeavesTheStripsTheirEdges()
    {
        // The order of PdfViewerControl.Designer.cs: the fill control first, then the top tool strip and the bottom status strip.
        var form = new Form { ClientSize = new Drawing.Size(600, 400) };
        var host = new UserControl { Dock = DockStyle.Fill };
        var fill = new SplitContainer { Dock = DockStyle.Fill };
        var top = new ToolStrip();
        top.Items.Add(new ToolStripButton { Text = "a" });
        var bottom = new StatusStrip();
        bottom.Items.Add(new ToolStripStatusLabel { Text = "ready" });
        host.Controls.Add(fill);
        host.Controls.Add(top);
        host.Controls.Add(bottom);
        form.Controls.Add(host);
        try
        {
            form.Show();
            Settle(form);

            Assert.Equal(DockStyle.Top, top.Dock);
            Assert.Equal(DockStyle.Bottom, bottom.Dock);
            var topArea = OnScreenIn(top, host);
            var bottomArea = OnScreenIn(bottom, host);
            var fillArea = OnScreenIn(fill, host);
            Assert.True(topArea.Y <= 1, "tool strip is not at the top: " + topArea);
            Assert.True(bottomArea.Bottom >= host.Height - 2 && bottomArea.Height < 60, "status strip is not at the bottom: " + bottomArea + " host " + host.Size);
            Assert.True(fillArea.Y >= topArea.Bottom - 1, "fill overlaps the tool strip: fill " + fillArea + " top " + topArea);
            Assert.True(fillArea.Bottom <= bottomArea.Y + 1, "fill overlaps the status strip: fill " + fillArea + " bottom " + bottomArea);
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void Dock_FillInsideATabPage_TracksThePageThroughAResize()
    {
        foreach (var kind in new[] { "tabs-in-form", "tabs-in-usercontrol", "tabs-in-split-in-form" })
        {
            var form = new Form { ClientSize = new Drawing.Size(1000, 700) };
            var tabs = new TabControl { Dock = DockStyle.Fill };
            var page = new TabPage("page");
            var inner = new UserControl { Dock = DockStyle.Fill };
            var innerFill = new Panel { Dock = DockStyle.Fill };
            inner.Controls.Add(innerFill);
            page.Controls.Add(inner);
            tabs.TabPages.Add(page);
            if (kind == "tabs-in-usercontrol")
            {
                var host = new UserControl { Dock = DockStyle.Fill };
                form.Controls.Add(host);
                host.Controls.Add(tabs);
            }
            else if (kind == "tabs-in-split-in-form")
            {
                var split = new SplitContainer { Dock = DockStyle.Fill };
                split.Panel2.Controls.Add(tabs);
                form.Controls.Add(split);
            }
            else
            {
                form.Controls.Add(tabs);
            }

            try
            {
                form.Show();
                Settle(form);
                var pageArea = OnScreenIn(page, form);
                var innerArea = OnScreenIn(inner, form);
                var fillArea = OnScreenIn(innerFill, form);
                Assert.True(Math.Abs(innerArea.Width - pageArea.Width) <= 4 && Math.Abs(innerArea.Height - pageArea.Height) <= 4,
                    $"{kind}: the control in the page is {innerArea}, the page {pageArea}");
                Assert.True(Math.Abs(fillArea.Width - innerArea.Width) <= 4 && Math.Abs(fillArea.Height - innerArea.Height) <= 4,
                    $"{kind}: the control in the user control is {fillArea}, the user control {innerArea}");

                form.Width += 100;
                form.Height += 60;
                Assert.True(PumpUntil(() => OnScreenIn(page, form).Width > pageArea.Width, 20000), $"{kind}: the page did not grow: {pageArea}");
                Settle(form);
                var grownPage = OnScreenIn(page, form);
                var grownInner = OnScreenIn(inner, form);
                Assert.True(grownPage.Width > pageArea.Width, $"{kind}: the page did not grow: {pageArea} -> {grownPage}");
                Assert.True(Math.Abs(grownInner.Width - grownPage.Width) <= 4 && Math.Abs(grownInner.Height - grownPage.Height) <= 4,
                    $"{kind}: after a resize the control in the page is {grownInner}, the page {grownPage}");
            }
            finally
            {
                form.Close();
            }
        }
    }

    [Fact]
    public void Dock_FillInsideASplitPanel_ShrinksWhenTheSplitterMoves()
    {
        var form = new Form { ClientSize = new Drawing.Size(1000, 700) };
        var split = new SplitContainer { Dock = DockStyle.Fill };
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var page = new TabPage("page");
        var inner = new UserControl { Dock = DockStyle.Fill };
        var innerFill = new Panel { Dock = DockStyle.Fill };
        inner.Controls.Add(innerFill);
        page.Controls.Add(inner);
        tabs.TabPages.Add(page);
        split.Panel2.Controls.Add(tabs);
        form.Controls.Add(split);
        try
        {
            form.Show();
            Settle(form);
            var before = OnScreenIn(inner, form);

            split.SplitterDistance = 700;
            Assert.True(PumpUntil(() => OnScreenIn(inner, form).Width < before.Width, 20000), $"the control did not shrink: {before}");
            Settle(form);

            var after = OnScreenIn(inner, form);
            var pageArea = OnScreenIn(page, form);
            var fillArea = OnScreenIn(innerFill, form);
            Assert.True(after.Width < before.Width, $"the control did not shrink: {before} -> {after}");
            Assert.True(Math.Abs(after.Width - pageArea.Width) <= 4, $"the control is {after}, its page {pageArea}");
            Assert.True(Math.Abs(fillArea.Width - after.Width) <= 4, $"the inner control is {fillArea}, the user control {after}");
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void UserControl_WithDockedChildren_DoesNotKeepTheSizeItsChildrenOnceHad()
    {
        // A viewer in the shape of PageViewer: docked scroll bars, a designed size larger than the room it is given.
        var form = new Form { ClientSize = new Drawing.Size(1000, 700) };
        var split = new SplitContainer { Dock = DockStyle.Fill };
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var page = new TabPage("page");
        var viewer = new UserControl { Dock = DockStyle.Fill, Size = new Drawing.Size(845, 600) };
        var hsb = new HScrollBar { Dock = DockStyle.Bottom, Size = new Drawing.Size(845, 17) };
        var vsb = new VScrollBar { Dock = DockStyle.Right, Size = new Drawing.Size(17, 600) };
        viewer.Controls.Add(vsb);
        viewer.Controls.Add(hsb);
        page.Controls.Add(viewer);
        tabs.TabPages.Add(page);
        split.Panel2.Controls.Add(tabs);
        form.Controls.Add(split);
        try
        {
            form.Show();
            Settle(form);
            var pageBefore = OnScreenIn(page, form);
            split.SplitterDistance = 600;
            Assert.True(PumpUntil(() => OnScreenIn(page, form).Width != pageBefore.Width, 20000), $"the page did not follow the splitter: {pageBefore}");
            Settle(form);

            var pageArea = OnScreenIn(page, form);
            var viewerArea = OnScreenIn(viewer, form);
            var hsbArea = OnScreenIn(hsb, form);
            var vsbArea = OnScreenIn(vsb, form);
            Assert.True(Math.Abs(viewerArea.Width - pageArea.Width) <= 4, $"the viewer is {viewerArea}, its page {pageArea}");
            Assert.True(Math.Abs(hsbArea.Width - viewerArea.Width) <= 4, $"the horizontal bar is {hsbArea}, the viewer {viewerArea}");
            Assert.True(Math.Abs(vsbArea.Right - viewerArea.Right) <= 4, $"the vertical bar is {vsbArea}, the viewer {viewerArea}");
        }
        finally
        {
            form.Close();
        }
    }

    private sealed class WhitePaintingUserControl : UserControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.White, 0, 0, Width, Height);
        }
    }

    [Fact]
    public void UserControl_Paint_DoesNotCoverItsDockedChildren()
    {
        var form = new Form { ClientSize = new Drawing.Size(300, 200) };
        Gtk.Windows.Forms.Automation.UiAutomation.Initialize();
        var viewer = new WhitePaintingUserControl { Dock = DockStyle.Fill };
        var bar = new VScrollBar { Dock = DockStyle.Right, Width = 17, Maximum = 100, LargeChange = 10 };
        viewer.Controls.Add(bar);
        form.Controls.Add(viewer);
        try
        {
            form.Show();
            Settle(form);
            using var shot = Gtk.Windows.Forms.Automation.UiCapture.Capture(form);
            var inBar = bar.Bounds;
            Assert.True(inBar.X >= 0 && inBar.Width > 0 && inBar.Right <= shot.Width && inBar.Y + 2 < shot.Height, $"capture {shot.Width}x{shot.Height}, bar {inBar}, form {form.ClientSize}");
            var pixel = shot.GetPixel(inBar.X + (inBar.Width / 2), inBar.Y + 2);
            Assert.False(pixel.R == 255 && pixel.G == 255 && pixel.B == 255, $"the scroll bar is covered by the user control paint: {pixel} at {inBar}");
        }
        finally
        {
            form.Close();
        }
    }

    // Re-applies the unchanged bounds of its child while painting, as a viewer that keeps a floating editor over its content does.
    private sealed class RepositioningUserControl : UserControl
    {
        public Control? Child;
        public int Paints;

        protected override void OnPaint(PaintEventArgs e)
        {
            Paints++;
            e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.White, 0, 0, Width, Height);
            Child?.SetBounds(40, 30, 80, 40);
        }
    }

    [Fact]
    public void UserControl_ChildBoundsReappliedUnchangedDuringPaint_KeepTheChildDrawn()
    {
        var form = new Form { ClientSize = new Drawing.Size(300, 200) };
        Gtk.Windows.Forms.Automation.UiAutomation.Initialize();
        var viewer = new RepositioningUserControl { Dock = DockStyle.Fill };
        var child = new Panel { BackColor = Drawing.Color.Red };
        viewer.Controls.Add(child);
        child.SetBounds(40, 30, 80, 40);
        form.Controls.Add(viewer);
        try
        {
            form.Show();
            Settle(form);
            viewer.Child = child;
            viewer.Invalidate();
            var paints = viewer.Paints;
            Assert.True(PumpUntil(() => viewer.Paints > paints), "the user control did not paint again");

            // An unchanged size must not queue a new allocation: GTK skips drawing a widget without a current
            // allocation, so a resize queued from inside the paint hid every child of the user control.
            using var shot = Gtk.Windows.Forms.Automation.UiCapture.Capture(viewer);
            var pixel = shot.GetPixel(40 + 40, 30 + 20);
            Assert.True(pixel.R > 200 && pixel.G < 80 && pixel.B < 80, $"the child is not drawn: {pixel}");
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void ListViewItem_Bounds_AreTheTileOfAnOwnerDrawnListView()
    {
        var form = new Form { ClientSize = new Drawing.Size(400, 400) };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Tile, OwnerDraw = true, TileSize = new Drawing.Size(134, 100) };
        list.Items.Add("1");
        list.Items.Add("2");
        form.Controls.Add(list);
        try
        {
            form.Show();
            Settle(form);
            var first = list.Items[0].Bounds;
            var second = list.Items[1].Bounds;
            Assert.Equal(new Drawing.Size(134, 100), first.Size);
            Assert.Equal(new Drawing.Size(134, 100), second.Size);
            Assert.NotEqual(first.Location, second.Location);
            Assert.True(first.X >= 0 && first.Y >= 0 && first.Right <= list.Width, $"first tile {first}, list {list.Size}");
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void Form_ClientSize_ResizesAShownForm()
    {
        var form = new Form { ClientSize = new Drawing.Size(600, 400) };
        var panel = new Panel { Dock = DockStyle.Fill };
        form.Controls.Add(panel);
        try
        {
            form.Show();
            Settle(form);
            var start = form.ClientSize;

            form.ClientSize = new Drawing.Size(start.Width + 200, start.Height + 100);
            PumpUntil(() => form.ClientSize == new Drawing.Size(start.Width + 200, start.Height + 100), 20000);
            Settle(form);
            var grown = form.ClientSize;
            Assert.True(Math.Abs(grown.Width - (start.Width + 200)) <= 2 && Math.Abs(grown.Height - (start.Height + 100)) <= 2, $"{start} -> {grown}");
            Assert.True(OnScreenIn(panel, form).Width >= grown.Width - 2, $"panel {OnScreenIn(panel, form)}, client {grown}");

            form.ClientSize = new Drawing.Size(start.Width - 150, start.Height - 80);
            PumpUntil(() => form.ClientSize == new Drawing.Size(start.Width - 150, start.Height - 80), 20000);
            Settle(form);
            var shrunk = form.ClientSize;
            Assert.True(Math.Abs(shrunk.Width - (start.Width - 150)) <= 2 && Math.Abs(shrunk.Height - (start.Height - 80)) <= 2, $"{grown} -> {shrunk}");
            Assert.True(Math.Abs(OnScreenIn(panel, form).Width - shrunk.Width) <= 2, $"panel {OnScreenIn(panel, form)}, client {shrunk}");
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void Resize_IsRaisedWhenTheLayoutChangesTheSizeOfAControl()
    {
        var form = new Form { ClientSize = new Drawing.Size(600, 400) };
        var panel = new Panel { Dock = DockStyle.Fill };
        var leaf = new Button { Dock = DockStyle.Top, Height = 30 };
        panel.Controls.Add(leaf);
        form.Controls.Add(panel);
        var resized = 0;
        var changed = 0;
        var leafResized = 0;
        var leafWidthSeenByPanel = -1;
        var panelWidthSeen = -1;
        panel.Resize += (s, e) =>
        {
            resized++;
            leafWidthSeenByPanel = leaf.Width;
            panelWidthSeen = panel.Width;
        };
        panel.SizeChanged += (s, e) => changed++;
        leaf.Resize += (s, e) => leafResized++;
        try
        {
            form.Show();
            Settle(form);
            var baseline = (resized, changed, leafResized);

            form.ClientSize = new Drawing.Size(800, 500);
            Assert.True(PumpUntil(() => resized > baseline.resized && changed > baseline.changed && leafResized > baseline.leafResized, 20000), "the layout did not resize the panel");
            Settle(form);

            Assert.True(resized > baseline.resized, "Resize was not raised for the panel");
            Assert.True(changed > baseline.changed, "SizeChanged was not raised for the panel");
            Assert.True(leafResized > baseline.leafResized, "Resize was not raised for the docked child");
            Assert.True(panelWidthSeen == leafWidthSeenByPanel, $"panel {panelWidthSeen}, leaf {leafWidthSeenByPanel}");
            var raisedAfterResize = (resized, leafResized);

            PumpUntil(() => false, 400);
            Assert.Equal(raisedAfterResize, (resized, leafResized));
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void Form_StartPositionCenterScreen_IsAppliedOnWhateverBackendRuns()
    {
        // On a Wayland session the X11 centering path used to be taken because the X11 entry points exist in the
        // library, and it crashed the process natively.
        var form = new Form { ClientSize = new Drawing.Size(500, 300), StartPosition = FormStartPosition.CenterScreen };
        try
        {
            form.Show();
            Settle(form);
            Assert.True(form.Visible);
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void ToolStripItemCollection_Find_MatchesTheNameAndSearchesDropDowns()
    {
        var strip = new ToolStrip();
        var button = new ToolStripButton { Name = "tsbNext" };
        var menu = new ToolStripMenuItem { Name = "menuFile" };
        var nested = new ToolStripMenuItem { Name = "menuOpen" };
        menu.DropDownItems.Add(nested);
        strip.Items.Add(button);
        strip.Items.Add(menu);

        Assert.Same(button, Assert.Single(strip.Items.Find("tsbNext", false)));
        Assert.Same(button, Assert.Single(strip.Items.Find("TSBNEXT", false)));
        Assert.Empty(strip.Items.Find("menuOpen", false));
        Assert.Same(nested, Assert.Single(strip.Items.Find("menuOpen", true)));
        Assert.Empty(strip.Items.Find("missing", true));
        Assert.Throws<ArgumentNullException>(() => strip.Items.Find(null!, true));
    }

    [Fact]
    public void ToolStripTextBox_RaisesKeyDownWhenAKeyIsPressedInItsEntry()
    {
        var strip = new ToolStrip();
        var box = new ToolStripTextBox { Name = "txtPage" };
        strip.Items.Add(box);
        var form = new Form();
        form.Controls.Add(strip);
        Keys? pressed = null;
        box.KeyDown += (s, e) => pressed = e.KeyCode;
        try
        {
            form.Show();
            Assert.True(PumpUntil(() => box.entry.AllocatedWidth > 1));

            // What the entry's key controller calls with GTK's Return keyval (0xff0d).
            Assert.False(box.HandleEntryKeyPressed(0xff0d, 36, default));

            Assert.Equal(Keys.Return, pressed);
        }
        finally
        {
            form.Close();
        }
    }

    [Fact]
    public void TreeNode_Bounds_LocatesTheRowInTheTree()
    {
        var form = new Form { ClientSize = new Drawing.Size(300, 300) };
        var tree = new TreeView { Dock = DockStyle.Fill };
        var first = tree.Nodes.Add("first");
        var second = tree.Nodes.Add("second");
        form.Controls.Add(tree);
        try
        {
            form.Show();
            Assert.True(PumpUntil(() => tree.Widget is { } w && w.AllocatedHeight >= 300));
            Application.DoEvents();

            var a = first.Bounds;
            var b = second.Bounds;

            Assert.True(a.Width > 0 && a.Height > 0, "first row has no area: " + a);
            Assert.True(b.Y > a.Y, "second row is not below the first: " + a + " " + b);
            Assert.Equal(Drawing.Rectangle.Empty, new TreeNode("detached").Bounds);
        }
        finally
        {
            form.Close();
        }
    }
}
