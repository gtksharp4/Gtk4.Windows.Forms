extern alias gtk;
using System.Windows.Forms;
using Bitmap = gtk::System.Drawing.Bitmap;
using Color = global::System.Drawing.Color;
using Graphics = gtk::System.Drawing.Graphics;
using Point = global::System.Drawing.Point;
using Rectangle = global::System.Drawing.Rectangle;
using Size = global::System.Drawing.Size;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// Members the PdfViewerLibrary needs from WinForms. Expected values come from running the same code against
/// the real WinForms (net10.0-windows): where a test says "oracle", the value was observed there.
/// </summary>
[Collection("NonParallelCollection")]
public class WinFormsGapMembersFunctionalTests
{
    public WinFormsGapMembersFunctionalTests() => Application.Init();

    private static bool Pump(Func<bool> condition, int timeoutMs = 5000) =>
        global::System.Windows.Forms.AnchorBaselineTestSupport.PumpUntil(condition, timeoutMs);

    private static Form Show(Control child, int width = 300, int height = 200)
    {
        var form = new Form { ClientSize = new Size(width, height) };
        form.Controls.Add(child);
        form.Show();
        return form;
    }

    // ---- ContainerControl.ParentForm -------------------------------------

    [Fact]
    public void ParentForm_OfAUserControlNestedInAPanel_IsTheForm()
    {
        // Oracle: a UserControl in a TabPage of a TabControl on a Form reports the form even before it is shown.
        using var form = new Form();
        var panel = new Panel();
        var userControl = new UserControl();
        panel.Controls.Add(userControl);
        form.Controls.Add(panel);

        Assert.Same(form, userControl.ParentForm);
    }

    [Fact]
    public void ParentForm_OfAContainerNotOnAForm_IsNull()
    {
        using var userControl = new UserControl();

        Assert.Null(userControl.ParentForm);
    }

    [Fact]
    public void ParentForm_OfATopLevelForm_IsNull()
    {
        // Oracle: form.ParentForm == null for a top-level form.
        using var form = new Form();

        Assert.Null(form.ParentForm);
    }

    // ---- ListView.TileSize -----------------------------------------------

