extern alias gtk;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Size = global::System.Drawing.Size;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// Cross-thread marshalling, mouse delivery during a drag, scroll bars, cursors and the clipboard: the
/// WinForms behaviours a viewer control depends on. "Oracle" values were observed on real WinForms.
/// </summary>
[Collection("NonParallelCollection")]
public class ViewerInteractionFunctionalTests
{
    public ViewerInteractionFunctionalTests() => Application.Init();

    private static bool Pump(Func<bool> condition, int timeoutMs = 5000) =>
        global::System.Windows.Forms.AnchorBaselineTestSupport.PumpUntil(condition, timeoutMs);

    // ---- Invoke / BeginInvoke from a pool thread -------------------------

    [Fact]
    public void Invoke_FromAPoolThread_RunsOnTheUiThreadAndBlocksUntilDone()
    {
        using var panel = new Panel();
        var uiThread = Environment.CurrentManagedThreadId;
        var ranOn = -1;
        var finished = false;
        var ranWhenInvokeReturned = false;
        var returned = (object?)null;

        var worker = Task.Run(() =>
        {
            returned = panel.Invoke(new Func<int>(() =>
            {
                ranOn = Environment.CurrentManagedThreadId;
                Thread.Sleep(50);
                finished = true;
                return 42;
            }));
            ranWhenInvokeReturned = finished;
        });

        // Nothing drains the main loop yet, so Invoke must still be waiting and the delegate not have run.
        Thread.Sleep(150);
        Assert.False(worker.IsCompleted, "Invoke returned without the UI thread running the delegate");
        Assert.Equal(-1, ranOn);

        Assert.True(Pump(() => worker.IsCompleted), "Invoke never completed once the main loop ran");
        worker.GetAwaiter().GetResult();

        Assert.Equal(uiThread, ranOn);
        Assert.True(ranWhenInvokeReturned, "Invoke returned before the delegate finished");
        Assert.Equal(42, returned);
    }

    [Fact]
    public void Invoke_FromAPoolThread_RethrowsTheDelegatesException()
    {
        using var panel = new Panel();
        Exception? caught = null;

        var worker = Task.Run(() =>
        {
            try
            {
                panel.Invoke(new Action(() => throw new InvalidOperationException("boom")));
            }
            catch (Exception ex)
            {
                caught = ex;
            }
        });

        Assert.True(Pump(() => worker.IsCompleted));
        Assert.IsType<InvalidOperationException>(caught);
        Assert.Equal("boom", caught!.Message);
    }

    [Fact]
    public void BeginInvoke_FromAPoolThread_RunsOnTheUiThreadAfterwardsAndEndInvokeReturnsTheResult()
    {
        using var panel = new Panel();
        var uiThread = Environment.CurrentManagedThreadId;
        var ranOn = -1;
        IAsyncResult? handle = null;
        var returnedImmediately = false;

        var worker = Task.Run(() =>
        {
            handle = panel.BeginInvoke(new Func<string>(() =>
            {
                ranOn = Environment.CurrentManagedThreadId;
                return "done";
            }));
            returnedImmediately = ranOn == -1;
        });

        Assert.True(Pump(() => worker.IsCompleted));
        Assert.True(returnedImmediately, "BeginInvoke must not wait for the delegate");
        Assert.True(Pump(() => handle!.IsCompleted), "the queued delegate never ran on the main loop");
        Assert.Equal(uiThread, ranOn);
        Assert.Equal("done", panel.EndInvoke(handle!));
    }

    // ---- Mouse delivery while a button is held ---------------------------

    private sealed class MouseProbe : Panel
    {
        public readonly List<string> Events = new();

        protected override void OnMouseDown(MouseEventArgs e) => Events.Add($"Down {e.Button} {e.X},{e.Y}");

        protected override void OnMouseMove(MouseEventArgs e) => Events.Add($"Move {e.Button} {e.X},{e.Y}");

        protected override void OnMouseUp(MouseEventArgs e) => Events.Add($"Up {e.Button} {e.X},{e.Y}");

        protected internal override void OnClick(EventArgs e) => Events.Add("Click");
    }

