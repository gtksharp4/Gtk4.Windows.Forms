using System.ComponentModel;
using System.Globalization;
using System.Runtime.Serialization;

namespace System.Windows.Forms;

/// <summary>
/// Collects the characteristics associated with table layouts.
/// </summary>
[Serializable]
[TypeConverter(typeof(TableLayoutSettingsTypeConverter))]
public sealed class TableLayoutSettings : ISerializable
{
    /// <summary>
    /// Populates a
    /// <see cref="T:System.Runtime.Serialization.SerializationInfo">
    /// </see> with the data needed to serialize the target object.
    /// </summary>
    /// <param name="info">
    /// The
    /// <see cref="T:System.Runtime.Serialization.SerializationInfo">
    /// </see> to populate with data.
    /// </param>
    /// <param name="context">
    /// The destination (see
    /// <see cref="T:System.Runtime.Serialization.StreamingContext">
    /// </see>) for this serialization.
    /// </param>
    public void GetObjectData(SerializationInfo info, StreamingContext context)
    {

    }
}

/// <summary>
/// Reads a <see cref="TableLayoutSettings" /> from the text a designer resource stores for a table layout panel. The layer
/// keeps the layout in the panel's own members, so the text is accepted and an empty settings object is returned; without a
/// converter, reading any <c>.resx</c> that holds such an entry fails for every control of the form.
/// </summary>
public class TableLayoutSettingsTypeConverter : TypeConverter
{
    /// <inheritdoc />
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc />
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
        => value is string ? new TableLayoutSettings() : base.ConvertFrom(context, culture, value);
}
