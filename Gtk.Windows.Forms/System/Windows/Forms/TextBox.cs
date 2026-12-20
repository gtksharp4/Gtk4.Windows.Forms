/*
 * Based on GTK components, it is a cross-platform interface component that is compatible with the native C# control winform interface.
 * Use this component Gtk.Windows.Forms instead of Microsoft.WindowsDesktop.App.WindowsForms, compile once, and run across Windows, Linux, and macOS
 * Technical support 438865652@qq.com，https://www.gtkapp.com, https://gitee.com/easywebfactory, https://github.com/easywebfactory438865652@qq.com，https://www.gtkapp.com, https://gitee.com/easywebfactory, https://github.com/easywebfactory
 * author:chenhongjin
 */
using System.ComponentModel;
using Gtk;
using Gtk.Windows.Forms.Controls.ControlBase;
using GtkTextBoxBase = Gtk.Windows.Forms.Controls.ControlBase.TextBoxBase;

namespace System.Windows.Forms;

/// <summary>
/// Represents a Windows text box control.
/// </summary>
[DesignerCategory("Component")]
public partial class TextBox : TextBoxBase
{
    /// <summary>
    /// The self
    /// </summary>
    public readonly GtkTextBoxBase self = new();

    private readonly RichTextBoxBase multilineSelf = new();
    private readonly TextBoxWidget widget = new();
    private bool multiline;
    private int maxLength = 32767;
    private bool _assigningText;
    private string _lastText = string.Empty;
    private char _passwordChar;
    private bool _useSystemPasswordChar;
    private bool _acceptsReturn;

    /// <summary>
    /// Occurs when a key is pressed while the control has focus.
    /// </summary>
    public override event KeyEventHandler? KeyDown;

    private HorizontalAlignment textAlign;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Windows.Forms.TextBox" /> class.
    /// </summary>
    public TextBox() : base()
    {
        widget.AddNamed(self, "single-line");
        widget.AddNamed(multilineSelf, "multiline");
        widget.VisibleChildName = "single-line";
        self.Override.sender = this;
        multilineSelf.Override.sender = this;
        widget.Override.sender = this;
        self.StyleContext.AddClass("WinFormsSingleLineTextBox");
        self.MaxWidthChars = 1;
        self.WidthChars = 0;
        // Fill the designed height, as the bare entry did before the Stack wrapper.
        self.Valign = Gtk.Align.Fill;
        self.Halign = Gtk.Align.Fill;
        self.Hexpand = true;
        self.Changed += Self_Changed;
        multilineSelf.Halign = Gtk.Align.Fill;
        multilineSelf.Valign = Gtk.Align.Fill;
        multilineSelf.Hexpand = true;
        multilineSelf.Vexpand = true;
        multilineSelf.TextView.Buffer.Changed += MultilineSelf_Changed;
        multilineSelf.TextView.WrapMode = Gtk.WrapMode.WordChar;
        var enterKey = EnterKeyController = new Gtk.EventControllerKey { PropagationPhase = Gtk.PropagationPhase.Capture };
        enterKey.KeyPressed += (o, a) => a.RetVal = HandleEnterKey(a.Keyval, a.State);
        multilineSelf.TextView.AddController(enterKey);
        // The text widgets consume Enter, Escape and the characters they insert before the bubble-phase
        // controller of Control sees them: the key events are raised before them, from the capture phase.
        var keyController = KeyController = new Gtk.EventControllerKey { PropagationPhase = Gtk.PropagationPhase.Capture };
        keyController.KeyPressed += (o, a) => a.RetVal = HandleKeyPressed(a.Keyval, a.Keycode, a.State);
        widget.AddController(keyController);
        // Gtk 4: this per-control raw-event handler used a removed *EventArgs type; control-specific
        // input is re-wired via event controllers / native signals and verified at runtime (migration #11).
    }

    /// <summary>
    /// Gets the GTK control.
    /// </summary>
    /// <value>
    /// The GTK control.
    /// </value>
    public override object GtkControl => widget;