    [Fact]
    public void MouseMoveAndUp_KeepArrivingWithClientCoordinatesWhenThePointerLeavesTheControl()
    {
        // Oracle: with the mouse captured by MouseDown, MouseMove/MouseUp carry Button=Left and client
        // coordinates that may be negative or beyond the size. GTK delivers those events to the pressed widget
        // (implicit grab); the control must pass them on unclipped. The grab itself is GTK's and is not
        // exercised here, since no pointer can be injected into a test display.
        using var probe = new MouseProbe { Size = new Size(100, 80) };

        probe.HandlePointerPressed(MouseButtons.Left, 1, 10, 10);
        probe.HandlePointerMotion(60, 40);
        probe.HandlePointerMotion(-30, 200);
        probe.HandlePointerMotion(500, -20);
        probe.HandlePointerReleased(MouseButtons.Left, clickComesFromButton: false, 500, -20);
        probe.HandlePointerMotion(5, 5);

        Assert.Equal(
            new[]
            {
                "Down Left 10,10",
                "Move Left 60,40",
                "Move Left -30,200",
                "Move Left 500,-20",
                "Up Left 500,-20",
                "Move None 5,5",
            },
            probe.Events);
    }

    [Fact]
    public void ReleasingOutsideAnAllocatedControl_RaisesMouseUpButNoClick()
    {
        // Oracle: a press inside and a release outside raises MouseUp but not Click.
        var probe = new MouseProbe { Size = new Size(100, 80) };
        using var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(probe);
        form.Show();
        Assert.True(Pump(() => probe.Widget!.AllocatedWidth > 0));

        probe.HandlePointerPressed(MouseButtons.Left, 1, 10, 10);
        probe.HandlePointerReleased(MouseButtons.Left, false, 400, 10);
        probe.HandlePointerPressed(MouseButtons.Left, 1, 10, 10);
        probe.HandlePointerReleased(MouseButtons.Left, false, 12, 12);

        Assert.Equal(1, probe.Events.Count(e => e == "Click"));
        Assert.Equal(2, probe.Events.Count(e => e.StartsWith("Up ", StringComparison.Ordinal)));
    }

    // ---- Scroll bars -----------------------------------------------------

    public static TheoryData<string> BarKinds() => new() { "h", "v" };

    private static ScrollBar NewBar(string kind) => kind == "h" ? new HScrollBar() : new VScrollBar();

    [Theory]
    [MemberData(nameof(BarKinds))]
    public void ScrollBar_StartsWithTheWinFormsDefaults(string kind)
    {
        // Oracle: min=0 max=100 largeChange=10 smallChange=1 value=0.
        using var bar = NewBar(kind);

        Assert.Equal((0, 100, 10, 1, 0), (bar.Minimum, bar.Maximum, bar.LargeChange, bar.SmallChange, bar.Value));
    }

    [Theory]
    [MemberData(nameof(BarKinds))]
    public void ScrollBar_ValueWrite_RaisesValueChangedOnceAndNeverScroll(string kind)
    {
        // Oracle: Value=50 -> ValueChanged 1, Scroll 0; writing 50 again raises nothing.
        using var bar = NewBar(kind);
        int changed = 0, scrolled = 0;
        bar.ValueChanged += (_, _) => changed++;
        bar.Scroll += (_, _) => scrolled++;

        bar.Value = 50;
        bar.Value = 50;

        Assert.Equal(50, bar.Value);
        Assert.Equal(1, changed);
        Assert.Equal(0, scrolled);
    }

