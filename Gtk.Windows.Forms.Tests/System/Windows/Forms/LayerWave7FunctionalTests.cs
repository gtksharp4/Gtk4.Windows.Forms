extern alias gtk;
using System.Reflection;
using System.Windows.Forms;
using gtk::System.Drawing.Printing;
using Size = global::System.Drawing.Size;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// WinForms behaviour closed in wave 7 (docs/EMULATION-GAPS.md). Oracle values come from real WinForms
/// (net10.0-windows) observed with a scratch console application.
/// </summary>
[Collection("NonParallelCollection")]
public class LayerWave7FunctionalTests
{
    public LayerWave7FunctionalTests() => Application.Init();

    private static bool Pump(Func<bool> condition, int timeoutMs = 5000) =>
        global::System.Windows.Forms.AnchorBaselineTestSupport.PumpUntil(condition, timeoutMs);

    // PrinterSettings.PrinterName -> GtkPrintSettings "printer"

    [Fact]
    public void PrintSettings_CarryThePrinterName()
    {
        var settings = new PrinterSettings { PrinterName = "Microsoft Print to PDF" };

        using var gtkSettings = PrintDialog.CreateGtkPrintSettings(settings);

        Assert.Equal("Microsoft Print to PDF", gtkSettings.Printer);
    }

    [Fact]
    public void PrintSettings_WithoutAPrinterName_LeaveThePrinterToGtk()
    {
        using var none = PrintDialog.CreateGtkPrintSettings(new PrinterSettings());
        using var blank = PrintDialog.CreateGtkPrintSettings(new PrinterSettings { PrinterName = "  " });

        Assert.Null(none.Printer);
        Assert.Null(blank.Printer);
    }

    [Fact]
    public void PrintDialog_UsesThePrinterNameOfTheDocument()
    {
        var document = new PrintDocument();
        document.PrinterSettings.PrinterName = "Some Printer";
        using var dialog = new PrintDialog { Document = document };

        Assert.Equal("Some Printer", dialog.PrinterSettings.PrinterName);
        using var gtkSettings = PrintDialog.CreateGtkPrintSettings(dialog.PrinterSettings);
        Assert.Equal("Some Printer", gtkSettings.Printer);
    }

    // ListBox: WinForms has no selection until the user (or code) makes one

