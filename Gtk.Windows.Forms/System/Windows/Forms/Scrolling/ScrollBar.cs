using System.ComponentModel;
using Gtk;

namespace System.Windows.Forms;

/// <summary>
/// Implements the basic functionality of a scroll bar control.
/// </summary>
/// <remarks>
/// The WinForms model is mapped onto the GTK adjustment as <c>Lower = Minimum</c>,
/// <c>Upper = Maximum + 1</c>, <c>PageSize = PageIncrement = LargeChange</c>, so the thumb can be dragged to
/// <c>Maximum - LargeChange + 1</c> exactly as in WinForms. <see cref="Scroll" /> is raised only for
/// changes that come from the user (or from code writing to <see cref="Adjustment" /> directly), never for a
/// write to <see cref="Value" />, which raises <see cref="ValueChanged" /> alone.
/// </remarks>
[DefaultProperty(nameof(Value))]
[DefaultEvent(nameof(Scroll))]
public abstract partial class ScrollBar : Control
{
    private int _minimum;

    private int _maximum = 100;

    private int _largeChange = 10;

    private int _smallChange = 1;

    private int _value;

    private bool _programmatic;

    /// <summary>
    /// Occurs when scroll.
    /// </summary>
    public virtual event ScrollEventHandler? Scroll;

    /// <summary>
    /// Occurs when value changed.
    /// </summary>
    public virtual event EventHandler? ValueChanged;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Windows.Forms.ScrollBar" /> class.
    /// </summary>
    public ScrollBar() : base()
    {
        if (Adjustment != null)
        {
            SyncAdjustment();
            Adjustment.ValueChanged += Control_ValueChanged;
        }
    }

    /// <summary>
    /// Gets the adjustment.
    /// </summary>
    /// <value>
    /// The adjustment.
    /// </value>
    public virtual Adjustment? Adjustment { get; }

    /// <summary>
    /// Gets or sets the value added to or subtracted from <see cref="Value" /> for a large scroll; it is also
    /// the size of the thumb. It never exceeds <c>Maximum - Minimum + 1</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int LargeChange
    {
        get => Math.Min(_largeChange, _maximum - _minimum + 1);
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "LargeChange must not be negative.");
            }

            _largeChange = value;
            SyncAdjustment();
        }
    }

    /// <summary>
    /// Gets or sets the upper limit of the scrollable range. A <see cref="Minimum" /> above it is lowered to
    /// match, and a <see cref="Value" /> above it is brought down.
    /// </summary>
    public int Maximum
    {
        get => _maximum;
        set
        {
            if (_maximum == value)
            {
                return;
            }

            if (_minimum > value)
            {
                _minimum = value;
            }

            _maximum = value;
            ClampValueAndSync();
        }
    }

    /// <summary>
    /// Gets or sets the lower limit of the scrollable range. A <see cref="Maximum" /> below it is raised to
    /// match, and a <see cref="Value" /> below it is brought up.
    /// </summary>
    public int Minimum
    {
        get => _minimum;
        set
        {
            if (_minimum == value)
            {
                return;
            }

            if (_maximum < value)
            {
                _maximum = value;
            }

            _minimum = value;
            ClampValueAndSync();
        }
    }

    /// <summary>
    /// Gets or sets the value added to or subtracted from <see cref="Value" /> for a small scroll.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int SmallChange
    {
        get => Math.Min(_smallChange, LargeChange);
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "SmallChange must not be negative.");
            }

            _smallChange = value;
            SyncAdjustment();
        }
    }

    /// <summary>
    /// Gets or sets the position of the thumb, between <see cref="Minimum" /> and <see cref="Maximum" />.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside that range.</exception>
    public int Value
    {
        get => _value;
        set
        {
            if (value < _minimum || value > _maximum)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value,
                    $"Value must be between {_minimum} and {_maximum}.");
            }

            SetValue(value);
        }
    }

    /// <summary>
    /// Raises the Scroll event.
    /// </summary>
    protected virtual void OnScroll(System.Windows.Forms.ScrollEventArgs e)
    {
        Scroll?.Invoke(this, e);
    }

    /// <summary>
    /// Raises the ValueChanged event.
    /// </summary>
    protected virtual void OnValueChanged(EventArgs e)
    {
        ValueChanged?.Invoke(this, e);
    }

    private void SetValue(int value)
    {
        var changed = _value != value;
        _value = value;
        SyncAdjustment();
        if (changed)
        {
            OnValueChanged(EventArgs.Empty);
        }
    }

    private void ClampValueAndSync()
    {
        var clamped = Math.Max(_minimum, Math.Min(_maximum, _value));
        SetValue(clamped);
    }

    private void SyncAdjustment()
    {
        var adjustment = Adjustment;
        if (adjustment == null)
        {
            return;
        }

        var large = LargeChange;
        _programmatic = true;
        try
        {
            adjustment.Configure(_value, _minimum, _maximum + 1d, SmallChange, large, large);
        }
        finally
        {
            _programmatic = false;
        }
    }

    private void Control_ValueChanged(object sender, EventArgs e)
    {
        if (_programmatic || Adjustment == null)
        {
            return;
        }

        var oldValue = _value;
        var newValue = (int)Adjustment.Value;
        if (newValue == oldValue)
        {
            return;
        }

        // WinForms order: Scroll is raised while Value still holds the old value, a handler may change
        // NewValue, then Value is assigned and ValueChanged follows. The event type is guessed from the
        // size of the delta (GTK does not say whether the user dragged the thumb or clicked the trough).
        var type = Math.Abs(newValue - oldValue) >= LargeChange && LargeChange > SmallChange
            ? (newValue > oldValue ? ScrollEventType.LargeIncrement : ScrollEventType.LargeDecrement)
            : (newValue > oldValue ? ScrollEventType.SmallIncrement : ScrollEventType.SmallDecrement);
        var args = new ScrollEventArgs(type, oldValue, newValue);
        OnScroll(args);
        var applied = Math.Max(_minimum, Math.Min(_maximum, args.NewValue));
        if (applied == newValue)
        {
            // Unchanged by the handler: keep the adjustment as the caller configured it.
            _value = newValue;
            OnValueChanged(e);
        }
        else
        {
            SetValue(applied);
        }
    }
}
