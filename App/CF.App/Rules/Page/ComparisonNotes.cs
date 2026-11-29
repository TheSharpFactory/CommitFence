using CF.Core.Code;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// The few words under each comparison in its picker: what it asks of the value, for a property of its kind.
/// </summary>
internal static class ComparisonNotes
{
    /// <summary>
    /// The note of a comparison for a property. A list of values the property allows has notes of its own.
    /// </summary>
    public static string For(Comparison comparison, PropertyDescriptor property, bool manyValues)
    {
        if(property != null && property.ValueType == PropertyValueType.Boolean)
            return string.Empty;

        if(property != null && property.AllowedValues.Count > 0)
            return ForList(comparison);

        if(property != null && property.ValueType == PropertyValueType.Number)
            return ForNumber(comparison, manyValues);

        return ForText(comparison, manyValues);
    }

    private static string ForNumber(Comparison comparison, bool manyValues)
    {
        switch(comparison)
        {
            case Comparison.Is:
                return "exactly one number";
            case Comparison.IsOneOf:
                return "any of a list";
            case Comparison.IsNot:
                return AnythingBut(manyValues);
            case Comparison.AtMost:
                return "this or less";
            case Comparison.AtLeast:
                return "this or more";
            default:
                return string.Empty;
        }
    }

    private static string ForText(Comparison comparison, bool manyValues)
    {
        switch(comparison)
        {
            case Comparison.Is:
                return "exactly this text";
            case Comparison.IsOneOf:
                return "any of a list";
            case Comparison.IsNot:
                return AnythingBut(manyValues);
            case Comparison.Matches:
                return "a pattern";
            default:
                return string.Empty;
        }
    }

    private static string ForList(Comparison comparison)
    {
        switch(comparison)
        {
            case Comparison.Is:
                return "exactly one";
            case Comparison.IsOneOf:
                return "any of these";
            case Comparison.IsNot:
                return "none of these";
            case Comparison.Matches:
                return "a pattern";
            default:
                return string.Empty;
        }
    }

    private static string AnythingBut(bool manyValues)
    {
        if(manyValues)
            return "anything but these";

        return "anything but this";
    }
}