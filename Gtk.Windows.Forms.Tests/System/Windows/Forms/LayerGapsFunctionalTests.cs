#pragma warning disable xUnit2013
using System.Reflection;

namespace System.Windows.Forms;

/// <summary>
/// WinForms behaviour the layer used to miss (docs/EMULATION-GAPS.md, section 2.9). The expected values were
/// checked against real WinForms (net10.0-windows) with a scratch console application.
/// </summary>
[Collection("NonParallelCollection")]
public class LayerGapsFunctionalTests
{
    private static ListBox NewListBox(SelectionMode mode, params object[] items)
    {
        var list = new ListBox { SelectionMode = mode };
        list.Items.AddRange(items);
        return list;
    }

    // ListBox.SelectedItems / SelectedIndices

    [Fact]
    public void ListBox_MultiSelection_SelectedItemsAndIndicesListTheSelectedRows()
    {
        var list = NewListBox(SelectionMode.MultiSimple, "a", "b", "c");
        list.SetSelected(0, true);
        list.SetSelected(2, true);

        Assert.Equal(2, list.SelectedItems.Count);
        Assert.Equal("a", list.SelectedItems[0]);
        Assert.Equal("c", list.SelectedItems[1]);
        Assert.True(list.SelectedItems.Contains("c"));
        Assert.False(list.SelectedItems.Contains("b"));
        Assert.Equal(2, list.SelectedIndices.Count);
        Assert.Equal(0, list.SelectedIndices[0]);
        Assert.Equal(2, list.SelectedIndices[1]);
        Assert.Equal(new[] { 0, 2 }, list.SelectedIndices.Cast<int>().ToArray());
        Assert.Equal(new object[] { "a", "c" }, list.SelectedItems.Cast<object>().ToArray());
    }

    [Fact]
    public void ListBox_SingleSelection_SelectedIndexIsReflectedInTheCollections()
    {
        var list = NewListBox(SelectionMode.One, "a", "b", "c");
        list.SelectedIndex = 1;

        Assert.Equal(1, list.SelectedItems.Count);
        Assert.Equal("b", list.SelectedItems[0]);
        Assert.Equal(1, list.SelectedIndices.Count);
        Assert.Equal(1, list.SelectedIndices[0]);
        Assert.Equal("b", list.SelectedItem);
    }

    [Fact]
    public void ListBox_SelectedItem_SelectsTheRow()
    {
        var list = NewListBox(SelectionMode.One, "a", "b", "c");
        list.SelectedItem = "c";

        Assert.Equal(2, list.SelectedIndex);
        Assert.Equal(1, list.SelectedItems.Count);
        Assert.Equal(2, list.SelectedIndices[0]);
    }

    [Fact]
    public void ListBox_SelectedIndexMinusOne_ClearsTheSelection()
    {
        var list = NewListBox(SelectionMode.One, "a", "b", "c");
        list.SelectedIndex = 1;
        list.SelectedIndex = -1;

        Assert.Equal(-1, list.SelectedIndex);
        Assert.Equal(0, list.SelectedItems.Count);
        Assert.Equal(0, list.SelectedIndices.Count);
    }

    [Fact]
    public void ListBox_NothingSelected_CollectionsAreEmpty()
    {
        var list = NewListBox(SelectionMode.MultiExtended, "a", "b");

        Assert.Equal(0, list.SelectedItems.Count);
        Assert.Equal(0, list.SelectedIndices.Count);
    }

    // CheckBox / RadioButton events without being visible

    [Fact]
    public void CheckBox_NotShown_RaisesCheckedChangedAndCheckStateChanged()
    {
        var box = new CheckBox();
        int checkedChanged = 0, stateChanged = 0;
        box.CheckedChanged += (s, e) => checkedChanged++;
        box.CheckStateChanged += (s, e) => stateChanged++;

        box.Checked = true;
        box.Checked = true;

        Assert.Equal(1, checkedChanged);
        Assert.Equal(1, stateChanged);

        box.CheckState = CheckState.Indeterminate;

        Assert.Equal(1, checkedChanged);
        Assert.Equal(2, stateChanged);
        Assert.True(box.Checked);

        box.CheckState = CheckState.Unchecked;

        Assert.Equal(2, checkedChanged);
        Assert.Equal(3, stateChanged);
        Assert.False(box.Checked);
    }

