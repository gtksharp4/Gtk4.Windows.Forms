#pragma warning disable CS0612

using System.Drawing;

namespace System.Windows.Forms;

extern alias gtk;

[Collection("NonParallelCollection")]
public class TextBoxTests
{
    [Fact]
    public void Constructor_ShouldInitializeDefaults()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        object? gtkControl = null;

        form.Load += (s, e) =>
        {
            gtkControl = textBox.GtkControl;
            form.Close();
        };

        form.ShowDialog();

        Assert.NotNull(textBox.self);
        Assert.NotNull(gtkControl);
        Assert.IsAssignableFrom<Gtk.Stack>(gtkControl);
        Assert.Same(textBox.GtkControl, textBox.Widget);
    }

    [Fact]
    public void Text_ShouldSetAndGet()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        string? text = null;
        string? selfText = null;

        form.Load += (s, e) =>
        {
            textBox.Text = "Hello";
            text = textBox.Text;
            selfText = textBox.self.Text;
            form.Close();
        };

        form.ShowDialog();

        Assert.Equal("Hello", text);
        Assert.Equal("Hello", selfText);
    }

    [Fact]
    public void TextBox_RespectsRequestedWidth()
    {
        var form = new Form { ClientSize = new Size(400, 200) };
        var textBox = new TextBox { Bounds = new Rectangle(10, 10, 240, 30) };
        form.Controls.Add(textBox);

        var allocatedWidth = 0;
        var entryWidth = 0;
        form.Shown += (s, e) => GLib.Idle.Add(() =>
        {
            allocatedWidth = textBox.Widget!.Allocation.Width;
            entryWidth = textBox.self.Allocation.Width;
            form.Close();
            return false;
        });

        form.ShowDialog();

        Assert.Equal(240, allocatedWidth);
        Assert.Equal(240, entryWidth);
    }

    [Fact]
    public void SingleLineTextBox_DoesNotOverlapAdjacentButton()
    {
        var form = new Form { ClientSize = new Size(600, 200) };
        var textBox = new TextBox { Bounds = new Rectangle(10, 35, 530, 25) };
        var button = new Button { Bounds = new Rectangle(545, 35, 35, 25), Text = "..." };
        form.Controls.Add(textBox);
        form.Controls.Add(button);

        var textBoxRight = 0;
        var buttonLeft = 0;
        var entryWidth = 0;
        var entryHeight = 0;
        form.Shown += (s, e) => GLib.Idle.Add(() =>
        {
            textBoxRight = textBox.Left + textBox.Widget!.Allocation.Width;
            buttonLeft = button.Left;
            entryWidth = textBox.self.Allocation.Width;
            entryHeight = textBox.self.Allocation.Height;
            form.Close();
            return false;
        });

        form.ShowDialog();

        Assert.Equal(540, textBoxRight);
        Assert.Equal(545, buttonLeft);
        Assert.True(textBoxRight <= buttonLeft, "the TextBox must not extend underneath its adjacent button");
        Assert.Equal(530, entryWidth);
        Assert.InRange(entryHeight, 20, 25);
    }

    [Fact]
    public void SingleLineTextBox_FillsDesignedHeight_AndCarriesItsBackColorOnTheEntry()
    {
        var form = new Form { ClientSize = new Size(400, 200) };
        var textBox = new TextBox { Bounds = new Rectangle(10, 10, 256, 27), BackColor = SystemColors.Info };
        form.Controls.Add(textBox);

        var wrapperHeight = 0;
        var entryHeight = 0;
        string[] entryClasses = [];
        string[] wrapperClasses = [];
        form.Shown += (s, e) => GLib.Timeout.Add(100, () =>
        {
            wrapperHeight = textBox.Widget!.Allocation.Height;
            entryHeight = textBox.self.Allocation.Height;
            entryClasses = textBox.self.CssClasses ?? [];
            wrapperClasses = textBox.Widget!.CssClasses ?? [];
            form.Close();
            return false;
        });

        form.ShowDialog();

        // The hidden multiline page must not make the wrapper taller than designed, and the entry fills it.
        Assert.Equal(27, wrapperHeight);
        Assert.Equal(27, entryHeight);
        // The per-control style class (s<guid>) holding the BackColor is on the entry, not on the wrapper.
        static bool IsStyleClass(string c) => c.Length > 1 && c[0] == 's' && Guid.TryParse(c.Substring(1), out _);
        Assert.Contains(entryClasses, IsStyleClass);
        Assert.DoesNotContain(wrapperClasses, IsStyleClass);
    }

    [Fact]
    public void Multiline_ShouldSupportMultipleLines()
    {
        var form = new Form();
        var textBox = new TextBox
        {
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            Bounds = new Rectangle(10, 10, 240, 100)
        };
        form.Controls.Add(textBox);

        string? text = null;
        string[]? lines = null;

        form.Load += (s, e) =>
        {
            textBox.Text = "A" + Environment.NewLine + "B";
            text = textBox.Text;
            lines = textBox.Lines;
        };
        var multilineRendered = false;
        form.Shown += (s, e) => GLib.Idle.Add(() =>
        {
            var widget = textBox.Widget!;
            multilineRendered = textBox.Multiline
                && widget.IsMapped
                && widget.Allocation.Width > 0
                && widget.Allocation.Height > 0;
            form.Close();
            return false;
        });

        form.ShowDialog();

        Assert.True(multilineRendered);
        Assert.Equal("A" + Environment.NewLine + "B", text);
        Assert.Equal(new[] { "A", "B" }, lines);
    }

    [Fact]
    public void Multiline_CanBeEnabledAfterAddingToForm()
    {
        var form = new Form();
        var textBox = new TextBox { Bounds = new Rectangle(10, 10, 240, 100) };
        form.Controls.Add(textBox);

        var multilineRendered = false;
        form.Load += (s, e) =>
        {
            var widget = Assert.IsAssignableFrom<Gtk.Stack>(textBox.GtkControl);
            textBox.Multiline = true;
            textBox.Text = "first" + Environment.NewLine + "second";
            Assert.Equal("multiline", widget.VisibleChildName);
            Assert.Equal(new[] { "first", "second" }, textBox.Lines);
        };
        form.Shown += (s, e) => GLib.Idle.Add(() =>
        {
            var widget = (Gtk.Stack)textBox.Widget!;
            multilineRendered = widget.IsMapped
                && widget.Allocation.Width > 0
                && widget.Allocation.Height > 0;
            form.Close();
            return false;
        });

        form.ShowDialog();

        Assert.True(multilineRendered);
    }

    [Fact]
    public void Lines_ShouldSetAndGet()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        string[]? lines = null;

        form.Load += (s, e) =>
        {
            textBox.Lines = new[] { "A", "B", "C" };
            lines = textBox.Lines;
            form.Close();
        };

        form.ShowDialog();

        Assert.NotNull(lines);
        Assert.Equal(new[] { "A", "B", "C" }, lines);
    }

    [Fact]
    public void MaxLength_ShouldSetAndGet()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        int max = -1;

        form.Load += (s, e) =>
        {
            textBox.MaxLength = 10;
            max = textBox.MaxLength;
            form.Close();
        };

        form.ShowDialog();

        Assert.Equal(10, max);
    }

    [Fact]
    public void PlaceholderText_ShouldSetAndGet()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        string? placeholder = null;

        form.Load += (s, e) =>
        {
            textBox.PlaceholderText = "hint";
            placeholder = textBox.PlaceholderText;
            form.Close();
        };

        form.ShowDialog();

        Assert.Equal("hint", placeholder);
    }

    [Fact]
    public void ReadOnly_ShouldSetAndGet()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        bool readOnly = false;

        form.Load += (s, e) =>
        {
            textBox.ReadOnly = true;
            readOnly = textBox.ReadOnly;
            form.Close();
        };

        form.ShowDialog();

        Assert.True(readOnly);
    }

    [Fact]
    public void PasswordChar_ShouldSetAndApply()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        char result = '\0';
        bool visible = true;

        form.Load += (s, e) =>
        {
            textBox.PasswordChar = '*';
            result = textBox.PasswordChar;
            visible = textBox.self.Visibility;
            form.Close();
        };

        form.ShowDialog();

        Assert.Equal('*', result);
        Assert.False(visible); // password hides text
    }

    [Fact]
    public void InsertTextAtCursor_ShouldInsertText()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        string? result = null;

        form.Load += (s, e) =>
        {
            textBox.Text = "A";
            textBox.InsertTextAtCursor("B");

            result = textBox.Text;

            form.Close();
        };

        form.ShowDialog();

        Assert.Contains("B", result);
    }

    [Fact]
    public void SelectionStart_And_Length_ShouldWork()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        int start = -1;
        int length = -1;

        form.Load += (s, e) =>
        {
            textBox.Text = "Hello";

            textBox.Select(1, 3);

            start = textBox.SelectionStart;
            length = textBox.SelectionLength;

            form.Close();
        };

        form.ShowDialog();

        Assert.Equal(1, start);
        Assert.Equal(3, length);
    }

    [Fact]
    public void TextChanged_ShouldFire()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        bool fired = false;

        form.Load += (s, e) =>
        {
            textBox.TextChanged += (s2, e2) => fired = true;

            // simulate GTK-visible state
            textBox.self.Show();

            textBox.Text = "Hello";

            // force invoke (GTK may not raise Changed automatically in test)
            var method = typeof(TextBox)
                .GetMethod("OnTextChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            method?.Invoke(textBox, new object[] { EventArgs.Empty });

            form.Close();
        };

        form.ShowDialog();

        Assert.True(fired);
    }

    [Fact]
    public void KeyDown_ShouldFire()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        bool fired = false;

        form.Load += (s, e) =>
        {
            textBox.KeyDown += (s2, e2) => fired = true;

            var method = typeof(TextBox)
                .GetMethod("OnKeyDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            method?.Invoke(textBox, new object[] { new KeyEventArgs(Keys.A) });

            form.Close();
        };

        form.ShowDialog();

        Assert.True(fired);
    }

    [Fact]
    public void AppendText_Multiline_MovesCaretToEndAndScrollsToIt()
    {
        var form = new Form();
        var textBox = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Bounds = new Rectangle(10, 10, 240, 80)
        };
        form.Controls.Add(textBox);

        var caretAtEnd = false;
        double value = 0, bottom = -1;
        form.Shown += (s, e) => GLib.Idle.Add(() =>
        {
            for (var i = 0; i < 100; i++)
            {
                textBox.AppendText("line " + i + Environment.NewLine);
            }

            caretAtEnd = textBox.SelectionStart == textBox.TextLength && textBox.SelectionLength == 0;
            WaitForScroll(form, MultilineView(textBox), adj => adj.Value > 0 && adj.Value >= adj.Upper - adj.PageSize - 1,
                adj => { value = adj.Value; bottom = adj.Upper - adj.PageSize; });
            return false;
        });

        form.ShowDialog();

        Assert.True(caretAtEnd);
        Assert.True(value > 0, $"Expected the view to scroll down, but its offset is {value}.");
        Assert.True(value >= bottom - 1, $"Expected the view at the bottom ({bottom}), but its offset is {value}.");
    }

    [Fact]
    public void ScrollToCaret_Multiline_ScrollsBackToCaret()
    {
        var form = new Form();
        var textBox = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Bounds = new Rectangle(10, 10, 240, 80)
        };
        form.Controls.Add(textBox);

        double value = -1;
        form.Shown += (s, e) => GLib.Idle.Add(() =>
        {
            for (var i = 0; i < 100; i++)
            {
                textBox.AppendText("line " + i + Environment.NewLine);
            }

            var view = MultilineView(textBox);
            WaitForScroll(form, view, adj => adj.Value > 0, _ =>
            {
                textBox.Select(0, 0);
                textBox.ScrollToCaret();
                WaitForScroll(form, view, adj => adj.Value == 0, adj => value = adj.Value);
            }, closeForm: false);
            return false;
        });

        form.ShowDialog();

        Assert.Equal(0, value);
    }

    [Fact]
    public void ScrollToCaret_SingleLine_DoesNotThrow()
    {
        var textBox = new TextBox { Text = "abc" };

        textBox.ScrollToCaret();

        Assert.Equal("abc", textBox.Text);
    }

    private static Gtk.TextView MultilineView(TextBox textBox)
    {
        var stack = Assert.IsAssignableFrom<Gtk.Stack>(textBox.Widget);
        var page = Assert.IsType<Gtk.Windows.Forms.Controls.ControlBase.RichTextBoxBase>(stack.GetChildByName("multiline"));
        return page.TextView;
    }

    // Polls the view's vertical adjustment until it satisfies the condition (or 3 seconds pass), then
    // reports it and, unless told otherwise, closes the form.
    private static void WaitForScroll(Form form, Gtk.TextView view, Func<Gtk.Adjustment, bool> condition,
        Action<Gtk.Adjustment> done, bool closeForm = true)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        GLib.Timeout.Add(20, () =>
        {
            var adj = view.Vadjustment!;
            if (!condition(adj) && DateTime.UtcNow < deadline)
            {
                return true;
            }

            done(adj);
            if (closeForm)
            {
                form.Close();
            }

            return false;
        });
    }

    [Fact]
    public void GtkControl_ShouldReturnStableWidget()
    {
        var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);

        object? gtkControl = null;
        textBox.Multiline = true;

        form.Load += (s, e) =>
        {
            gtkControl = textBox.GtkControl;
            Assert.IsAssignableFrom<Gtk.Stack>(gtkControl);
            Assert.Same(gtkControl, textBox.Widget);
            form.Close();
        };

        form.ShowDialog();

        Assert.NotNull(gtkControl);
    }

    [Fact]
    public void Focus_KeepsTheCaretWhereItWas()
    {
        // WinForms Focus() leaves the selection alone; GtkEntry selects all of its text when it grabs the focus.
        var form = new Form();
        var textBox = new TextBox { Text = "hello world" };
        form.Controls.Add(textBox);
        int? start = null;
        int? length = null;

        form.Shown += (s, e) =>
        {
            textBox.SelectionStart = textBox.TextLength;
            textBox.Focus();
            Application.DoEvents();
            start = textBox.SelectionStart;
            length = textBox.SelectionLength;
            form.Close();
        };

        form.ShowDialog();

        Assert.Equal(11, start);
        Assert.Equal(0, length);
    }
}