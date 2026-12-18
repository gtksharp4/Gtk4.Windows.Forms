using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using System.Windows.Forms;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// .resx files store <see cref="Padding" /> as text ("3, 3, 3, 3"). Expected values were produced by the real
/// WinForms PaddingConverter (net10.0-windows).
/// </summary>
public class PaddingConverterFunctionalTests
{
    /// <summary>A culture whose list separator is ";" (as in it-IT), independent of the ICU data of the machine.</summary>
    private static readonly CultureInfo SemicolonCulture = CreateSemicolonCulture();

    private static CultureInfo CreateSemicolonCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.TextInfo.ListSeparator = ";";
        return culture;
    }

    private static TypeConverter Converter() => TypeDescriptor.GetConverter(typeof(Padding));

    [Fact]
    public void Padding_IsAttributedWithPaddingConverter()
    {
        Assert.IsType<PaddingConverter>(Converter());
    }

    [Fact]
    public void ConvertFrom_ParsesTheResxForm()
    {
        var padding = Assert.IsType<Padding>(Converter().ConvertFrom(null, CultureInfo.InvariantCulture, "1, 2, 3, 4"));

        Assert.Equal(new Padding(1, 2, 3, 4), padding);
    }

    [Fact]
    public void ConvertFrom_ToleratesWhitespaceAroundTokens()
    {
        var padding = Assert.IsType<Padding>(Converter().ConvertFrom(null, CultureInfo.InvariantCulture, " 1 ,2,3 ,4 "));

        Assert.Equal(new Padding(1, 2, 3, 4), padding);
    }

    [Fact]
    public void ConvertFrom_UsesTheCultureListSeparator()
    {
        var padding = Assert.IsType<Padding>(Converter().ConvertFrom(null, SemicolonCulture, "1; 2; 3; 4"));

        Assert.Equal(new Padding(1, 2, 3, 4), padding);
        Assert.Throws<ArgumentException>(() => Converter().ConvertFrom(null, SemicolonCulture, "1, 2, 3, 4"));
        Assert.Throws<ArgumentException>(() => Converter().ConvertFrom(null, CultureInfo.InvariantCulture, "1; 2; 3; 4"));
    }

    [Fact]
    public void ConvertFrom_BlankText_ReturnsNull()
    {
        Assert.Null(Converter().ConvertFrom(null, CultureInfo.InvariantCulture, "  "));
    }

    [Theory]
    [InlineData("5")]
    [InlineData("1,2")]
    [InlineData("1, x, 3, 4")]
    public void ConvertFrom_MalformedText_Throws(string text)
    {
        Assert.Throws<ArgumentException>(() => Converter().ConvertFrom(null, CultureInfo.InvariantCulture, text));
    }

    [Fact]
    public void ConvertTo_String_FormatsAllFourEdges()
    {
        Assert.Equal("1, 2, 3, 4", Converter().ConvertTo(null, CultureInfo.InvariantCulture, new Padding(1, 2, 3, 4), typeof(string)));
        Assert.Equal("5, 5, 5, 5", Converter().ConvertTo(null, CultureInfo.InvariantCulture, new Padding(5), typeof(string)));
        Assert.Equal("1; 2; 3; 4", Converter().ConvertTo(null, SemicolonCulture, new Padding(1, 2, 3, 4), typeof(string)));
    }

    [Fact]
    public void ConvertTo_InstanceDescriptor_UsesTheAllConstructorWhenUniform()
    {
        var uniform = Assert.IsType<InstanceDescriptor>(Converter().ConvertTo(null, CultureInfo.InvariantCulture, new Padding(5), typeof(InstanceDescriptor)));
        var mixed = Assert.IsType<InstanceDescriptor>(Converter().ConvertTo(null, CultureInfo.InvariantCulture, new Padding(1, 2, 3, 4), typeof(InstanceDescriptor)));

        Assert.Equal(new object[] { 5 }, uniform.Arguments.Cast<object>());
        Assert.Equal(new object[] { 1, 2, 3, 4 }, mixed.Arguments.Cast<object>());
        Assert.Equal(new Padding(1, 2, 3, 4), mixed.Invoke());
    }

    [Fact]
    public void Capabilities_MatchWinForms()
    {
        var converter = Converter();

        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.False(converter.CanConvertFrom(typeof(int)));
        Assert.True(converter.CanConvertTo(typeof(InstanceDescriptor)));
        Assert.True(converter.CanConvertTo(typeof(string)));
        Assert.False(converter.CanConvertTo(typeof(int)));
        Assert.True(converter.GetCreateInstanceSupported());
        Assert.True(converter.GetPropertiesSupported());
    }

    [Fact]
    public void GetProperties_ListsAllThenTheFourEdges()
    {
        var names = Converter().GetProperties(new Padding(1, 2, 3, 4)).Cast<PropertyDescriptor>().Select(p => p.Name);

        Assert.Equal(new[] { "All", "Left", "Top", "Right", "Bottom" }, names);
    }

    [Fact]
    public void CreateInstance_WithoutContext_UsesTheEdges()
    {
        var values = new Hashtable { { "All", 9 }, { "Left", 1 }, { "Top", 2 }, { "Right", 3 }, { "Bottom", 4 } };

        Assert.Equal(new Padding(1, 2, 3, 4), Converter().CreateInstance(null, values));
    }
}
