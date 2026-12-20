using System.Windows.Forms;

namespace Gtk.Windows.Forms.Controls.ControlBase;

/// <summary>
/// ScrollableBoxBase class is a base class for GTK controls that require scrolling functionality. It inherits from Gtk.ScrolledWindow and implements the IControlGtk and IScrollableBoxBase interfaces. The class provides properties for enabling horizontal and vertical scrolling, as well as an AutoScroll property that automatically adjusts the scrollbar policies based on the content size. It also includes an event handler for scroll events, allowing developers to respond to user interactions with the scrollbars. By using ScrollableBoxBase, developers can easily create custom GTK controls that support scrolling while maintaining a consistent look and feel with other GTK controls.
/// </summary>
/// <seealso cref="Gtk.ScrolledWindow" />
/// <seealso cref="Gtk.Windows.Forms.Controls.ControlBase.IControlGtk" />
/// <seealso cref="Gtk.Windows.Forms.Controls.ControlBase.IScrollableBoxBase" />
public abstract class ScrollableBoxBase : Gtk.ScrolledWindow, IControlGtk, IScrollableBoxBase
{
    /// <summary>
    /// Occurs when scroll.
    /// </summary>
    public virtual event System.Windows.Forms.ScrollEventHandler? Scroll;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="Gtk.Windows.Forms.Controls.ControlBase.ScrollableBoxBase" /> class.
    /// </summary>
    public ScrollableBoxBase() : base()
    {
        this.Override = new GtkControlOverride(this);
        base.Halign = Gtk.Align.Start;
        base.Valign = Gtk.Align.Start;
        base.Hexpand = false;
        base.Vexpand = false;
        base.VscrollbarPolicy = Gtk.PolicyType.External;
        base.HscrollbarPolicy = Gtk.PolicyType.External;
        base.OverlayScrolling = false;
        base.Hadjustment.ValueChanged += Hadjustment_ValueChanged;
        base.Vadjustment.ValueChanged += Vadjustment_ValueChanged;
    }