    /// <summary>
    /// Applies the control's style to both editors rather than to their Stack wrapper, whose
    /// background would otherwise show beside the entry instead of inside it.
    /// </summary>
    /// <param name="widget">GTK widget to style (ignored; the editors are styled).</param>
    protected override void SetStyle(Widget widget)
    {
        self.Name = Name;
        base.SetStyle(self);
        multilineSelf.TextView.Name = Name;
        base.SetStyle(multilineSelf.TextView);
    }

    /// <summary>
    /// Gets or sets the lines.
    /// </summary>
    /// <value>
    /// The lines.
    /// </value>
    public override string[] Lines
    {
        get
        {
            var text = Text;
            return text.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
        }
        set
        {
            if (value is null || value.Length == 0)
            {
                Text = string.Empty;
            }
            else
            {
                Text = string.Join(Environment.NewLine, value);
            }
        }
    }

    /// <summary>
    /// Gets or sets the maximum length.
    /// </summary>
    /// <value>
    /// The maximum length.
    /// </value>
    public int MaxLength
    {
        // The limit applies to text the user enters only (see EnforceMaxLength): GtkEntry's own max length would
        // also truncate a programmatic Text, which WinForms does not do, so it is not used.
        get => maxLength;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"Value of '{value}' is not valid for 'MaxLength'. 'MaxLength' must be greater than or equal to 0.");
            }

            maxLength = value;
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether this
    /// <see cref="T:System.Windows.Forms.TextBox" /> is multiline.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if multiline; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public override bool Multiline
    {
        get => multiline;
        set
        {
            if (multiline == value)
            {
                return;
            }

            var currentText = Text;
            multiline = value;

            _assigningText = true;
            try
            {
                if (multiline)
                {
                    multilineSelf.TextView.Buffer.Text = currentText;
                    multilineSelf.TextView.Editable = !ReadOnly;
                    multilineSelf.TextView.WrapMode = WordWrap ? Gtk.WrapMode.WordChar : Gtk.WrapMode.None;
                }
                else
                {
                    self.Text = currentText;
                }
            }
            finally
            {
                _assigningText = false;
            }

            _lastText = currentText;

            widget.VisibleChildName = multiline ? "multiline" : "single-line";
            OnMultilineChanged(EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets or sets the password character.
    /// </summary>
    /// <value>
    /// The password character.
    /// </value>
    public virtual char PasswordChar
    {
        get => _passwordChar;
        set
        {
            _passwordChar = value;
            ApplyPasswordMask();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the text is masked with the system password character, which
    /// takes precedence over <see cref="P:System.Windows.Forms.TextBox.PasswordChar" />.
    /// </summary>
    [DefaultValue(false)]
    public bool UseSystemPasswordChar
    {
        get => _useSystemPasswordChar;
        set
        {
            _useSystemPasswordChar = value;
            ApplyPasswordMask();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether pressing ENTER in a multiline text box creates a new line of text
    /// even when the form has an accept button.
    /// </summary>
    [DefaultValue(false)]
    public bool AcceptsReturn
    {
        get => _acceptsReturn;
        set => _acceptsReturn = value;
    }

    private void ApplyPasswordMask()
    {
        var masked = _useSystemPasswordChar || _passwordChar != '\0';
        if (masked)
        {
            self.InvisibleChar = _useSystemPasswordChar ? '\u25CF' : _passwordChar;
        }

        self.Visibility = !masked;
    }

    /// <summary>
    /// Gets or sets the placeholder text.
    /// </summary>
    /// <value>
    /// The placeholder text.
    /// </value>
    public string PlaceholderText
    {
        get { return self.PlaceholderText; }
        set { self.PlaceholderText = value ?? ""; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether read only.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if read only; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public override bool ReadOnly
    {
        get { return multiline ? !multilineSelf.TextView.Editable : self.IsEditable == false; }
        set
        {
            var changed = ReadOnly != value;
            self.IsEditable = value == false;
            multilineSelf.TextView.Editable = value == false;
            if (changed)
            {
                OnReadOnlyChanged(EventArgs.Empty);
            }
        }
    }

    /// <summary>
    /// Gets or sets the currently selected text.
    /// </summary>
    /// <value>
    /// The selected text.
    /// </value>
    public override string SelectedText
    {
        get
        {
            if (multiline)
            {
                if (multilineSelf.TextView.Buffer.GetSelectionBounds(out var multiStart, out var multiEnd))
                {
                    return multilineSelf.TextView.Buffer.GetText(multiStart, multiEnd, false);
                }

                return string.Empty;
            }

            if (self.GetSelectionBounds(out var entryStart, out var entryEnd))
                return self.Text.Substring(entryStart, entryEnd - entryStart);
            else
                return string.Empty;
        }
        set
        {
            PushUndo();
            ReplaceSelectedTextCore(value ?? string.Empty);
            MarkModified();
        }
    }

    /// <summary>
    /// Gets or sets the length of the selection.
    /// </summary>
    /// <value>
    /// The length of the selection.
    /// </value>
    public override int SelectionLength
    {
        get
        {
            if (multiline)
            {
                if (multilineSelf.TextView.Buffer.GetSelectionBounds(out var multiStart, out var multiEnd))
                {
                    return multiEnd.Offset - multiStart.Offset;
                }

                return 0;
            }

            self.GetSelectionBounds(out var start, out var end);

            return end - start;
        }
        set
        {
            Select(SelectionStart, value);
        }
    }

    /// <summary>
    /// Gets or sets the selection start.
    /// </summary>
    /// <value>
    /// The selection start.
    /// </value>
    public override int SelectionStart
    {
        get
        {
            if (multiline)
            {
                if (multilineSelf.TextView.Buffer.GetSelectionBounds(out var multiStart, out var multiEnd))
                {
                    return multiStart.Offset;
                }

                return multilineSelf.TextView.Buffer.CursorPosition;
            }

            self.GetSelectionBounds(out var start, out var end);

            return start;
        }
        set { Select(value, SelectionLength); }
    }

    /// <summary>
    /// Gets or sets the text.
    /// </summary>
    /// <value>
    /// The text.
    /// </value>
    public override string Text
    {
        get
        {
            return multiline
                ? multilineSelf.TextView.Buffer.Text
                : self.Text;
        }
        set
        {
            SetTextCore(() =>
            {
                var newText = value ?? string.Empty;
                _assigningText = true;
                try
                {
                    if (multiline)
                    {
                        multilineSelf.TextView.Buffer.Text = newText;
                    }
                    else
                    {
                        self.Text = newText;
                    }
                }
                finally
                {
                    _assigningText = false;
                }

                _lastText = Text;
            });
        }
    }

    /// <summary>
    /// Gets or sets how text is aligned in the control.
    /// </summary>
    /// <value>
    /// The text alignment.
    /// </value>
    /// <summary>
    /// Gets or sets whether text wraps in a multiline TextBox.
    /// </summary>
    public override bool WordWrap
    {
        get => base.WordWrap;
        set
        {
            base.WordWrap = value;
            multilineSelf.TextView.WrapMode = multiline && value ? Gtk.WrapMode.WordChar : Gtk.WrapMode.None;
        }
    }

    private ScrollBars scrollBars = ScrollBars.Both;

    /// <summary>
    /// Gets or sets which scroll bars are displayed for a multiline TextBox.
    /// </summary>
    public ScrollBars ScrollBars
    {
        get => scrollBars;
        set
        {
            scrollBars = value;
            multilineSelf.VscrollbarPolicy = value is ScrollBars.Vertical or ScrollBars.Both
                ? Gtk.PolicyType.Automatic
                : Gtk.PolicyType.Never;
            multilineSelf.HscrollbarPolicy = value is ScrollBars.Horizontal or ScrollBars.Both
                ? Gtk.PolicyType.Automatic
                : Gtk.PolicyType.Never;
        }
    }

    public HorizontalAlignment TextAlign
    {
        get { return textAlign; }
        set
        {
            textAlign = value;
            if (value == HorizontalAlignment.Left)
            {
                self.Xalign = 0.0f;
                multilineSelf.TextView.Justification = Gtk.Justification.Left;
            }
            else if (value == HorizontalAlignment.Center)
            {
                self.Xalign = 0.5f;
                multilineSelf.TextView.Justification = Gtk.Justification.Center;
            }
            else if (value == HorizontalAlignment.Right)
            {
                self.Xalign = 1.0f;
                multilineSelf.TextView.Justification = Gtk.Justification.Right;
            }
        }
    }

    /// <summary>
    /// Clears the current selection.
    /// </summary>
    public override void DeselectAll()
    {
        SelectionLength = 0;
    }

    /// <summary>
    /// Selects all the text in the control.
    /// </summary>
    public override void SelectAll()
    {
        Select(0, -1);
    }

    /// <summary>
    /// Replaces the current selection (or inserts at the caret when nothing is selected) with
    /// <paramref name="text" />.
    /// </summary>
    /// <param name="text">The replacement text.</param>
    protected override void ReplaceSelectedTextCore(string text) => WithoutMaxLength(() => ReplaceSelectedTextUnlimited(text));

    private void ReplaceSelectedTextUnlimited(string text)
    {
        int pos;
        if (multiline)
        {
            if (multilineSelf.TextView.Buffer.GetSelectionBounds(out var multiStart, out var multiEnd))
            {
                multilineSelf.TextView.Buffer.Delete(ref multiStart, ref multiEnd);
            }

            multilineSelf.TextView.Buffer.InsertAtCursor(text ?? string.Empty);
            MarkModified();
            return;
        }

        if (self.GetSelectionBounds(out var entryStart, out var entryEnd))
        {
            self.DeleteText(entryStart, entryEnd);
            pos = entryStart;
        }
        else
        {
            pos = self.Position;
        }

        self.InsertText(text ?? string.Empty, ref pos);
        self.Position = pos;
    }

    /// <summary>
    /// Appends <paramref name="text" /> at the end of the entry.
    /// </summary>
    /// <param name="text">The text to append.</param>
    protected override void AppendTextCore(string text) => WithoutMaxLength(() => AppendTextUnlimited(text));

    private void AppendTextUnlimited(string text)
    {
        if (multiline)
        {
            // As in WinForms, the caret moves to the end of the appended text and is scrolled into view.
            var buffer = multilineSelf.TextView.Buffer;
            var end = buffer.EndIter;
            buffer.Insert(ref end, text);
            buffer.PlaceCursor(buffer.EndIter);
            ScrollToCaretCore();
            return;
        }

        var pos = self.Text?.Length ?? 0;
        self.InsertText(text, ref pos);
        self.Position = pos;
    }

    /// <summary>
    /// Inserts the text at cursor.
    /// </summary>
    /// <param name="text">
    /// The text.
    /// </param>
    public void InsertTextAtCursor(string text) => WithoutMaxLength(() => InsertTextAtCursorUnlimited(text));

    private void InsertTextAtCursorUnlimited(string text)
    {
        if (text == null) return;
        if (multiline)
        {
            multilineSelf.TextView.Buffer.InsertAtCursor(text);
            MarkModified();
            return;
        }

        var posi = self.CursorPosition;
        self.InsertText(text, ref posi);
    }

    /// <summary>
    /// Selects the specified start.
    /// </summary>
    /// <param name="start">
    /// The start.
    /// </param>
    /// <param name="length">
    /// The length.
    /// </param>
    public override void Select(int start, int length)
    {
        if (multiline)
        {
            start = start < 0 ? 0 : (start > Text.Length ? Text.Length : start);
            var endOffset = length < 0
                ? Text.Length
                : start + length < 0 ? 0 : (start + length > Text.Length ? Text.Length : start + length);
            var startIter = multilineSelf.TextView.Buffer.GetIterAtOffset(start);
            var endIter = multilineSelf.TextView.Buffer.GetIterAtOffset(endOffset);
            multilineSelf.TextView.Buffer.SelectRange(startIter, endIter);
            return;
        }

        self.SelectRegion(start, start + length);
    }

    internal override void ScrollToCaretCore()
    {
        if (multiline)
        {
            multilineSelf.ScrollToCaret();
        }
    }

    // Focus() leaves the selection as it is, as in WinForms: a plain GrabFocus selects all the text of an entry.
    public override bool Focus() => multiline
        ? multilineSelf.TextView.GrabFocus()
        : self.GrabFocusWithoutSelecting();

    /// <summary>
    /// Raises the KeyDown event.
    /// </summary>
    protected override void OnKeyDown(System.Windows.Forms.KeyEventArgs e)
    {
        KeyDown?.Invoke(this, e);
    }

    private sealed class TextBoxWidget : Gtk.Stack, IControlGtk
    {
        public TextBoxWidget()
        {
            Override = new GtkControlOverride(this);
            StyleContext.AddClass("TextBox");
            // Size to the visible page only: a homogeneous stack takes the hidden multiline page's
            // minimum height too, which made a single-line box taller than its designed bounds.
            Hhomogeneous = false;
            Vhomogeneous = false;
        }

        public GtkControlOverride Override { get; set; }
    }

    private void Self_Changed(object sender, EventArgs e)
    {
        // TextChanged used to be suppressed while the widget was not visible, so bindings with
        // DataSourceUpdateMode.OnPropertyChanged (and any logic keyed on TextChanged before the
        // form is shown) never heard programmatic changes. WinForms raises it unconditionally.
        if (!multiline && EnforceMaxLength(self.Text, DeleteFromEntry))
        {
            return;
        }

        OnTextChanged(EventArgs.Empty);
    }

    private void MultilineSelf_Changed(object sender, EventArgs e)
    {
        if (multiline && EnforceMaxLength(multilineSelf.TextView.Buffer.Text, DeleteFromBuffer))
        {
            return;
        }

        OnTextChanged(EventArgs.Empty);
    }

    // Without AcceptsReturn, ENTER in a multiline box presses the form's accept button when there is one;
    // otherwise (and with AcceptsReturn) the text view inserts its new line.
    // The capture-phase key controller of the multiline text view (a seam for tests, which emit key-pressed on it).
    internal Gtk.EventControllerKey EnterKeyController { get; }

    private bool HandleEnterKey(uint keyval, Gdk.ModifierType state)
    {
        const uint KeyReturn = 0xff0d;
        const uint KeyKeypadEnter = 0xff8d;
        if (!multiline || _acceptsReturn || (keyval != KeyReturn && keyval != KeyKeypadEnter)
            || (state & Gdk.ModifierType.ControlMask) != 0)
        {
            return false;
        }

        if (FindForm()?.AcceptButton is not Control button)
        {
            return false;
        }

        button.PerformClick();
        return true;
    }

    private void DeleteFromEntry(int start, int end) => self.DeleteText(start, end);

    private void DeleteFromBuffer(int start, int end)
    {
        var buffer = multilineSelf.TextView.Buffer;
        var startIter = buffer.GetIterAtOffset(start);
        var endIter = buffer.GetIterAtOffset(end);
        buffer.Delete(ref startIter, ref endIter);
    }

    // MaxLength limits what the user types or pastes, not the programmatic API (Text, SelectedText, AppendText,
    // InsertTextAtCursor), as in WinForms. After an edit that is not one of those, the part of the insertion
    // that does not fit is removed again; text that was already longer than the limit is left alone. The
    // insertion is found by comparing with the previous text, not from the caret. Returns true when it removed
    // text: the deletion raises the change that TextChanged is reported for.
    private bool EnforceMaxLength(string text, Action<int, int> delete)
    {
        var previous = _lastText;
        _lastText = text;
        if (_assigningText || maxLength <= 0 || text.Length <= maxLength || text.Length <= previous.Length)
        {
            return false;
        }

        var prefix = 0;
        var limit = Math.Min(previous.Length, text.Length);
        while (prefix < limit && previous[prefix] == text[prefix])
        {
            prefix++;
        }

        var suffix = 0;
        while (suffix < limit - prefix && previous[previous.Length - 1 - suffix] == text[text.Length - 1 - suffix])
        {
            suffix++;
        }

        var excess = text.Length - Math.Max(previous.Length, maxLength);
        var end = text.Length - suffix;
        delete(end - excess, end);
        return true;
    }

    // Runs a programmatic edit that the MaxLength limit does not apply to.
    private void WithoutMaxLength(Action edit)
    {
        var wasAssigning = _assigningText;
        _assigningText = true;
        try
        {
            edit();
        }
        finally
        {
            _assigningText = wasAssigning;
        }

        _lastText = Text;
    }

    /// <summary>
    /// The capture-phase key controller of the wrapper, which raises the key events (a seam for tests).
    /// </summary>
    internal Gtk.EventControllerKey KeyController { get; }

    /// <inheritdoc />
    internal override bool RaisesKeyDownInCapture => true;

    /// <summary>
    /// Raises <see cref="Control.PreviewKeyDown" />, <see cref="KeyDown" /> and <see cref="Control.KeyPress" /> for a key
    /// pressed in the box, before the text widget handles it. Returns <see langword="true" /> when a handler consumed
    /// the key, which then does not reach the text widget.
    /// </summary>
    internal bool HandleKeyPressed(uint keyval, uint keycode, Gdk.ModifierType state)
    {
        var keyData = MapGtkKey(keyval, keycode, state, out _);
        var preview = new PreviewKeyDownEventArgs(keyData);
        OnPreviewKeyDown(preview);

        // Tab is a dialog key, as in WinForms: it moves the focus (GTK does that) without KeyDown, unless the box
        // takes it as input.
        if ((keyData & Keys.KeyCode) == Keys.Tab && !preview.IsInputKey && !(multiline && AcceptsTab))
        {
            return false;
        }

        var keyArgs = new KeyEventArgs(keyData);
        OnKeyDown(keyArgs);
        if (keyArgs.SuppressKeyPress)
        {
            return true;
        }

        // As with WM_KEYDOWN and WM_CHAR, Handled on KeyDown stops a key's own action but not the character it types.
        var character = KeyChar(keyval, state);
        if (character == null)
        {
            return keyArgs.Handled;
        }

        var pressArgs = new KeyPressEventArgs(character.Value);
        OnKeyPress(pressArgs);
        return pressArgs.Handled;
    }

    // The character a key types, for KeyPress: Latin-1 keysyms are their code point and Unicode keysyms are
    // 0x01000000 plus it. Keys that type nothing, and any key with Control or Alt, have none.
    private static char? KeyChar(uint keyval, Gdk.ModifierType state)
    {
        if ((state & (Gdk.ModifierType.ControlMask | Gdk.ModifierType.AltMask)) != 0)
        {
            return null;
        }

        switch (keyval)
        {
            case 0xff0d: // Return
            case 0xff8d: // KP_Enter
                return '\r';
            case 0xff1b: // Escape
                return '\x1b';
            case 0xff08: // BackSpace
                return '\b';
        }

        if ((keyval >= 0x20 && keyval <= 0x7e) || (keyval >= 0xa0 && keyval <= 0xff))
        {
            return (char)keyval;
        }

        if ((keyval & 0xff000000) == 0x01000000 && (keyval & 0x00ffffff) <= 0xffff)
        {
            return (char)(keyval & 0xffff);
        }

        return null;
    }
}