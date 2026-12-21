/*
 * Based on GTK components, it is a cross-platform interface component that is compatible with the native C# control winform interface.
 * Use this component Gtk.Windows.Forms instead of Microsoft.WindowsDesktop.App.WindowsForms, compile once, and run across Windows, Linux, and macOS
 * Technical support 438865652@qq.com，https://www.gtkapp.com, https://gitee.com/easywebfactory, https://github.com/easywebfactory438865652@qq.com，https://www.gtkapp.com, https://gitee.com/easywebfactory, https://github.com/easywebfactory
 * author:chenhongjin
 */
using System.ComponentModel;
using Gtk.Windows.Forms.Controls.ControlBase;

namespace System.Windows.Forms;

/// <summary>
/// Represents a standard Windows label.
/// </summary>
[DesignerCategory("Component")]
public partial class Label : Control
{
    /// <summary>
    /// Underlying GTK-backed label implementation used by this WinForms wrapper.
    /// This field provides the actual GTK widget and properties that the Label
    /// surface forwards to (text, alignment, direction, etc.).
    /// </summary>
    public readonly LabelBase self = new();

    private System.Drawing.ContentAlignment textAlign;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Windows.Forms.Label" /> class.
    /// </summary>
    public Label() : base()
    {
        self.Override.sender = this;
    }

    /// <summary>
    /// Gets the GTK control.
    /// </summary>
    /// <value>
    /// The GTK control.
    /// </value>
    public override object GtkControl => self;

    /// <summary>
    /// Gets or sets a value indicating whether the label is sized to its text, as in WinForms: one line, as
    /// wide as the text needs.
    /// </summary>
    /// <remarks>
    /// The flag used to be stored and nothing more, so a label kept the bounds it was given and its text
    /// wrapped inside them (<see cref="LabelBase" /> wraps by default), spilling over whatever lay below.
    /// While on, the widget carries no size request and does not wrap, and size assignments are ignored.
    /// </remarks>
    public override bool AutoSize
    {
        get => base.AutoSize;
        set
        {
            base.AutoSize = value;
            self.Wrap = !value;
            if (value)
            {
                self.WidthRequest = -1;
                self.HeightRequest = -1;
            }
        }
    }

    /// <summary>
    /// Gets the size the label's text needs on one line.
    /// </summary>
    public override System.Drawing.Size PreferredSize
    {
        get
        {
            // GTK measures a widget with its margins, and the port positions controls by margin.
            self.Measure(Gtk.Orientation.Horizontal, -1, out _, out var width, out _, out _);
            width -= self.MarginStart + self.MarginEnd;
            self.Measure(Gtk.Orientation.Vertical, -1, out _, out var height, out _, out _);
            height -= self.MarginTop + self.MarginBottom;
            return new System.Drawing.Size(Math.Max(0, width), Math.Max(0, height));
        }
    }

    /// <summary>
    /// Gets or sets the width; with <see cref="AutoSize" /> on it is the text's width and cannot be set.
    /// </summary>
    public override int Width
    {
        get => AutoSize ? PreferredSize.Width : base.Width;
        set
        {
            if (!AutoSize)
            {
                base.Width = value;
            }
        }
    }

    /// <summary>
    /// Gets or sets the height; with <see cref="AutoSize" /> on it is the text's height and cannot be set.
    /// </summary>
    public override int Height
    {
        get => AutoSize ? PreferredSize.Height : base.Height;
        set
        {
            if (!AutoSize)
            {
                base.Height = value;
            }
        }
    }

    /// <summary>
    /// Attempts to set focus to the label's underlying GTK widget.
    /// Override ensures Focus() works for Label even if widget focus plumbing differs.
    /// </summary>
    public override bool Focus()
    {
        // If the underlying GTK-backed widget is available, request/mark focus on it.
        if (self is Gtk.Widget w)
        {
            // Some GTK wrapper implementations expose explicit IsFocus flag; try to set it.
            try
            {
                w.GrabFocus();
                return w.IsFocus;
            }
            catch
            {
                // Fall back to base behavior if direct set fails.
            }
        }

        return base.Focus();
    }

    /// <summary>
    /// Gets or sets the right to left.
    /// </summary>
    /// <value>
    /// The right to left.
    /// </value>
    public override RightToLeft RightToLeft
    {
        get { return self.Direction == Gtk.TextDirection.Rtl ? RightToLeft.Yes : RightToLeft.No; }
        set { self.Direction = value == RightToLeft.Yes ? Gtk.TextDirection.Rtl : Gtk.TextDirection.Ltr; }
    }

    /// <summary>
    /// Gets or sets the text.
    /// </summary>
    /// <value>
    /// The text.
    /// </value>
    private string _text = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether <c>&amp;</c> in <see cref="Text" /> marks a mnemonic.
    /// </summary>
    [DefaultValue(true)]
    public bool UseMnemonic { get; set; } = true;

    public override string Text
    {
        get => _text;
        set
        {
            _text = value ?? string.Empty;
            Mnemonics.Apply(self, _text, UseMnemonic);
        }
    }

    /// <summary>
    /// Gets or sets the text align.
    /// </summary>
    /// <value>
    /// The text align.
    /// </value>
    public System.Drawing.ContentAlignment TextAlign
    {
        get { return textAlign; }
        set
        {
            textAlign = value;
            if (value == System.Drawing.ContentAlignment.TopLeft)
            {
                self.Xalign = 0.0f;
                self.Yalign = 0.0f;
            }
            else if (value == System.Drawing.ContentAlignment.TopCenter)
            {
                self.Xalign = 0.5f;
                self.Yalign = 0.0f;
            }
            else if (value == System.Drawing.ContentAlignment.TopRight)
            {
                self.Xalign = 1.0f;
                self.Yalign = 0.0f;
            }
            else if (value == System.Drawing.ContentAlignment.MiddleLeft)
            {
                self.Xalign = 0.0f;
                self.Yalign = 0.5f;
            }
            else if (value == System.Drawing.ContentAlignment.MiddleCenter)
            {
                self.Xalign = 0.5f;
                self.Yalign = 0.5f;
            }
            else if (value == System.Drawing.ContentAlignment.MiddleRight)
            {
                self.Xalign = 1.0f;
                self.Yalign = 0.5f;
            }
            else if (value == System.Drawing.ContentAlignment.BottomLeft)
            {
                self.Xalign = 0.0f;
                self.Yalign = 1.0f;
            }
            else if (value == System.Drawing.ContentAlignment.BottomCenter)
            {
                self.Xalign = 0.5f;
                self.Yalign = 1.0f;
            }
            else if (value == System.Drawing.ContentAlignment.BottomRight)
            {
                self.Xalign = 1.0f;
                self.Yalign = 1.0f;
            }
        }
    }
}
