extern alias gtk;
using Font = gtk::System.Drawing.Font;
using Size = System.Drawing.Size;
#pragma warning disable CS0612

namespace System.Windows.Forms;

/// <summary>
/// Behaviour the dialogs of a document viewer (page range, search options, progress) rely on.
/// </summary>
[Collection("NonParallelCollection")]
public class ViewerFormsFunctionalTests
{
    [Fact]
    public void Invoke_OfAnEventHandlerWithoutArguments_PassesTheControlAndEmptyEventArgs()
    {
        // WinForms special-cases EventHandler (and MethodInvoker): Invoke(new EventHandler(m)) calls m(control, EventArgs.Empty).
        using var form = new Form { StartPosition = FormStartPosition.Manual };
        form.Show();
        object? sender = null;
        EventArgs? args = null;

        form.Invoke(new EventHandler((s, e) =>
        {
            sender = s;
            args = e;
        }));

        Assert.Same(form, sender);
        Assert.Same(EventArgs.Empty, args);
    }

    [Fact]
    public void RadioButton_RaisesCheckedChangedForBothButtonsOfAGroup()
    {
        using var form = new Form { StartPosition = FormStartPosition.Manual };
        var box = new GroupBox { Dock = DockStyle.Fill };
        var first = new RadioButton { Text = "first" };
        var second = new RadioButton { Text = "second" };
        box.Controls.Add(first);
        box.Controls.Add(second);
        form.Controls.Add(box);
        var raised = new System.Collections.Generic.List<string>();
        first.CheckedChanged += (s, e) => raised.Add("first=" + first.Checked);
        second.CheckedChanged += (s, e) => raised.Add("second=" + second.Checked);
        form.Show();
        Application.DoEvents();

        first.Checked = true;
        second.Checked = true;

        Assert.False(first.Checked);
        Assert.True(second.Checked);
        // GTK unchecks the old button before it checks the new one; WinForms raises the new one first.
        Assert.Equal(new[] { "first=False", "first=True", "second=True" }, raised.OrderBy(x => x).ToArray());
    }

    [Fact]
    public void Font_OfAControlWithoutOne_IsTheAmbientFontOfItsParentOrTheDefaultFont()
    {
        using var form = new Form();
        var child = new Panel();

        Assert.Same(Control.DefaultFont, child.Font);

        form.Controls.Add(child);
        var parentFont = new Font("Sans", 14f);
        form.Font = parentFont;

        Assert.Same(parentFont, child.Font);

        child.Font = Control.DefaultFont;
        Assert.Same(Control.DefaultFont, child.Font);
    }

    [Fact]
    public void ShowDialog_WithAControlAsOwner_RunsAndReturnsTheResult()
    {
        // A drop-down hosted by a control passes the control as the owner (ShowDialog(this)).
        using var form = new Form { StartPosition = FormStartPosition.Manual };
        var owner = new UserControl { Dock = DockStyle.Fill };
        form.Controls.Add(owner);
        form.Show();
        Application.DoEvents();
        using var dialog = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false };
        var timer = new Timer { Interval = 50 };
        timer.Tick += (s, e) =>
        {
            timer.Dispose();
            dialog.DialogResult = DialogResult.OK;
        };
        timer.Start();

        var result = dialog.ShowDialog(owner);

        Assert.Equal(DialogResult.OK, result);
    }

    [Fact]
    public void ShowDialog_EndsWhenTheDialogResultIsAssigned()
    {
        using var dialog = new Form { StartPosition = FormStartPosition.Manual };
        var timer = new Timer { Interval = 50 };
        timer.Tick += (s, e) =>
        {
            timer.Dispose();
            dialog.DialogResult = DialogResult.Cancel;
        };
        timer.Start();

        Assert.Equal(DialogResult.Cancel, dialog.ShowDialog());
    }

    [Fact]
    public void ClientSize_AssignedToAControlThatWasDockedBefore_ResizesTheControl()
    {
        using var form = new Form { StartPosition = FormStartPosition.Manual, ClientSize = new Size(500, 400) };
        var panel = new Panel { Dock = DockStyle.Fill };
        form.Controls.Add(panel);
        form.Show();
        Application.DoEvents();
        panel.Dock = DockStyle.None;

        panel.ClientSize = new Size(120, 90);
        Application.DoEvents();
        Application.DoEvents();


        Assert.Equal(new Size(120, 90), panel.Size);
        Assert.Equal(new Size(120, 90), panel.ClientSize);
    }

    [Fact]
    public void Resize_IsRaisedAtOnceByAssigningTheSizeOfAControl_AndOnlyOncePerChange()
    {
        using var form = new Form { StartPosition = FormStartPosition.Manual, ClientSize = new Size(500, 400) };
        var panel = new Panel { Size = new Size(100, 80) };
        form.Controls.Add(panel);
        form.Show();
        Application.DoEvents();
        var resized = 0;
        var changed = 0;
        panel.Resize += (s, e) => resized++;
        panel.SizeChanged += (s, e) => changed++;

        panel.Width = 150;
        Assert.Equal((1, 1), (resized, changed));

        panel.Size = new Size(160, 90);
        Assert.Equal((2, 2), (resized, changed));

        panel.Size = new Size(160, 90);
        Application.DoEvents();
        Application.DoEvents();
        Assert.Equal((2, 2), (resized, changed));

        panel.ClientSize = new Size(170, 95);
        Assert.Equal((3, 3), (resized, changed));
    }
}
