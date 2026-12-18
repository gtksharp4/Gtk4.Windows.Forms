namespace System.Windows.Forms;

using Size = global::System.Drawing.Size;
using Point = global::System.Drawing.Point;
using Rectangle = global::System.Drawing.Rectangle;

/// <summary>
/// A custom-painted control must receive <c>OnPaint</c> and the <c>Paint</c> event whichever WinForms
/// base class it derives from. Oracle (real WinForms): a <see cref="Control"/>, a <see cref="UserControl"/> and
/// a control that sets <c>UserPaint | AllPaintingInWmPaint | OptimizedDoubleBuffer</c> (or
/// <c>DoubleBuffered</c>) all get a WM_PAINT after the form is shown, raising <c>OnPaint</c> then <c>Paint</c>;
/// <c>Invalidate()</c> and <c>Invalidate(Rectangle)</c> schedule another one.
/// </summary>
[Collection("NonParallelCollection")]
public class CustomControlPaintFunctionalTests
{
    private sealed class PlainControl : Control
    {
        public int OnPaintCalls;

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintCalls++;
            base.OnPaint(e);
        }
    }

    private sealed class PlainUserControl : UserControl
    {
        public int OnPaintCalls;

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintCalls++;
            base.OnPaint(e);
        }
    }

    private sealed class StyledUserControl : UserControl
    {
        public int OnPaintCalls;

        public StyledUserControl() =>
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintCalls++;
            base.OnPaint(e);
        }
    }

    private sealed class BufferedUserControl : UserControl
    {
        public int OnPaintCalls;

        public BufferedUserControl() => DoubleBuffered = true;

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintCalls++;
            base.OnPaint(e);
        }
    }

    private sealed class PlainPanel : Panel
    {
        public int OnPaintCalls;

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintCalls++;
            base.OnPaint(e);
        }
    }

    public CustomControlPaintFunctionalTests() => Application.Init();

    private static Form ShowWith(Control control)
    {
        control.Size = new Size(120, 80);
        control.Location = new Point(10, 10);
        var form = new Form { ClientSize = new Size(300, 200) };
        form.Controls.Add(control);
        form.Show();
        return form;
    }

    private static bool Pump(Func<bool> condition) => AnchorBaselineTestSupport.PumpUntil(condition, 5000);

    [Fact]
    public void PlainControl_ReceivesOnPaintAndPaint()
    {
        var control = new PlainControl();
        var paintEvents = 0;
        control.Paint += (_, _) => paintEvents++;
        using var form = ShowWith(control);

        Assert.True(Pump(() => control.OnPaintCalls > 0 && paintEvents > 0),
            $"a Control subclass never painted (OnPaint={control.OnPaintCalls}, Paint events={paintEvents})");
    }

    [Fact]
    public void PlainUserControl_ReceivesOnPaintAndPaint()
    {
        var control = new PlainUserControl();
        var paintEvents = 0;
        control.Paint += (_, _) => paintEvents++;
        using var form = ShowWith(control);

        Assert.True(Pump(() => control.OnPaintCalls > 0 && paintEvents > 0),
            $"a UserControl never painted (OnPaint={control.OnPaintCalls}, Paint events={paintEvents})");
    }

    [Fact]
    public void UserControlWithCustomPaintStyles_ReceivesOnPaint()
    {
        var control = new StyledUserControl();
        var paintEvents = 0;
        control.Paint += (_, _) => paintEvents++;
        using var form = ShowWith(control);

        Assert.True(Pump(() => control.OnPaintCalls > 0 && paintEvents > 0),
            $"OnPaint={control.OnPaintCalls}, Paint events={paintEvents}");
    }

    [Fact]
    public void DoubleBufferedUserControl_ReceivesOnPaint()
    {
        var control = new BufferedUserControl();
        using var form = ShowWith(control);

        Assert.True(Pump(() => control.OnPaintCalls > 0), "a DoubleBuffered UserControl never painted");
    }

    [Fact]
    public void Panel_StillReceivesOnPaint()
    {
        var control = new PlainPanel();
        using var form = ShowWith(control);

        Assert.True(Pump(() => control.OnPaintCalls > 0), "a Panel subclass never painted");
    }

    [Fact]
    public void PaintEventArgs_CarryAGraphicsAndAClipRectangleInsideTheControl()
    {
        var control = new PlainControl();
        Rectangle clip = default;
        object? graphics = null;
        control.Paint += (_, e) =>
        {
            clip = e.ClipRectangle;
            graphics = e.Graphics;
        };
        using var form = ShowWith(control);

        Assert.True(Pump(() => graphics != null), "no Paint event arrived");
        Assert.True(clip.Width > 0 && clip.Height > 0, $"empty ClipRectangle {clip}");
        Assert.True(clip.Width <= 120 && clip.Height <= 80, $"ClipRectangle {clip} exceeds the 120x80 control");
    }

    public static TheoryData<string> Controls() => new() { "control", "usercontrol", "styled", "panel" };

    private static (Control Control, Func<int> Count) Make(string kind)
    {
        switch (kind)
        {
            case "control":
                var c = new PlainControl();
                return (c, () => c.OnPaintCalls);
            case "usercontrol":
                var u = new PlainUserControl();
                return (u, () => u.OnPaintCalls);
            case "styled":
                var s = new StyledUserControl();
                return (s, () => s.OnPaintCalls);
            default:
                var p = new PlainPanel();
                return (p, () => p.OnPaintCalls);
        }
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Invalidate_RaisesAnotherPaint(string kind)
    {
        var (control, count) = Make(kind);
        using var form = ShowWith(control);
        Assert.True(Pump(() => count() > 0), "no initial paint");
        Pump(() => false && count() < 0); // let the first frame settle
        AnchorBaselineTestSupport.PumpUntil(() => false, 300);
        var before = count();

        control.Invalidate();

        Assert.True(Pump(() => count() > before), "Invalidate() did not trigger a repaint");
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void InvalidateRectangle_RaisesAnotherPaint(string kind)
    {
        var (control, count) = Make(kind);
        using var form = ShowWith(control);
        Assert.True(Pump(() => count() > 0), "no initial paint");
        AnchorBaselineTestSupport.PumpUntil(() => false, 300);
        var before = count();

        control.Invalidate(new Rectangle(0, 0, 20, 20));

        Assert.True(Pump(() => count() > before), "Invalidate(Rectangle) did not trigger a repaint");
    }
}