    [Fact]
    public void CheckBox_OverriddenOnCheckedChanged_IsCalledWhenNotShown()
    {
        var box = new RecordingCheckBox();
        box.Checked = true;

        Assert.Equal(1, box.Calls);
    }

    [Fact]
    public void RadioButton_NotShown_RaisesCheckedChanged()
    {
        var radio = new RadioButton();
        var raised = 0;
        radio.CheckedChanged += (s, e) => raised++;

        radio.Checked = true;

        Assert.Equal(1, raised);
    }

    private sealed class RecordingCheckBox : CheckBox
    {
        public int Calls;

        protected override void OnCheckedChanged(EventArgs e)
        {
            Calls++;
            base.OnCheckedChanged(e);
        }
    }

    // Control.Cursor

    [Fact]
    public void Cursor_DefaultsToTheArrow()
    {
        var panel = new Panel();

        Assert.Same(Cursors.Default, panel.Cursor);
        Assert.Same(Cursors.Default, new Button().Cursor);
    }

    [Fact]
    public void Cursor_ChildInheritsTheParentsCursorUntilItSetsItsOwn()
    {
        var parent = new Panel();
        var child = new Button();
        parent.Controls.Add(child);

        parent.Cursor = Cursors.Hand;
        Assert.Same(Cursors.Hand, child.Cursor);

        child.Cursor = Cursors.Cross;
        Assert.Same(Cursors.Cross, child.Cursor);
        Assert.Same(Cursors.Hand, parent.Cursor);

        child.Cursor = null;
        Assert.Same(Cursors.Hand, child.Cursor);
    }

    [Fact]
    public void Cursor_ChangeIsRaisedOnlyForARealChangeAndReachesTheChildren()
    {
        var parent = new Panel();
        var child = new Button();
        parent.Controls.Add(child);
        int parentEvents = 0, childEvents = 0;
        parent.CursorChanged += (s, e) => parentEvents++;
        child.CursorChanged += (s, e) => childEvents++;

        parent.Cursor = Cursors.Default;
        Assert.Equal(0, parentEvents);

        parent.Cursor = Cursors.Hand;
        Assert.Equal(1, parentEvents);
        Assert.Equal(1, childEvents);

        parent.Cursor = Cursors.Hand;
        Assert.Equal(1, parentEvents);
    }

    [Fact]
    public void ResetCursor_RestoresTheInheritedCursor()
    {
        var parent = new Panel { Cursor = Cursors.Hand };
        var child = new Button { Cursor = Cursors.Cross };
        parent.Controls.Add(child);

        child.ResetCursor();

        Assert.Same(Cursors.Hand, child.Cursor);
        parent.ResetCursor();
        Assert.Same(Cursors.Default, parent.Cursor);
    }

    // TextBox.MaxLength

    [Fact]
    public void TextBox_ProgrammaticTextIsNotTruncatedByMaxLength()
    {
        var box = new TextBox { MaxLength = 5 };

        box.Text = "0123456789";

        Assert.Equal("0123456789", box.Text);
        Assert.Equal(5, box.MaxLength);

        box.MaxLength = 3;
        Assert.Equal("0123456789", box.Text);
    }

    [Fact]
    public void TextBox_Multiline_ProgrammaticTextIsNotTruncatedByMaxLength()
    {
        var box = new TextBox { Multiline = true, MaxLength = 5 };

        box.Text = "0123456789";
        Assert.Equal("0123456789", box.Text);

        box.MaxLength = 3;
        Assert.Equal("0123456789", box.Text);
    }