    [Theory]
    [MemberData(nameof(BarKinds))]
    public void ScrollBar_ValueOutsideTheRange_Throws(string kind)
    {
        // Oracle: 101 and -1 throw ArgumentOutOfRangeException; 100 is accepted (it equals Maximum).
        using var bar = NewBar(kind);

        Assert.Throws<ArgumentOutOfRangeException>(() => bar.Value = 101);
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.Value = -1);
        bar.Value = 100;
        Assert.Equal(100, bar.Value);
    }

    [Theory]
    [MemberData(nameof(BarKinds))]
    public void ScrollBar_MaximumAndMinimum_PullTheValueAndTheOtherLimitAlong(string kind)
    {
        // Oracle: Maximum=200 LargeChange=40 Value=200 -> 200; then Maximum=50 pulls Value to 50;
        // Minimum=10 pushes a Value of 0 up to 10; Minimum=60 above Maximum=50 raises Maximum to 60.
        using var bar = NewBar(kind);
        bar.Maximum = 200;
        bar.LargeChange = 40;
        bar.Value = 200;
        Assert.Equal(200, bar.Value);

        bar.Value = 0;
        bar.Maximum = 50;
        Assert.Equal(0, bar.Value);
        bar.Value = 50;
        bar.Maximum = 30;
        Assert.Equal(30, bar.Value);

        bar.Value = 30;
        bar.Minimum = 40;
        Assert.Equal((40, 40), (bar.Minimum, bar.Maximum));
        Assert.Equal(40, bar.Value);
        bar.Minimum = 60;
        Assert.Equal((60, 60, 60), (bar.Minimum, bar.Maximum, bar.Value));
    }

    [Theory]
    [MemberData(nameof(BarKinds))]
    public void ScrollBar_LargeChangeIsClampedAndNegativeChangesThrow(string kind)
    {
        // Oracle: LargeChange=200 reads back 101 (Maximum - Minimum + 1); -5 throws for both changes.
        using var bar = NewBar(kind);

        bar.LargeChange = 200;

        Assert.Equal(101, bar.LargeChange);
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.LargeChange = -5);
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.SmallChange = -5);
    }

    [Theory]
    [MemberData(nameof(BarKinds))]
    public void ScrollBar_UserMovement_RaisesScrollAndValueChanged_AndTheThumbStopsAtMaximumMinusLargeChangePlusOne(string kind)
    {
        // The user moves the thumb through the GTK adjustment. WinForms limits the thumb to
        // Maximum - LargeChange + 1 = 91 for the defaults.
        using var bar = NewBar(kind);
        var scrolls = new List<(int Old, int New, ScrollEventType Type)>();
        var changed = 0;
        bar.Scroll += (_, e) => scrolls.Add((e.OldValue, e.NewValue, e.Type));
        bar.ValueChanged += (_, _) => changed++;

        bar.Adjustment!.Value = 5;
        bar.Adjustment.Value = 100;

        Assert.Equal(2, changed);
        Assert.Equal(91, bar.Value);
        Assert.Equal((0, 5, ScrollEventType.SmallIncrement), scrolls[0]);
        Assert.Equal(5, scrolls[1].Old);
        Assert.Equal(91, scrolls[1].New);
    }

    // ---- Cursors ---------------------------------------------------------

    [Fact]
    public void Cursor_AssignedBeforeTheControlIsShown_IsAppliedToTheWidgetWhenItAppears()
    {
        var hand = new Panel { Size = new Size(50, 50), Cursor = Cursors.Hand };
        var move = new Panel { Size = new Size(50, 50), Cursor = Cursors.SizeAll };
        var text = new Panel { Size = new Size(50, 50), Cursor = Cursors.IBeam };
        var plain = new Panel { Size = new Size(50, 50), Cursor = Cursors.Default };
        using var form = new Form { ClientSize = new Size(300, 100) };
        form.Controls.AddRange(new Control[] { hand, move, text, plain });
        form.Show();

        Assert.True(Pump(() => hand.Widget!.IsRealized && move.Widget!.IsRealized && text.Widget!.IsRealized && plain.Widget!.IsRealized));
        Assert.Equal(Cursors.Hand.GdkCursorName, hand.Widget!.Cursor?.Name);
        Assert.Equal(Cursors.SizeAll.GdkCursorName, move.Widget!.Cursor?.Name);
        Assert.Equal(Cursors.IBeam.GdkCursorName, text.Widget!.Cursor?.Name);
        Assert.Equal(Cursors.Default.GdkCursorName, plain.Widget!.Cursor?.Name);
        Assert.NotNull(Cursors.Hand.GdkCursorName);
        Assert.NotEqual(Cursors.Hand.GdkCursorName, Cursors.IBeam.GdkCursorName);
    }

    [Fact]
    public void Cursor_ChangedWhileShown_IsAppliedImmediately()
    {
        var panel = new Panel { Size = new Size(50, 50) };
        using var form = new Form { ClientSize = new Size(200, 100) };
        form.Controls.Add(panel);
        form.Show();
        Assert.True(Pump(() => panel.Widget!.IsRealized));

        panel.Cursor = Cursors.SizeAll;
        Assert.Equal(Cursors.SizeAll.GdkCursorName, panel.Widget!.Cursor?.Name);

        panel.Cursor = Cursors.Hand;
        Assert.Equal(Cursors.Hand.GdkCursorName, panel.Widget.Cursor?.Name);

        panel.Cursor = Cursors.Default;
        Assert.Equal(Cursors.Default.GdkCursorName, panel.Widget.Cursor?.Name);
    }

    // ---- Clipboard -------------------------------------------------------

    [Fact]
    public void Clipboard_SetText_ThenGetText_RoundTrips()
    {
        var text = "clipboard " + Guid.NewGuid().ToString("N");

        Clipboard.SetText(text);

        Assert.True(Pump(() => Clipboard.GetText() == text, 3000), $"read back '{Clipboard.GetText()}'");
    }
}
