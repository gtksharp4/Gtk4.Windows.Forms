#pragma warning disable CS0612

namespace System.Windows.Forms;

/// <summary>
/// The key events of a <see cref="TextBox" />. The GTK text widget consumes Enter, Escape and the characters it inserts
/// before a bubble-phase controller sees them, so the box raises its key events from a capture-phase controller on its
/// wrapper. The tests call that controller's handler with GTK keyvals (a real keystroke cannot be injected headless).
/// </summary>
[Collection("NonParallelCollection")]
public class TextBoxKeyEventsTests
{
    private const uint KeyReturn = 0xff0d;
    private const uint KeyEscape = 0xff1b;
    private const uint KeyTab = 0xff09;
    private const uint KeyDelete = 0xffff;
    private const uint KeyLowerA = 0x61;

    [Fact]
    public void KeyController_RunsInTheCapturePhaseOfTheWrapper()
    {
        var box = new TextBox();

        Assert.Equal(Gtk.PropagationPhase.Capture, box.KeyController.PropagationPhase);
        Assert.Same(box.GtkControl, box.KeyController.Widget);
    }

    [Theory]
    [InlineData(KeyReturn, Keys.Return)]
    [InlineData(KeyEscape, Keys.Escape)]
    [InlineData(KeyDelete, Keys.Delete)]
    public void AKeyTheTextWidgetConsumes_RaisesPreviewKeyDownAndKeyDown(uint keyval, Keys expected)
    {
        var box = new TextBox();
        var events = new List<string>();
        box.PreviewKeyDown += (s, e) => events.Add("preview " + e.KeyCode);
        box.KeyDown += (s, e) => events.Add("down " + e.KeyCode);

        var consumed = box.HandleKeyPressed(keyval, 0, default);

        Assert.False(consumed);
        Assert.Equal(new[] { "preview " + expected, "down " + expected }, events);
    }

    [Fact]
    public void SuppressKeyPress_ConsumesTheKey()
    {
        var box = new TextBox();
        var pressed = 0;
        box.KeyDown += (s, e) => e.SuppressKeyPress = true;
        box.KeyPress += (s, e) => pressed++;

        Assert.True(box.HandleKeyPressed(KeyReturn, 0, default));
        Assert.Equal(0, pressed);
    }

    [Fact]
    public void HandledWithoutSuppress_ConsumesAKeyWithoutACharacter()
    {
        var box = new TextBox();
        box.KeyDown += (s, e) => e.Handled = true;

        Assert.True(box.HandleKeyPressed(KeyDelete, 0, default));
    }

    [Fact]
    public void ACharacterKey_RaisesKeyDownOnceAndKeyPressWithTheCharacter()
    {
        var box = new TextBox();
        var downs = new List<Keys>();
        var chars = new List<char>();
        box.KeyDown += (s, e) => downs.Add(e.KeyCode);
        box.KeyPress += (s, e) => chars.Add(e.KeyChar);

        Assert.False(box.HandleKeyPressed(KeyLowerA, 0, default));

        Assert.Equal(new[] { Keys.A }, downs);
        Assert.Equal(new[] { 'a' }, chars);
    }

    [Fact]
    public void KeyPressHandled_KeepsTheCharacterOutOfTheBox()
    {
        var box = new TextBox();
        box.KeyPress += (s, e) => e.Handled = true;

        Assert.True(box.HandleKeyPressed(KeyLowerA, 0, default));
    }

    [Fact]
    public void Enter_RaisesKeyPressWithCarriageReturn()
    {
        var box = new TextBox();
        char? pressed = null;
        box.KeyPress += (s, e) => pressed = e.KeyChar;

        box.HandleKeyPressed(KeyReturn, 0, default);

        Assert.Equal('\r', pressed);
    }

    [Fact]
    public void Tab_IsADialogKey_UnlessPreviewKeyDownMakesItAnInputKey()
    {
        var box = new TextBox();
        var downs = 0;
        box.KeyDown += (s, e) => downs++;

        // Focus navigation: the key goes on to GTK, which moves the focus.
        Assert.False(box.HandleKeyPressed(KeyTab, 0, default));
        Assert.Equal(0, downs);

        box.PreviewKeyDown += (s, e) => e.IsInputKey = e.KeyCode == Keys.Tab;
        box.KeyDown += (s, e) => e.SuppressKeyPress = true;
        Assert.True(box.HandleKeyPressed(KeyTab, 0, default));
        Assert.Equal(1, downs);
    }

    [Fact]
    public void Tab_InAMultilineBoxThatAcceptsTabs_RaisesKeyDown()
    {
        var box = new TextBox { Multiline = true, AcceptsTab = true };
        var downs = 0;
        box.KeyDown += (s, e) => downs++;

        box.HandleKeyPressed(KeyTab, 0, default);

        Assert.Equal(1, downs);
    }

    [Fact]
    public void ControlModifier_RaisesNoKeyPress()
    {
        var box = new TextBox();
        var pressed = 0;
        box.KeyPress += (s, e) => pressed++;

        box.HandleKeyPressed(KeyLowerA, 0, Gdk.ModifierType.ControlMask);

        Assert.Equal(0, pressed);
    }

    [Fact]
    public void InsertingText_DoesNotRaiseKeyDownAgain()
    {
        var box = new TextBox();
        var downs = 0;
        box.KeyDown += (s, e) => downs++;

        box.Text = "typed";
        var position = 0;
        box.self.InsertText("x", ref position);

        Assert.Equal(0, downs);
    }
}