    [Fact]
    public void TextBox_UserInsertionIsLimitedByMaxLength()
    {
        var box = new TextBox { Text = "abc", MaxLength = 5 };
        var changes = 0;
        box.TextChanged += (s, e) => changes++;

        var position = 3;
        box.self.InsertText("12345", ref position);

        Assert.Equal("abc12", box.Text);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void TextBox_UserInsertionIntoTextAlreadyOverTheLimit_IsRefused()
    {
        var box = new TextBox { Text = "0123456789", MaxLength = 5 };

        var position = 10;
        box.self.InsertText("x", ref position);

        Assert.Equal("0123456789", box.Text);
    }

    [Fact]
    public void TextBox_Multiline_UserInsertionIsLimitedByMaxLength()
    {
        var box = new TextBox { Multiline = true, Text = "abc", MaxLength = 5 };
        box.Select(3, 0);

        // The text view's own insertion is what typing and paste use.
        var multilineSelf = typeof(TextBox).GetField("multilineSelf", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(box)!;
        var buffer = ((Gtk.Windows.Forms.Controls.ControlBase.RichTextBoxBase)multilineSelf).TextView.Buffer;
        buffer.InsertAtCursor("12345");

        Assert.Equal("abc12", box.Text);
    }

    [Fact]
    public void TextBox_SelectedText_IsNotLimitedByMaxLength()
    {
        var box = new TextBox { Text = "abc", MaxLength = 4 };
        box.Select(1, 0);

        box.SelectedText = "XY";

        Assert.Equal("aXYbc", box.Text);
    }

    [Fact]
    public void TextBox_AppendText_IsNotLimitedByMaxLength()
    {
        var box = new TextBox { Text = "abcd", MaxLength = 5 };
        box.Select(2, 0);

        box.AppendText("XY");

        Assert.Equal("abcdXY", box.Text);
    }

    [Fact]
    public void TextBox_InsertTextAtCursor_IsNotLimitedByMaxLength()
    {
        var box = new TextBox { Text = "abc", MaxLength = 4 };
        box.Select(1, 0);

        box.InsertTextAtCursor("XY");

        Assert.Equal("aXYbc", box.Text);
    }

    [Fact]
    public void TextBox_Multiline_ProgrammaticInsertionsAreNotLimitedByMaxLength()
    {
        var box = new TextBox { Multiline = true, Text = "abcd", MaxLength = 5 };
        box.Select(2, 0);
        box.AppendText("XY");
        Assert.Equal("abcdXY", box.Text);

        box.Text = "abc";
        box.Select(1, 0);
        box.SelectedText = "XY";
        Assert.Equal("aXYbc", box.Text);

        box.Text = "abc";
        box.Select(1, 0);
        box.InsertTextAtCursor("XY");
        Assert.Equal("aXYbc", box.Text);
    }

    [Fact]
    public void TextBox_UserInsertionInTheMiddle_RemovesOnlyTheExcessOfTheInsertion()
    {
        var box = new TextBox { Text = "abc", MaxLength = 4 };

        var position = 1;
        box.self.InsertText("XY", ref position);

        Assert.Equal("aXbc", box.Text);
    }

    [Fact]
    public void CheckBox_CheckedTrueOnIndeterminate_KeepsTheStateAndRaisesNothingMore()
    {
        var box = new CheckBox { CheckState = CheckState.Indeterminate };
        int checkedChanged = 0, stateChanged = 0;
        box.CheckedChanged += (s, e) => checkedChanged++;
        box.CheckStateChanged += (s, e) => stateChanged++;

        box.Checked = true;

        Assert.Equal(CheckState.Indeterminate, box.CheckState);
        Assert.Equal(0, checkedChanged);
        Assert.Equal(0, stateChanged);
    }

    [Fact]
    public void Cursor_ChildWithItsOwnCursor_IsNotNotifiedOfTheParentChange()
    {
        var parent = new Panel();
        var child = new Button { Cursor = Cursors.Cross };
        parent.Controls.Add(child);
        var childEvents = 0;
        child.CursorChanged += (s, e) => childEvents++;

        parent.Cursor = Cursors.Hand;

        Assert.Equal(0, childEvents);
        Assert.Same(Cursors.Cross, child.Cursor);
    }

    [Fact]
    public void Cursor_AssigningNullOrResetting_RaisesCursorChanged()
    {
        var control = new Panel();
        var events = 0;
        control.CursorChanged += (s, e) => events++;

        control.Cursor = null;
        Assert.Equal(1, events);

        control.ResetCursor();
        Assert.Equal(2, events);

        control.Cursor = Cursors.Default;
        Assert.Equal(2, events);
    }

    [Fact]
    public void ListBox_MultiSelection_SelectedItemAddsToTheSelection()
    {
        var list = NewListBox(SelectionMode.MultiSimple, "a", "b", "c");
        list.SetSelected(0, true);

        list.SelectedItem = "c";

        Assert.Equal(2, list.SelectedItems.Count);
    }
}