    [Fact]
    public void ListBox_ShownOnAForm_HasNoSelection()
    {
        var list = new ListBox { Size = new Size(120, 100) };
        list.Items.AddRange(new object[] { "a", "b", "c" });
        var changes = 0;
        list.SelectedIndexChanged += (s, e) => changes++;
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(list);

        form.Show();
        Assert.True(Pump(() => list.self.ListBox.IsMapped));
        Pump(() => false, 300);

        Assert.Equal(-1, list.SelectedIndex);
        Assert.Empty(list.SelectedItems);
        Assert.Empty(list.SelectedIndices);
        Assert.Null(list.SelectedItem);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ListBox_ShownOnAForm_KeepsASelectionMadeBeforeShow()
    {
        var list = new ListBox { Size = new Size(120, 100) };
        list.Items.AddRange(new object[] { "a", "b", "c" });
        list.SelectedIndex = 1;
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(list);

        form.Show();
        Assert.True(Pump(() => list.self.ListBox.IsMapped));
        Pump(() => false, 300);

        Assert.Equal(1, list.SelectedIndex);
    }

    [Fact]
    public void ListBox_SelectionMadeWhileShown_SurvivesTheFormBeingMappedAgain()
    {
        var list = new ListBox { Size = new Size(120, 100) };
        list.Items.AddRange(new object[] { "a", "b", "c" });
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(list);
        form.Show();
        Assert.True(Pump(() => list.self.ListBox.IsMapped));
        var changes = 0;
        list.SelectedIndexChanged += (s, e) => changes++;

        list.SelectedIndex = 2;
        Assert.Equal(1, changes);
        form.Hide();
        form.Show();
        Pump(() => false, 300);

        Assert.Equal(2, list.SelectedIndex);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ListBox_SelectionFollowsTheItemWhenAnItemIsInsertedBeforeIt()
    {
        var list = new ListBox { Size = new Size(120, 100) };
        list.Items.AddRange(new object[] { "a", "b", "c" });
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(list);
        form.Show();
        Assert.True(Pump(() => list.self.ListBox.IsMapped));
        list.SelectedIndex = 2;

        list.Items.Insert(0, "z");
        Assert.Equal("c", list.SelectedItem);
        form.Hide();
        form.Show();
        Pump(() => false, 300);

        Assert.Equal("c", list.SelectedItem);
        Assert.Single(list.SelectedItems);
    }

    // Control.UseWaitCursor

    private static string? NativeCursor(Control c) => c.Widget!.Cursor?.Name;

    [Fact]
    public void UseWaitCursor_ShowsTheWaitCursorOnTheControlAndItsChildren_AndRestoresThem()
    {
        var parent = new Panel { Size = new Size(200, 100) };
        var plain = new Panel { Size = new Size(50, 50) };
        var hand = new Panel { Size = new Size(50, 50), Cursor = Cursors.Hand };
        parent.Controls.Add(plain);
        parent.Controls.Add(hand);
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(parent);
        form.Show();
        Assert.True(Pump(() => parent.Widget!.IsRealized && plain.Widget!.IsRealized && hand.Widget!.IsRealized));
        var events = 0;
        parent.CursorChanged += (s, e) => events++;
        hand.CursorChanged += (s, e) => events++;

        parent.UseWaitCursor = true;

        Assert.True(parent.UseWaitCursor);
        Assert.True(plain.UseWaitCursor);
        Assert.True(hand.UseWaitCursor);
        Assert.Equal("wait", NativeCursor(parent));
        Assert.Equal("wait", NativeCursor(hand));
        Assert.Same(Cursors.WaitCursor, hand.Cursor);
        Assert.Same(Cursors.WaitCursor, plain.Cursor);
        Assert.Equal(0, events);

        parent.UseWaitCursor = false;

        Assert.False(plain.UseWaitCursor);
        Assert.Same(Cursors.Hand, hand.Cursor);
        Assert.Equal(Cursors.Hand.GdkCursorName, NativeCursor(hand));
        Assert.NotEqual("wait", NativeCursor(parent));
        Assert.NotEqual("wait", NativeCursor(plain));
    }

    [Fact]
    public void UseWaitCursor_OnAChildOnly_DoesNotReachTheParent()
    {
        var parent = new Panel { Size = new Size(200, 100) };
        var child = new Panel { Size = new Size(50, 50) };
        parent.Controls.Add(child);
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(parent);
        form.Show();
        Assert.True(Pump(() => parent.Widget!.IsRealized && child.Widget!.IsRealized));

        child.UseWaitCursor = true;

        Assert.Equal("wait", NativeCursor(child));
        Assert.False(parent.UseWaitCursor);
        Assert.NotEqual("wait", NativeCursor(parent));
    }

    [Fact]
    public void UseWaitCursor_SetBeforeTheControlIsShown_IsAppliedWhenItIsRealized()
    {
        var parent = new Panel { Size = new Size(200, 100), UseWaitCursor = true };
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(parent);

        form.Show();

        Assert.True(Pump(() => parent.Widget!.IsRealized && NativeCursor(parent) == "wait"));
    }

    [Fact]
    public void Cursor_WhileUseWaitCursor_RaisesCursorChangedOnlyWhenTheResolvedCursorChanges()
    {
        var panel = new Panel { UseWaitCursor = true };
        var events = 0;
        panel.CursorChanged += (s, e) => events++;

        panel.Cursor = Cursors.WaitCursor;
        Assert.Equal(0, events);

        panel.Cursor = Cursors.Default;
        Assert.Equal(0, events);

        panel.UseWaitCursor = false;
        panel.Cursor = Cursors.Hand;
        Assert.Equal(1, events);
    }

    [Fact]
    public void UseWaitCursor_IsNotInheritedByAChildAddedLater()
    {
        var parent = new Panel { UseWaitCursor = true };
        var late = new Label();

        parent.Controls.Add(late);

        Assert.False(late.UseWaitCursor);
    }

    // TextBox.MaxLength

    [Fact]
    public void TextBox_MaxLength_DefaultsTo32767()
    {
        Assert.Equal(32767, new TextBox().MaxLength);
        Assert.Equal(32767, new TextBox { Multiline = true }.MaxLength);
    }

    [Fact]
    public void TextBox_MaxLength_ZeroMeansNoLimitForTheUser()
    {
        var box = new TextBox { MaxLength = 0 };
        var position = 0;

        box.self.InsertText(new string('x', 40000), ref position);

        Assert.Equal(0, box.MaxLength);
        Assert.Equal(40000, box.Text.Length);
    }

    [Fact]
    public void TextBox_MaxLength_NegativeThrows()
    {
        var box = new TextBox();

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => box.MaxLength = -1);

        Assert.Equal("value", ex.ParamName);
        Assert.Equal(32767, box.MaxLength);
    }

    [Fact]
    public void TextBox_UserInsertion_IsLimitedTo32767ByDefault()
    {
        var box = new TextBox();
        var position = 0;

        box.self.InsertText(new string('x', 40000), ref position);

        Assert.Equal(32767, box.Text.Length);
    }

    // TextBox.AcceptsReturn through the key controller

    [Fact]
    public void TextBox_Multiline_EnterKeyControllerPressesTheAcceptButtonUnlessAcceptsReturn()
    {
        using var form = new Form();
        var button = new Button();
        var box = new TextBox { Multiline = true };
        form.Controls.Add(button);
        form.Controls.Add(box);
        form.AcceptButton = button;
        var clicks = 0;
        button.Click += (s, e) => clicks++;

        Assert.True(PressKey(box, 0xff0d));
        Assert.Equal(1, clicks);
        Assert.True(PressKey(box, 0xff8d));
        Assert.Equal(2, clicks);

        box.AcceptsReturn = true;
        Assert.False(PressKey(box, 0xff0d));
        Assert.Equal(2, clicks);
    }

    [Fact]
    public void TextBox_Multiline_OtherKeysAreLeftToTheTextView()
    {
        using var form = new Form();
        var button = new Button();
        var box = new TextBox { Multiline = true };
        form.Controls.Add(button);
        form.Controls.Add(box);
        form.AcceptButton = button;

        Assert.False(PressKey(box, 0x61));
    }

    private static bool PressKey(TextBox box, uint keyval)
    {
        var controller = box.EnterKeyController;
        // The controller's key-pressed signal is what GTK raises for a key press delivered to the text view.
        return GLib.Signal.Emit(controller, "key-pressed", keyval, 0u, (Gdk.ModifierType)0) is true;
    }

    // GApplication id

    [Theory]
    [InlineData(null, "Gtk.Windows.Forms")]
    [InlineData("", "Gtk.Windows.Forms")]
    [InlineData("   ", "Gtk.Windows.Forms")]
    [InlineData(".", "Gtk.Windows.Forms")]
    [InlineData("...", "Gtk.Windows.Forms")]
    [InlineData("MyApp", "Gtk.Windows.Forms.App.MyApp")]
    [InlineData("Company.My App", "Company.My_App")]
    [InlineData("Company..App.", "Company.App")]
    [InlineData("1Company.2App", "_1Company._2App")]
    public void SanitizeApplicationId_ReturnsAValidId(string? name, string expected)
    {
        var id = global::System.Windows.Forms.Application.SanitizeApplicationId(name);

        Assert.Equal(expected, id);
        Assert.True(GLib.Application.IdIsValid(id), id);
    }

    [Fact]
    public void SanitizeApplicationId_FirstElementOver255Characters_IsCutToAValidId()
    {
        var single = global::System.Windows.Forms.Application.SanitizeApplicationId(new string('a', 300));
        var withTail = global::System.Windows.Forms.Application.SanitizeApplicationId(new string('a', 300) + ".Tail");

        Assert.True(single.Length <= 255);
        Assert.True(GLib.Application.IdIsValid(single), single);
        Assert.True(withTail.Length <= 255);
        Assert.True(GLib.Application.IdIsValid(withTail), withTail);
    }

    [Fact]
    public void SanitizeApplicationId_CutAtADot_DoesNotLeaveATrailingDot()
    {
        var name = new string('a', 253) + ".b.c";

        var id = global::System.Windows.Forms.Application.SanitizeApplicationId(name);

        Assert.True(GLib.Application.IdIsValid(id), id);
        Assert.False(id.EndsWith("."));
    }

    [Fact]
    public void SanitizeApplicationId_NonAsciiNamesStayValid()
    {
        var id = global::System.Windows.Forms.Application.SanitizeApplicationId("日本語.Приложение");

        Assert.True(GLib.Application.IdIsValid(id), id);
        // Every non-ASCII character becomes '_', so different non-ASCII names collide (see EMULATION-GAPS).
        Assert.Equal("___.__________", id);
    }

    [Fact]
    public void ApplicationFlags_AreNonUniqueUnlessTheApplicationOptsIn()
    {
        Assert.Equal(GLib.ApplicationFlags.NonUnique, global::System.Windows.Forms.Application.ResolveApplicationFlags(false, null));
        Assert.Equal(GLib.ApplicationFlags.None, global::System.Windows.Forms.Application.ResolveApplicationFlags(true, null));
        Assert.Equal(GLib.ApplicationFlags.None, global::System.Windows.Forms.Application.ResolveApplicationFlags(false, "1"));
        Assert.Equal(GLib.ApplicationFlags.NonUnique, global::System.Windows.Forms.Application.ResolveApplicationFlags(false, "0"));
    }

    [Fact]
    public void UniqueApplication_DefaultsToFalse_AndCannotChangeOnceTheApplicationExists()
    {
        Application.Init();

        Assert.False(global::System.Windows.Forms.Application.UniqueApplication);
        Assert.Throws<InvalidOperationException>(() => global::System.Windows.Forms.Application.UniqueApplication = true);
        Assert.False(global::System.Windows.Forms.Application.UniqueApplication);
    }
}