    [Fact]
    public void TileSize_DefaultsToEmpty_AndRoundTrips()
    {
        // Oracle: default {Width=0, Height=0}; assigning (134, 100) reads back (134, 100).
        using var list = new ListView();

        Assert.Equal(Size.Empty, list.TileSize);
        list.TileSize = new Size(134, 100);
        Assert.Equal(new Size(134, 100), list.TileSize);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    public void TileSize_RejectsNonPositiveDimensions(int width, int height)
    {
        // Oracle: ArgumentOutOfRangeException for (0, 10).
        using var list = new ListView();

        Assert.Throws<ArgumentOutOfRangeException>(() => list.TileSize = new Size(width, height));
    }

    // ---- Form.AutoScaleBaseSize ------------------------------------------

    [Fact]
    public void AutoScaleBaseSize_RoundTripsAndHasAPositiveDefault()
    {
        // Oracle: default (6, 16) with Segoe UI 9pt (font dependent); after assigning (5, 13) it reads (5, 13).
        using var form = new Form();

#pragma warning disable CS0618
        Assert.True(form.AutoScaleBaseSize.Width > 0 && form.AutoScaleBaseSize.Height > 0,
            $"default {form.AutoScaleBaseSize}");
        form.AutoScaleBaseSize = new Size(5, 13);
        Assert.Equal(new Size(5, 13), form.AutoScaleBaseSize);
#pragma warning restore CS0618
    }

    // ---- ControlPaint ----------------------------------------------------

    private static readonly Color Background = Color.FromArgb(200, 200, 200);

    private static Bitmap Draw(Action<Graphics> draw, int size = 40)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Background);
        draw(g);
        return bmp;
    }

    private static bool IsInked(Bitmap bmp, int x, int y) => bmp.GetPixel(x, y) != Background;

    private const Border3DSide Edges = Border3DSide.Left | Border3DSide.Top | Border3DSide.Right | Border3DSide.Bottom;

    [Fact]
    public void DrawBorder3D_WithSides_DrawsOnlyTheRequestedSides()
    {
        // Oracle (WinForms): Border3DSide selects the edges; the others, and the interior, stay untouched.
        var rect = new Rectangle(5, 5, 30, 25);

        using var top = Draw(g => ControlPaint.DrawBorder3D(g, rect, Border3DStyle.Raised, Border3DSide.Top));

        Assert.True(IsInked(top, 15, 5), "top edge missing");
        Assert.False(IsInked(top, 5, 15), "left edge must not be drawn");
        Assert.False(IsInked(top, 34, 15), "right edge must not be drawn");
        Assert.False(IsInked(top, 15, 29), "bottom edge must not be drawn");
        Assert.False(IsInked(top, 15, 15), "interior must not be drawn");
    }

    [Fact]
    public void DrawBorder3D_FourEdges_DrawsAllEdgesButNotTheInterior()
    {
        var rect = new Rectangle(5, 5, 30, 25);

        using var all = Draw(g => ControlPaint.DrawBorder3D(g, rect, Border3DStyle.Sunken, Edges));

        Assert.True(IsInked(all, 15, 5), "top");
        Assert.True(IsInked(all, 5, 15), "left");
        Assert.True(IsInked(all, 34, 15), "right");
        Assert.True(IsInked(all, 15, 29), "bottom");
        Assert.False(IsInked(all, 15, 15), "interior must stay untouched without Border3DSide.Middle");
    }

    [Fact]
    public void DrawBorder3D_All_IncludesMiddle_SoItFillsTheInteriorWithTheFaceColour_ButTheOverloadWithoutSidesDoesNot()
    {
        // Oracle: Border3DSide.All is 0x80F, i.e. it includes Middle; the interior pixel (15,15) becomes
        // the control face colour (240,240,240). The overloads without sides draw the four edges only, as in WinForms.
        var rect = new Rectangle(5, 5, 30, 25);

        using var viaAll = Draw(g => ControlPaint.DrawBorder3D(g, rect, Border3DStyle.Raised, Border3DSide.All));
        using var viaDefault = Draw(g => ControlPaint.DrawBorder3D(g, rect, Border3DStyle.Raised));

        Assert.Equal(global::System.Drawing.SystemColors.Control.R, viaAll.GetPixel(15, 15).R);
        Assert.NotEqual(viaAll.GetPixel(15, 15), viaDefault.GetPixel(15, 15));
        Assert.False(IsInked(viaDefault, 15, 15));
    }

    [Fact]
    public void DrawBorder3D_Middle_FillsTheInteriorOnItsOwn()
    {
        var rect = new Rectangle(5, 5, 30, 25);

        using var withMiddle = Draw(g => ControlPaint.DrawBorder3D(g, rect, Border3DStyle.Raised,
            Border3DSide.Left | Border3DSide.Middle));

        Assert.True(IsInked(withMiddle, 15, 15), "Middle must paint the face colour inside the rectangle");
        Assert.False(IsInked(withMiddle, 15, 4), "nothing outside the rectangle");
    }

    [Fact]
    public void DrawBorder3D_OverloadsAgree()
    {
        var rect = new Rectangle(5, 5, 30, 25);

        using var viaRect = Draw(g => ControlPaint.DrawBorder3D(g, rect, Border3DStyle.Raised, Border3DSide.Left | Border3DSide.Top));
        using var viaInts = Draw(g => ControlPaint.DrawBorder3D(g, 5, 5, 30, 25, Border3DStyle.Raised, Border3DSide.Left | Border3DSide.Top));

        for (var x = 0; x < 40; x++)
        {
            for (var y = 0; y < 40; y++)
            {
                Assert.Equal(viaRect.GetPixel(x, y), viaInts.GetPixel(x, y));
            }
        }
    }

    [Fact]
    public void DrawComboButton_DrawsAFaceAndADownArrow()
    {
        // Rectangle (5,5,20,20): the arrow is 11 wide and 6 tall, centred at x=14 (Gtk.Drawing anti-aliases
        // horizontal lines across two pixel rows, so the checks look at a band, not at one pixel).
        var rect = new Rectangle(5, 5, 20, 20);

        using var normal = Draw(g => ControlPaint.DrawComboButton(g, rect, ButtonState.Normal));

        Assert.True(DarkCount(normal, 14, 10, 18) >= 4, "arrow body missing in the centre column");
        Assert.Equal(0, DarkCount(normal, 8, 10, 18));
        Assert.Equal(0, DarkCount(normal, 20, 10, 18));
        Assert.True(IsInked(normal, 5, 15), "button border");
    }

    private static int DarkCount(Bitmap bmp, int x, int fromY, int toY)
    {
        var n = 0;
        for (var y = fromY; y <= toY; y++)
        {
            if (bmp.GetPixel(x, y).R < 150) n++;
        }
        return n;
    }

    [Fact]
    public void DrawComboButton_PushedAndInactiveLookDifferent()
    {
        var rect = new Rectangle(5, 5, 20, 20);

        using var normal = Draw(g => ControlPaint.DrawComboButton(g, rect, ButtonState.Normal));
        using var pushed = Draw(g => ControlPaint.DrawComboButton(g, 5, 5, 20, 20, ButtonState.Pushed));
        using var inactive = Draw(g => ControlPaint.DrawComboButton(g, rect, ButtonState.Inactive));

        Assert.False(SamePixels(normal, pushed), "pushed must look different from normal");
        Assert.False(SamePixels(normal, inactive), "inactive must look different from normal");
        Assert.True(DarkCount(inactive, 14, 10, 18) < DarkCount(normal, 14, 10, 18), "a disabled arrow is lighter");
    }

    private static bool SamePixels(Bitmap a, Bitmap b)
    {
        for (var x = 0; x < 40; x++)
        {
            for (var y = 0; y < 40; y++)
            {
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
            }
        }
        return true;
    }

    [Fact]
    public void DrawReversibleFrame_IsANoOpThatDoesNotThrow()
    {
        // Deviation (docs/EMULATION-GAPS.md): WinForms XORs onto the screen, GTK 4 cannot.
        ControlPaint.DrawReversibleFrame(new Rectangle(10, 10, 50, 50), Color.White, FrameStyle.Dashed);
        ControlPaint.DrawReversibleFrame(Rectangle.Empty, Color.Black, FrameStyle.Thick);
    }

    // ---- TreeView --------------------------------------------------------

    private static (Form Form, TreeView Tree, TreeNode Root) LazyTree(List<string> log, Action<TreeViewCancelEventArgs>? beforeExpand = null)
    {
        var tree = new TreeView { Size = new Size(180, 150) };
        var root = tree.Nodes.Add("root");
        root.Nodes.Add("dummy");
        tree.BeforeExpand += (_, e) =>
        {
            log.Add($"BeforeExpand {e.Node!.Text} {e.Action} cancel={e.Cancel}");
            beforeExpand?.Invoke(e);
            if (!e.Cancel)
            {
                e.Node.Nodes.Clear();
                e.Node.Nodes.Add("child1");
                e.Node.Nodes.Add("child2");
            }
        };
        tree.AfterExpand += (_, e) => log.Add($"AfterExpand {e.Node!.Text} {e.Action} expanded={e.Node.IsExpanded} children={e.Node.Nodes.Count}");
        var form = Show(tree);
        Pump(() => tree.Widget!.IsMapped);
        return (form, tree, root);
    }

    [Fact]
    public void BeforeExpand_RunsBeforeTheExpansion_AndLazilyAddedChildrenAppear()
    {
        // Oracle: "BeforeExpand root Expand cancel=False exp=False" then "AfterExpand root Expand exp=True kids=2".
        var log = new List<string>();
        var (form, _, root) = LazyTree(log);
        using (form)
        {
            root.Expand();
            Pump(() => log.Count >= 2, 2000);

            Assert.Equal(
                new[]
                {
                    "BeforeExpand root Expand cancel=False",
                    "AfterExpand root Expand expanded=True children=2",
                },
                log);
            Assert.True(root.IsExpanded);
        }
    }

    [Fact]
    public void BeforeExpand_Cancel_KeepsTheNodeCollapsed()
    {
        var log = new List<string>();
        var (form, _, root) = LazyTree(log, e => e.Cancel = true);
        using (form)
        {
            root.Expand();
            Pump(() => false, 300);

            Assert.Equal(new[] { "BeforeExpand root Expand cancel=False" }, log);
            Assert.False(root.IsExpanded);
        }
    }

    [Fact]
    public void NodeMouseClick_ReportsTheNodeButtonClicksAndPosition()
    {
        var tree = new TreeView { Size = new Size(180, 150) };
        var first = tree.Nodes.Add("first");
        var second = tree.Nodes.Add("second");
        TreeNodeMouseClickEventArgs? seen = null;
        tree.NodeMouseClick += (_, e) => seen = e;
        using var form = Show(tree);
        Pump(() => tree.Widget!.IsMapped && tree.Widget.AllocatedHeight > 20);

        // Row 0 is the first ~20 px; (30, 6) is inside it.
        tree.HandleNodeMouseClick(MouseButtons.Left, 1, 30, 6);

        Assert.NotNull(seen);
        Assert.Same(first, seen!.Node);
        Assert.Equal(MouseButtons.Left, seen.Button);
        Assert.Equal(1, seen.Clicks);
        Assert.Equal(30, seen.X);
        Assert.Equal(6, seen.Y);
        Assert.NotSame(second, seen.Node);
    }

    [Fact]
    public void NodeMouseClick_OnEmptySpace_IsNotRaised()
    {
        var tree = new TreeView { Size = new Size(180, 150) };
        tree.Nodes.Add("only");
        var raised = 0;
        tree.NodeMouseClick += (_, _) => raised++;
        using var form = Show(tree);
        Pump(() => tree.Widget!.IsMapped && tree.Widget.AllocatedHeight > 20);

        tree.HandleNodeMouseClick(MouseButtons.Left, 1, 30, 140);

        Assert.Equal(0, raised);
    }

    // ---- TabControl ------------------------------------------------------

    private static (Form Form, TabControl Tabs, List<string> Log) Tabs()
    {
        var log = new List<string>();
        var tabs = new TabControl { Size = new Size(250, 150) };
        tabs.TabPages.Add("a");
        tabs.TabPages.Add("b");
        tabs.TabPages.Add("c");
        tabs.Deselecting += (_, e) => log.Add($"Deselecting {e.TabPageIndex} {e.Action}");
        tabs.Selecting += (_, e) => log.Add($"Selecting {e.TabPageIndex} {e.Action}");
        tabs.Deselected += (_, e) => log.Add($"Deselected {e.TabPageIndex} {e.Action}");
        tabs.Selected += (_, e) => log.Add($"Selected {e.TabPageIndex} {e.Action}");
        tabs.SelectedIndexChanged += (_, _) => log.Add($"SelectedIndexChanged {tabs.SelectedIndex}");
        var form = Show(tabs);
        Pump(() => tabs.Widget!.IsMapped);
        Pump(() => false, 200);
        log.Clear();
        return (form, tabs, log);
    }

    [Fact]
    public void TabControl_SelectingAnotherTab_RaisesTheEventsInTheWinFormsOrder()
    {
        // Oracle: Deselecting 0, Deselected 0, Selecting 1, Selected 1, SelectedIndexChanged 1.
        var (form, tabs, log) = Tabs();
        using (form)
        {
            tabs.SelectedIndex = 1;
            Pump(() => log.Count >= 5, 2000);

            Assert.Equal(
                new[]
                {
                    "Deselecting 0 Deselecting",
                    "Deselected 0 Deselected",
                    "Selecting 1 Selecting",
                    "Selected 1 Selected",
                    "SelectedIndexChanged 1",
                },
                log);
        }
    }

    [Fact]
    public void TabControl_SelectedTab_SelectsThePage()
    {
        var (form, tabs, log) = Tabs();
        using (form)
        {
            tabs.SelectedTab = tabs.TabPages[2];
            Pump(() => tabs.SelectedIndex == 2, 2000);

            Assert.Equal(2, tabs.SelectedIndex);
            Assert.Same(tabs.TabPages[2], tabs.SelectedTab);
            Assert.Contains("Selected 2 Selected", log);
        }
    }

    [Fact]
    public void TabControl_CancellingSelecting_RevertsTheSelection()
    {
        // Oracle: Deselecting 1, Deselected 1, Selecting 0 (cancelled); SelectedIndex is back to 1 and neither
        // Selected nor SelectedIndexChanged is raised.
        var (form, tabs, log) = Tabs();
        using (form)
        {
            tabs.SelectedIndex = 1;
            Pump(() => log.Count >= 5, 2000);
            log.Clear();
            tabs.Selecting += (_, e) => e.Cancel = e.TabPageIndex == 0;

            tabs.SelectedIndex = 0;
            Pump(() => false, 300);

            Assert.Equal(new[] { "Deselecting 1 Deselecting", "Deselected 1 Deselected", "Selecting 0 Selecting" }, log);
            Assert.Equal(1, tabs.SelectedIndex);
        }
    }

    [Fact]
    public void TabControl_CancellingDeselecting_KeepsTheTabAndStopsThere()
    {
        var (form, tabs, log) = Tabs();
        using (form)
        {
            tabs.Deselecting += (_, e) => e.Cancel = true;

            tabs.SelectedIndex = 2;
            Pump(() => false, 300);

            Assert.Equal(new[] { "Deselecting 0 Deselecting" }, log);
            Assert.Equal(0, tabs.SelectedIndex);
        }
    }

    // ---- ListView --------------------------------------------------------

    [Fact]
    public void ListView_OwnerDraw_RaisesDrawItemForEachItemWithItsGraphics()
    {
        var list = new ListView
        {
            Size = new Size(300, 200),
            View = View.Tile,
            OwnerDraw = true,
            TileSize = new Size(134, 100),
        };
        var drawn = new List<(string Text, Rectangle Bounds, bool HasGraphics, int Index)>();
        list.DrawItem += (_, e) => drawn.Add((e.Item.Text, e.Bounds, e.Graphics != null, e.ItemIndex));
        list.Items.Add(new ListViewItem("one"));
        list.Items.Add(new ListViewItem("two"));
        using var form = Show(list, 400, 300);

        Assert.True(Pump(() => drawn.Select(d => d.Text).Distinct().Count() == 2),
            "DrawItem was not raised for both items: " + string.Join(",", drawn.Select(d => d.Text)));
        Assert.All(drawn, d => Assert.True(d.HasGraphics));
        Assert.All(drawn, d => Assert.True(d.Bounds.Width > 0 && d.Bounds.Height > 0));
        Assert.Equal(new Size(134, 100), drawn[0].Bounds.Size);
        Assert.Equal(0, drawn.First(d => d.Text == "one").Index);
        Assert.Equal(1, drawn.First(d => d.Text == "two").Index);
    }

    [Fact]
    public void ListView_OwnerDraw_RaisesDrawItemAgainAfterInvalidate()
    {
        var list = new ListView { Size = new Size(300, 200), View = View.Tile, OwnerDraw = true, TileSize = new Size(134, 100) };
        var count = 0;
        list.DrawItem += (_, _) => count++;
        list.Items.Add(new ListViewItem("one"));
        using var form = Show(list, 400, 300);
        Assert.True(Pump(() => count > 0));
        Pump(() => false, 300);

        var before = count;
        list.Invalidate();
        Assert.True(Pump(() => count > before), "Invalidate() did not redraw the owner-draw cell");

        before = count;
        list.Invalidate(new Rectangle(0, 0, 50, 50));
        Assert.True(Pump(() => count > before), "Invalidate(Rectangle) did not redraw the owner-draw cell");
    }

    private sealed class LazyTreeView : TreeView
    {
        public int Expands;

        protected override void OnBeforeExpand(TreeViewCancelEventArgs e)
        {
            Expands++;
            base.OnBeforeExpand(e);
        }
    }

    [Fact]
    public void BeforeExpand_SubclassOverride_RunsWithoutAnEventHandler()
    {
        var tree = new LazyTreeView { Size = new Size(200, 200) };
        var root = tree.Nodes.Add("root");
        root.Nodes.Add("child");
        using var form = Show(tree);
        Pump(() => tree.Widget!.IsMapped);

        root.Expand();
        Assert.True(Pump(() => tree.Expands > 0), "OnBeforeExpand override was not called");
    }

    [Fact]
    public void TabControl_RemovingAPageBeforeTheSelectedOne_DeselectingReportsTheRealPreviousPage()
    {
        var (form, tabs, log) = Tabs();
        using (form)
        {
            tabs.SelectedIndex = 1;
            Pump(() => log.Count >= 5, 2000);
            var b = tabs.TabPages[1];
            tabs.TabPages.RemoveAt(0);
            Pump(() => false, 200);
            log.Clear();

            tabs.SelectedIndex = 1;
            Pump(() => log.Count >= 5, 2000);

            Assert.Equal("Deselecting 0 Deselecting", log[0]);
            Assert.Same(b, tabs.TabPages[0]);
        }
    }

    private static Bitmap Swatch(int size) => new(size, size);

    [Fact]
    public void ListView_ReplacingLargeImageList_UpdatesTheExistingItems()
    {
        using var small = new ImageList { ImageSize = new Size(16, 16) };
        small.Images.Add(Swatch(16));
        var list = new ListView { Size = new Size(300, 200), View = View.LargeIcon, LargeImageList = small };
        var item = new ListViewItem("pic") { ImageIndex = 0 };
        list.Items.Add(item);
        using var form = Show(list, 400, 300);
        Pump(() => item._flowBoxChild != null && item._flowBoxChild.IsRealized);
        var before = item._flowBoxChild;
        Assert.Equal(16 + 40, before!.WidthRequest);

        using var large = new ImageList { ImageSize = new Size(64, 64) };
        large.Images.Add(Swatch(64));
        list.LargeImageList = large;
        Pump(() => !ReferenceEquals(item._flowBoxChild, before));

        Assert.NotSame(before, item._flowBoxChild);
        Assert.Equal(64 + 40, item._flowBoxChild!.WidthRequest);
    }

    [Fact]
    public void ListView_AddingAnImageToTheLargeImageList_UpdatesTheExistingItems()
    {
        using var images = new ImageList { ImageSize = new Size(32, 32) };
        var list = new ListView { Size = new Size(300, 200), View = View.LargeIcon, LargeImageList = images };
        var item = new ListViewItem("pic") { ImageIndex = 0 };
        list.Items.Add(item);
        using var form = Show(list, 400, 300);
        Pump(() => item._flowBoxChild != null && item._flowBoxChild.IsRealized);
        var before = item._flowBoxChild;

        images.Images.Add(Swatch(32));
        Pump(() => !ReferenceEquals(item._flowBoxChild, before));

        Assert.NotSame(before, item._flowBoxChild);
    }
}
