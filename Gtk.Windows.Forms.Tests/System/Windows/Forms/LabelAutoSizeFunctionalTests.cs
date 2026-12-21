namespace System.Windows.Forms;

extern alias gtk;

/// <summary>
/// <see cref="Label.AutoSize" /> sizes the label to its text on one line, as WinForms does, instead of keeping
/// the bounds it was given and wrapping the text inside them.
/// </summary>
/// <remarks>
/// The input-box pattern this pins (bounds first, then <c>AutoSize = true</c>, then the form sized from
/// <see cref="Control.Right" /> before it is shown) left a long prompt wrapped over the text box below it.
/// </remarks>
[Collection("NonParallelCollection")]
public class LabelAutoSizeFunctionalTests
{
    private const string LongText =
        "What is the nuget package output directory for 'C:\\Temp\\ClassLibrary1\\ClassLibrary1\\ClassLibrary1.csproj'?";

    [Fact]
    public void AutoSize_AfterSetBounds_UsesOneLineTextSize()
    {
        var label = new Label { Text = LongText };
        label.SetBounds(9, 20, 100, 13);

        label.AutoSize = true;

        Assert.False(label.self.Wrap);
        Assert.Equal(-1, label.self.WidthRequest);
        Assert.Equal(-1, label.self.HeightRequest);
        Assert.True(label.Width > 100, $"Width {label.Width} should fit the text on one line.");
        Assert.Equal(label.PreferredSize, label.Size);
        Assert.Equal(label.Left + label.Width, label.Right);

        // The position (GTK margins) is not part of the size: same as an unplaced label of the same text.
        var unplaced = new Label { Text = LongText, AutoSize = true };
        Assert.Equal(unplaced.Size, label.Size);

        // One line: as tall as a single line of text.
        var oneLine = new Label { Text = "X", AutoSize = true };
        Assert.Equal(oneLine.Height, label.Height);
    }

    [Fact]
    public void AutoSize_IgnoresSizeAssignments()
    {
        var label = new Label { Text = LongText, AutoSize = true };
        var natural = label.Size;

        label.Size = new(50, 50);

        Assert.Equal(natural, label.Size);
    }

    [Fact]
    public void AutoSizeOff_KeepsBoundsAndWraps()
    {
        var label = new Label { Text = LongText, AutoSize = true };

        label.AutoSize = false;
        label.SetBounds(9, 20, 100, 13);

        Assert.True(label.self.Wrap);
        Assert.Equal(100, label.Width);
        Assert.Equal(13, label.Height);
    }
}
