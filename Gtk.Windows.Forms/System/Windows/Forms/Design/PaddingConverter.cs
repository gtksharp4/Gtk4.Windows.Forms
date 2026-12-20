// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using System.Reflection;

namespace System.Windows.Forms;

/// <summary>Provides a type converter for Padding values. Parses and formats the "left, top, right, bottom" form
/// (using the culture's list separator), as the WinForms converter does.</summary>
public class PaddingConverter : System.ComponentModel.TypeConverter
{
    private const string Format = "left, top, right, bottom";

    /// <summary>Initializes a new instance of the <see cref="T:System.Windows.Forms.PaddingConverter" /> class.</summary>
    public PaddingConverter()
    {
    }

    /// <inheritdoc />
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc />
    public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType)
        => destinationType == typeof(InstanceDescriptor) || base.CanConvertTo(context, destinationType);

    /// <inheritdoc />
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        if (value is not string text)
        {
            return base.ConvertFrom(context, culture, value);
        }

        text = text.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        culture ??= CultureInfo.CurrentCulture;
        var separator = culture.TextInfo.ListSeparator[0];
        var tokens = text.Split(separator);
        var values = new int[tokens.Length];
        var intConverter = TypeDescriptor.GetConverter(typeof(int));
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = (int)intConverter.ConvertFromString(context, culture, tokens[i])!;
        }

        if (values.Length == 4)
        {
            return new Padding(values[0], values[1], values[2], values[3]);
        }

        throw new ArgumentException($"Parse of Text(\"{text}\") expected text in the format \"{Format}\" did not succeed.", nameof(value));
    }

    /// <inheritdoc />
    public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
    {
        if (destinationType == null)
        {
            throw new ArgumentNullException(nameof(destinationType));
        }

        if (value is Padding padding)
        {
            if (destinationType == typeof(string))
            {
                culture ??= CultureInfo.CurrentCulture;
                var separator = culture.TextInfo.ListSeparator + " ";
                var intConverter = TypeDescriptor.GetConverter(typeof(int));
                return string.Join(separator, new[]
                {
                    intConverter.ConvertToString(context, culture, padding.Left),
                    intConverter.ConvertToString(context, culture, padding.Top),
                    intConverter.ConvertToString(context, culture, padding.Right),
                    intConverter.ConvertToString(context, culture, padding.Bottom),
                });
            }

            if (destinationType == typeof(InstanceDescriptor))
            {
                if (padding.All != -1)
                {
                    return new InstanceDescriptor(typeof(Padding).GetConstructor(new[] { typeof(int) }), new object[] { padding.All });
                }

                return new InstanceDescriptor(
                    typeof(Padding).GetConstructor(new[] { typeof(int), typeof(int), typeof(int), typeof(int) }),
                    new object[] { padding.Left, padding.Top, padding.Right, padding.Bottom });
            }
        }

        return base.ConvertTo(context, culture, value, destinationType);
    }

    /// <inheritdoc />
    public override object CreateInstance(ITypeDescriptorContext? context, IDictionary propertyValues)
    {
        if (propertyValues == null)
        {
            throw new ArgumentNullException(nameof(propertyValues));
        }

        var original = context?.PropertyDescriptor?.GetValue(context.Instance);
        var all = (int)propertyValues["All"]!;
        if (original is Padding originalPadding && originalPadding.All != all)
        {
            return new Padding(all);
        }

        return new Padding((int)propertyValues["Left"]!, (int)propertyValues["Top"]!, (int)propertyValues["Right"]!, (int)propertyValues["Bottom"]!);
    }

    /// <inheritdoc />
    public override bool GetCreateInstanceSupported(ITypeDescriptorContext? context) => true;

    /// <inheritdoc />
    public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext? context, object value, Attribute[]? attributes)
        => TypeDescriptor.GetProperties(typeof(Padding), attributes).Sort(new[] { "All", "Left", "Top", "Right", "Bottom" });

    /// <inheritdoc />
    public override bool GetPropertiesSupported(ITypeDescriptorContext? context) => true;
}
