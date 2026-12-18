using Gtk;

namespace Gtk.Windows.Forms.Controls.ControlBase;

/// <summary>
/// TabPageBase class is a base class for GTK tab page controls, providing common functionality and properties for derived classes. It inherits from ScrollableBoxBase, allowing it to support scrolling functionality for the content within the tab page. The class includes a Gtk.Overlay control, which can be used to display additional content or controls on top of the main content of the tab page. By using TabPageBase, developers can easily create custom tab page controls that are compatible with the GTK system and provide consistent behavior across different platforms.
/// </summary>
/// <seealso cref="Gtk.Windows.Forms.Controls.ControlBase.ScrollableBoxBase" />
public sealed class TabPageBase : ScrollableBoxBase
{
    /// <summary>
    /// The content
    /// </summary>
    public Gtk.Overlay Content = new();

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="Gtk.Windows.Forms.Controls.ControlBase.TabPageBase" /> class.
    /// </summary>
    public TabPageBase() : base()
    {
        this.Override = new GtkControlOverride(this);
        this.Override.AddClass("TabPage");
        this.Content.SetMargin(0);
        this.Content.Halign = Align.Fill;
        this.Content.Valign = Align.Fill;
        this.Content.Hexpand = false;
        this.Content.Vexpand = false;
        this.Content.AddChild(new Gtk.DrawingArea() { Halign = Align.Fill, Valign = Align.Fill }); // a DrawingArea, not a Fixed: its Resize drives the dock/anchor pass (Control.HookLayoutParent)
        base.Halign = Align.Fill;
        base.Valign = Align.Fill;
        base.Add(Content);
    }

    // Gtk 4 removed the OnDrawn draw vfunc and exposes no overridable OnSnapshot; the WinForms
    // BackColor/background is rendered via CSS in the styling migration instead of a draw override.

    /// <summary>
    /// Called when the control is shown.
    /// </summary>
    protected override void OnShown()
    {
        Override.OnAddClass();
        base.OnShown();
    }
}