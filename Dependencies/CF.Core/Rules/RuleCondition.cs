using System.Collections.Generic;
using System.Linq;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>
/// One comparison of a catalogued property with the values a rule expects.
/// </summary>
public sealed class RuleCondition
{
    /// <summary>
    /// Creates a condition.
    /// </summary>
    /// <param name="propertyName">The catalogued name of the property.</param>
    /// <param name="comparison">The comparison to apply.</param>
    /// <param name="expectedValues">The values the rule expects.</param>
    /// <param name="isList">Whether to write the values as a list.</param>
    public RuleCondition(string propertyName, Comparison comparison, IReadOnlyList<PropertyValue> expectedValues, bool isList = false)
    {
        PropertyName = propertyName;
        Comparison = comparison;
        ExpectedValues = expectedValues;
        IsList = isList || comparison == Comparison.IsOneOf || expectedValues.Count > 1;
    }

    /// <summary>
    /// The property that is compared.
    /// </summary>
    public string PropertyName { get; }

    /// <summary>
    /// How it is compared.
    /// </summary>
    public Comparison Comparison { get; }

    /// <summary>
    /// The value, or the values, it is compared with.
    /// </summary>
    public IReadOnlyList<PropertyValue> ExpectedValues { get; }

    /// <summary>Whether the expected values are written as a list, even when there is only one.</summary>
    public bool IsList { get; }

    /// <summary>
    /// Whether the value of a property satisfies the condition.
    /// </summary>
    /// <param name="actual">The artifact's value for the property.</param>
    /// <returns>True if the value satisfies the comparison.</returns>
    public bool IsMetBy(PropertyValue actual)
    {
        switch(Comparison)
        {
            case Comparison.Is:
            case Comparison.IsOneOf:
                return ExpectedValues.Contains(actual);
            case Comparison.IsNot:
                return !ExpectedValues.Contains(actual);
            case Comparison.AtMost:
                return actual.Type == PropertyValueType.Number && actual.Number <= ExpectedValues[0].Number;
            case Comparison.AtLeast:
                return actual.Type == PropertyValueType.Number && actual.Number >= ExpectedValues[0].Number;
            case Comparison.Matches:
                return actual.Type == PropertyValueType.Text && RuleWildcard.Matches(actual.Text, ExpectedValues[0].Text);
            default:
                return false;
        }
    }
}