    /// <summary>
    /// Gets or sets a value indicating whether automatic scroll.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if automatic scroll; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public virtual bool AutoScroll
    {
        get => base.VscrollbarPolicy == Gtk.PolicyType.Automatic;
        set
        {
            if (value == true)
            {
                if (VScroll)
                    base.VscrollbarPolicy = Gtk.PolicyType.Automatic;
                if (HScroll)
                    base.HscrollbarPolicy = Gtk.PolicyType.Automatic;
            }
            else
            {
                base.VscrollbarPolicy = Gtk.PolicyType.External;
                base.HscrollbarPolicy = Gtk.PolicyType.External;
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether  horizontal scroll.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if  horizontal scroll; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public bool HScroll
    {
        get;
        set;
    } = true;

    /// <summary>
    /// Gets or sets the
    /// <see cref="Gtk.Windows.Forms.Controls.ControlBase.GtkControlOverride" /> instance that centralizes drawing and styling behavior for this control. This override encapsulates background painting (color and image), image drawing, CSS class management and raises paint events so the control can handle custom painting (both direct Cairo via
    /// <see cref="Gtk.Windows.Forms.Controls.ControlBase.PaintGraphicsEventHandler" /> and System.Drawing via
    /// <see cref="T:System.Windows.Forms.PaintEventHandler" />). The override is typically created and configured in the control's constructor and invoked from the GTK drawing/show handlers.
    /// </summary>
    /// <value>
    /// The active
    /// <see cref="Gtk.Windows.Forms.Controls.ControlBase.GtkControlOverride" /> used by the control.
    /// </value>
    public GtkControlOverride Override
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the underlying scrolled window.
    /// </summary>
    /// <value>
    /// The underlying <see cref="Gtk.ScrolledWindow" />.
    /// </value>
    public Gtk.ScrolledWindow ScrolledWindow { get => this; }

    /// <summary>
    /// Gets or sets a value indicating whether vertical scroll.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if vertical scroll; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    public bool VScroll
    {
        get;
        set;
    } = true;

    /// <summary>
    /// Scrolls the view to the specified horizontal and vertical values.
    /// </summary>
    /// <param name="hscrollValue">
    /// The horizontal scroll value, or -1 to leave it unchanged.
    /// </param>
    /// <param name="vscrollValue">
    /// The vertical scroll value, or -1 to leave it unchanged.
    /// </param>
    /// <returns>
    /// <c>
    /// true
    /// </c> if any scrolling occurred; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </returns>
    public bool ScrollView(double hscrollValue, double vscrollValue)
    {
        var res = false;
        if (hscrollValue > -1 && base.HscrollbarPolicy != Gtk.PolicyType.Never && base.HscrollbarPolicy != Gtk.PolicyType.External)
        {
            res = true;
            base.Hadjustment.Value = hscrollValue;
        }
        if (vscrollValue > -1 && base.VscrollbarPolicy != Gtk.PolicyType.Never && base.VscrollbarPolicy != Gtk.PolicyType.External)
        {
            res = true;
            base.Vadjustment.Value = vscrollValue;
        }

        return res;
    }

    /// <summary>
    /// Adds the child widget. Gtk 4: ScrolledWindow takes a single Child rather than Container.Add.
    /// </summary>
    /// <param name="child">
    /// The child widget.
    /// </param>
    public new void Add(Gtk.Widget child) => Child = child;

    /// <summary>
    /// Adds the class.
    /// </summary>
    /// <param name="cssClass">
    /// The CSS class.
    /// </param>
    public void AddClass(string cssClass)
    {
        this.Override.AddClass(cssClass);
    }

    /// <summary>
    /// Gets the draw rectangle.
    /// </summary>
    /// <returns>
    /// </returns>
    protected virtual Gdk.Rectangle GetDrawRectangle()
    {
        return new Gdk.Rectangle(0, 0, this.AllocatedWidth, this.AllocatedHeight);
    }

    // Gtk 4 removed the OnDrawn draw vfunc and exposes no overridable OnSnapshot; the WinForms
    // BackColor/background is rendered via CSS in the styling migration instead of a draw override.

    /// <summary>
    /// Raises the Scroll event.
    /// </summary>
    protected virtual void OnScroll(System.Windows.Forms.ScrollEventArgs e)
    {
        Scroll?.Invoke(this, e);
    }

    /// <summary>
    /// Called when the control is shown.
    /// </summary>
    protected override void OnShown()
    {
        Override.OnAddClass();
        base.OnShown();
    }

    private void Hadjustment_ValueChanged(object sender, EventArgs e)
    {
        if (Scroll != null)
        {
            var adj = (Gtk.Adjustment)sender;
            OnScroll(new System.Windows.Forms.ScrollEventArgs(ScrollEventType.ThumbTrack, (int)(adj.Value > adj.StepIncrement ? (adj.Value - adj.StepIncrement) : adj.Value), (int)adj.Value, ScrollOrientation.HorizontalScroll));
        }
    }

    private void Vadjustment_ValueChanged(object sender, EventArgs e)
    {
        if (Scroll != null)
        {
            var adj = (Gtk.Adjustment)sender;
            OnScroll(new System.Windows.Forms.ScrollEventArgs(ScrollEventType.ThumbTrack, (int)(adj.Value > adj.StepIncrement ? (adj.Value - adj.StepIncrement) : adj.Value), (int)adj.Value, ScrollOrientation.VerticalScroll));
        }
    }

    /// <summary>
    /// Draws the WinForms background and raises <c>Paint</c> around GTK's own rendering.
    /// </summary>
    /// <param name="snapshot">The snapshot GTK is building.</param>
    /// <remarks>
    /// Gtk4 removed <c>Widget.Drawn</c>, but the <c>snapshot</c> vfunc is overridable and
    /// <see cref="Gtk.Snapshot.AppendCairo" /> yields a Cairo context - so the existing drawing code runs
    /// unchanged. Without this the control's <c>BackgroundImage</c> was never painted and its <c>Paint</c>
    /// handlers never ran.
    /// </remarks>
    protected override void OnSnapshot(Gtk.Snapshot snapshot)
    {
        ButtonBase.DrawOverride(snapshot, this, Override, background: true);
        if (PaintsBelowChildren)
        {
            ButtonBase.DrawOverride(snapshot, this, Override, background: false);
        }

        base.OnSnapshot(snapshot);
        if (!PaintsBelowChildren)
        {
            ButtonBase.DrawOverride(snapshot, this, Override, background: false);
        }
    }

    /// <summary>
    /// Gets a value indicating whether <c>Paint</c> is raised before the child widgets are drawn, so that
    /// docked children (scroll bars) stay visible above what the control paints, as in WinForms.
    /// </summary>
    protected virtual bool PaintsBelowChildren => false;
}