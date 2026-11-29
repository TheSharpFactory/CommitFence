using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>
/// A rule said in words, as the command line says it: the conditions one by one, and the whole rule as one sentence.
/// </summary>
public static class RuleSentence
{
    /// <summary>
    /// One condition: the property, then "is" or "is one of", then the values.
    /// </summary>
    /// <param name="condition">The condition to describe.</param>
    /// <returns>The condition's property, comparison and values as words.</returns>
    public static string Condition(RuleCondition condition)
    {
        var values = string.Join(", ", condition.ExpectedValues);

        return $"{condition.PropertyName} {ComparisonWords(condition.Comparison, condition.IsList)} {values}";
    }

    /// <summary>
    /// The whole rule in the words a person reads, as the app shows it: For if statement, where statements in body is 1, require
    /// braces is false. A rule that forbids says that no such artifact may exist.
    /// </summary>
    /// <param name="rule">The rule to describe.</param>
    /// <returns>The full rule as one sentence.</returns>
    public static string Of(RuleDefinition rule)
    {
        var parts = new List<string> { "For " + RuleWords.Of(rule.ArtifactType) };

        if(rule.Where.Count > 0)
            parts.Add("where " + JoinConditions(rule.Where));

        if(rule.Forbid)
        {
            parts.Add("no such artifact may exist");
        }
        else if(rule.Require.Count > 0)
        {
            parts.Add("require " + JoinConditions(rule.Require));
        }

        return string.Join(", ", parts) + ".";
    }

    /// <summary>The words for a comparison in a rule sentence.</summary>
    /// <param name="comparison">The type of comparison to describe.</param>
    /// <param name="isList">Whether the comparison was written with a list of values.</param>
    /// <returns>The words that describe the comparison.</returns>
    public static string ComparisonWords(Comparison comparison, bool isList = false)
    {
        switch(comparison)
        {
            case Comparison.IsOneOf:
                return "is one of";
            case Comparison.IsNot:
                return isList ? "is none of" : "is not";
            case Comparison.AtMost:
                return "is at most";
            case Comparison.AtLeast:
                return "is at least";
            case Comparison.Matches:
                return "matches";
            default:
                return "is";
        }
    }

    private static string JoinConditions(IReadOnlyList<RuleCondition> conditions)
    {
        var descriptions = new List<string>();

        foreach(var condition in conditions)
        {
            descriptions.Add(Spoken(condition));
        }

        return string.Join(" and ", descriptions);
    }

    private static string Spoken(RuleCondition condition)
    {
        var values = string.Join(", ", condition.ExpectedValues);
        var comparison = ComparisonWords(condition.Comparison, condition.IsList);

        return $"{RuleWords.Of(condition.PropertyName)} {comparison} {values}";
    }
}