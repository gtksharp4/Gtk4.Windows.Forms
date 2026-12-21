namespace System.Windows.Forms;

extern alias gtk;

/// <summary>
/// A click on a button that carries a <see cref="Button.DialogResult" /> dismisses a form shown with
/// <see cref="Form.ShowDialog()" /> and makes <c>ShowDialog</c> return that result.
/// </summary>
/// <remarks>
/// The Gtk3 port applied the result from <c>ButtonReleaseEvent</c>; Gtk4 removed that event and the port lost
/// the behaviour, so OK/Cancel in an input-box style dialog did nothing. The click is driven through the native
/// widget (<c>Activate</c> emits GTK's <c>clicked</c>), the same signal a mouse click raises, while the modal
/// loop runs. A watchdog closes the form if the click fails to, so a regression fails instead of hanging.
/// </remarks>
[Collection("NonParallelCollection")]
public class ButtonDialogResultFunctionalTests
{
    [Theory]
    [InlineData(DialogResult.OK)]
    [InlineData(DialogResult.Cancel)]
    public void NativeClick_InModalLoop_ClosesFormWithButtonResult(DialogResult buttonResult)
    {
        var form = new Form();
        var button = new Button { Text = "Button", DialogResult = buttonResult };
        form.Controls.Add(button);

        var watchdogFired = false;
        form.Load += (_, _) =>
        {
            GLib.Idle.Add(() =>
            {
                button.self.Activate();
                return false;
            });
            GLib.Timeout.Add(5000, () =>
            {
                if (form.self?.ModalLoop != null)
                {
                    watchdogFired = true;
                    form.Close();
                }

                return false;
            });
        };

        var result = form.ShowDialog();

        Assert.False(watchdogFired, "The button click did not close the modal form.");
        Assert.Equal(buttonResult, result);
        form.Dispose();
    }

    [Fact]
    public void PerformClick_AppliesResultToModelessForm()
    {
        var form = new Form();
        var button = new Button { DialogResult = DialogResult.Yes };
        form.Controls.Add(button);

        button.PerformClick();

        Assert.Equal(DialogResult.Yes, form.DialogResult);
        form.Dispose();
    }
}
