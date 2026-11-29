using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>The comparisons available for each kind of property.</summary>
public static class RuleComparisons
{
    private static string NotKey { get; } = "not";
    private static string AtMostKey { get; } = "atMost";
    private static string AtLeastKey { get; } = "atLeast";
    private static string MatchesKey { get; } = "matches";

    private static readonly IReadOnlyList<Comparison> _number = Array.AsReadOnly(new Comparison[] { Comparison.Is, Comparison.IsOneOf, Comparison.IsNot, Comparison.AtMost, Comparison.AtLeast });
    private static readonly IReadOnlyList<Comparison> _text = Array.AsReadOnly(new Comparison[] { Comparison.Is, Comparison.IsOneOf, Comparison.IsNot, Comparison.Matches });
    private static readonly IReadOnlyList<Comparison> _boolean = Array.AsReadOnly(new Comparison[] { Comparison.Is });

    /// <summary>The comparisons offered when writing a condition on a property of this type.</summary>
    /// <param name="type">The property value type.</param>
    /// <returns>The available comparisons in the order shown to the user.</returns>
    public static IReadOnlyList<Comparison> For(PropertyValueType type)
    {
        switch(type)
        {
            case PropertyValueType.Number:
                return _number;
            case PropertyValueType.Text:
                return _text;
            case PropertyValueType.Boolean:
                return _boolean;
            default:
                throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    internal static string ObjectKey(Comparison comparison)
    {
        switch(comparison)
        {
            case Comparison.IsNot:
                return NotKey;
            case Comparison.AtMost:
                return AtMostKey;
            case Comparison.AtLeast:
                return AtLeastKey;
            case Comparison.Matches:
                return MatchesKey;
            default:
                return null;
        }
    }

    internal static Comparison? FromObjectKey(string key)
    {
        if(string.CompareOrdinal(key, NotKey) == 0)
            return Comparison.IsNot;

        if(string.CompareOrdinal(key, AtMostKey) == 0)
            return Comparison.AtMost;

        if(string.CompareOrdinal(key, AtLeastKey) == 0)
            return Comparison.AtLeast;

        if(string.CompareOrdinal(key, MatchesKey) == 0)
            return Comparison.Matches;

        return null;
    }
}