using System;
using System.Globalization;

namespace CF.Core.Code;

/// <summary>
/// The value of a property: text, a whole number or a boolean. Two values are equal when their type and content are.
/// </summary>
public sealed class PropertyValue : IEquatable<PropertyValue>
{
    private static readonly PropertyValue _true = new PropertyValue(PropertyValueType.Boolean, string.Empty, 0, true);
    private static readonly PropertyValue _false = new PropertyValue(PropertyValueType.Boolean, string.Empty, 0, false);

    private PropertyValue(PropertyValueType type, string text, long number, bool flag)
    {
        Type = type;
        Text = text;
        Number = number;
        Flag = flag;
    }

    /// <summary>
    /// The kind of value this is.
    /// </summary>
    public PropertyValueType Type { get; }

    /// <summary>
    /// The text, when the type is text; empty otherwise.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// The number, when the type is number; zero otherwise.
    /// </summary>
    public long Number { get; }

    /// <summary>
    /// The boolean, when the type is boolean; false otherwise.
    /// </summary>
    public bool Flag { get; }

    /// <summary>
    /// A text value.
    /// </summary>
    /// <param name="text">The string value to wrap.</param>
    /// <returns>A text <see cref="PropertyValue"/> holding <paramref name="text"/>.</returns>
    public static PropertyValue FromText(string text)
    {
        return new PropertyValue(PropertyValueType.Text, text, 0, false);
    }

    /// <summary>
    /// A whole-number value.
    /// </summary>
    /// <param name="number">The integer value to wrap.</param>
    /// <returns>A numeric <see cref="PropertyValue"/> holding <paramref name="number"/>.</returns>
    public static PropertyValue FromNumber(long number)
    {
        return new PropertyValue(PropertyValueType.Number, string.Empty, number, false);
    }

    /// <summary>
    /// A boolean value.
    /// </summary>
    /// <param name="flag">The boolean value to wrap.</param>
    /// <returns>A boolean <see cref="PropertyValue"/> holding <paramref name="flag"/>.</returns>
    public static PropertyValue FromBoolean(bool flag)
    {
        return flag ? _true : _false;
    }

    /// <inheritdoc />
    public bool Equals(PropertyValue other)
    {
        if(other == null)
            return false;

        return Type == other.Type && string.CompareOrdinal(Text, other.Text) == 0 && Number == other.Number && Flag == other.Flag;
    }

    /// <inheritdoc />
    public override bool Equals(object obj)
    {
        return Equals(obj as PropertyValue);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(Type, Text, Number, Flag);
    }

    /// <summary>
    /// Formats the value as a person would write it: the text itself, the number, or true or false.
    /// </summary>
    /// <returns>The formatted property value.</returns>
    public override string ToString()
    {
        if(Type == PropertyValueType.Text)
            return Text;

        if(Type == PropertyValueType.Number)
            return Number.ToString(CultureInfo.InvariantCulture);

        return Flag ? "true" : "false";
    }
}