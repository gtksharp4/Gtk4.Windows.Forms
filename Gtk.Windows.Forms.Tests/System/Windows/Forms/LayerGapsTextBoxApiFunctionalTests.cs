using System.Reflection;

namespace System.Windows.Forms;

/// <summary>
/// TextBox.UseSystemPasswordChar, PasswordChar and AcceptsReturn (docs/EMULATION-GAPS.md, section 2.9), checked
/// against real WinForms (net10.0-windows).
/// </summary>
[Collection("NonParallelCollection")]
public class LayerGapsTextBoxApiFunctionalTests
{
    // TextBox.UseSystemPasswordChar / PasswordChar

    [Fact]
    public void TextBox_PasswordCharIsNoneByDefaultAndTheTextIsVisible()
    {
        var box = new TextBox();

        Assert.Equal('\0', box.PasswordChar);
        Assert.False(box.UseSystemPasswordChar);
        Assert.True(box.self.Visibility);
    }

    [Fact]
    public void TextBox_UseSystemPasswordChar_MasksTheTextAndKeepsPasswordChar()
    {
        var box = new TextBox { PasswordChar = '*' };
        Assert.False(box.self.Visibility);

        box.UseSystemPasswordChar = true;
        Assert.True(box.UseSystemPasswordChar);
        Assert.False(box.self.Visibility);
        Assert.Equal('*', box.PasswordChar);

        box.UseSystemPasswordChar = false;
        Assert.False(box.self.Visibility);

        box.PasswordChar = '\0';
        Assert.True(box.self.Visibility);
    }

    [Fact]
    public void TextBox_UseSystemPasswordCharAlone_MasksTheText()
    {
        var box = new TextBox { UseSystemPasswordChar = true };
        Assert.False(box.self.Visibility);

        box.UseSystemPasswordChar = false;
        Assert.True(box.self.Visibility);
    }

    // TextBox.AcceptsReturn

    [Fact]
    public void TextBox_AcceptsReturn_DefaultsToFalseAndRoundTrips()
    {
        var box = new TextBox();
        Assert.False(box.AcceptsReturn);

        box.AcceptsReturn = true;
        Assert.True(box.AcceptsReturn);
    }

    [Fact]
    public void TextBox_Multiline_EnterPressesTheAcceptButtonUnlessAcceptsReturn()
    {
        var form = new Form();
        var button = new Button();
        var box = new TextBox { Multiline = true };
        form.Controls.Add(button);
        form.Controls.Add(box);
        form.AcceptButton = button;
        var clicks = 0;
        button.Click += (s, e) => clicks++;

        Assert.True(PressEnter(box));
        Assert.Equal(1, clicks);

        box.AcceptsReturn = true;
        Assert.False(PressEnter(box));
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void TextBox_Multiline_EnterWithoutAcceptButtonIsLeftToTheTextView()
    {
        var form = new Form();
        var box = new TextBox { Multiline = true };
        form.Controls.Add(box);

        Assert.False(PressEnter(box));
    }

    private static bool PressEnter(TextBox box)
    {
        var method = typeof(TextBox).GetMethod("HandleEnterKey", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return (bool)method!.Invoke(box, new object[] { 0xff0du, (Gdk.ModifierType)0 })!;
    }
}
