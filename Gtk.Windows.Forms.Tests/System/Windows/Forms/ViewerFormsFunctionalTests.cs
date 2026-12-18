extern alias gtk;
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
}
