
namespace Gtk.Windows.Forms.Controls.ControlBase;

/// <summary>
/// RichTextBoxBase class is a base class for GTK rich text box controls, providing common functionality and properties for derived classes. It inherits from ScrollableBoxBase, allowing it to support scrolling functionality for the rich text content. The class includes a Gtk.TextView control, which is used to display and edit rich text content. By using RichTextBoxBase, developers can easily create rich text box controls that are compatible with the GTK system and provide consistent behavior across different platforms.
/// </summary>
/// <seealso cref="Gtk.Windows.Forms.Controls.ControlBase.ScrollableBoxBase" />
public sealed class RichTextBoxBase : ScrollableBoxBase
{

    internal Gtk.TextView TextView = new();

    private bool _caretScrollQueued;

    /// <summary>
    /// Scrolls the view so the caret (the buffer's insert mark) is visible.
    /// </summary>
    internal void ScrollToCaret()
    {
        TextView.ScrollToMark(TextView.Buffer.InsertMark, 0, false, 0, 0);
        // GTK measures line heights lazily in an idle pass, so a scroll right after a large insertion
        // resolves against estimated heights and can stop short. Repeat it once, from a default-priority
        // idle that runs after that pass; coalesced so a burst of appends queues a single repeat.
        if (_caretScrollQueued)
        {
            return;
        }

        _caretScrollQueued = true;
        GLib.Idle.Add(() =>
        {
            _caretScrollQueued = false;
            if (TextView.Handle == IntPtr.Zero)
            {
                return false; // disposed while queued
            }

            TextView.ScrollToMark(TextView.Buffer.InsertMark, 0, false, 0, 0);
            return false;
        });
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="Gtk.Windows.Forms.Controls.ControlBase.RichTextBoxBase" /> class.
    /// </summary>
    public RichTextBoxBase() : base()
    {
        this.StyleContext.AddClass("RichTextBox");
        this.TextView.SetMargin(0);
        this.TextView.WrapMode = Gtk.WrapMode.Char;
        this.TextView.Halign = Gtk.Align.Fill;
        this.TextView.Valign = Gtk.Align.Fill;
        this.TextView.Hexpand = true;
        this.TextView.Vexpand = true;
        this.AutoScroll = true;
        this.Add(TextView);
    }
}
