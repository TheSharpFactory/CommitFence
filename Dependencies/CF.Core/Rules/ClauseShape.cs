using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>
/// Tells which conditions on one property the settings format can hold in one clause: one condition, or "is at least"
/// together with "is at most" as a range. Anything else would lose a condition when written.
/// </summary>
public static class ClauseShape
{
    /// <summary>
    /// The sentence that refuses the clause, or nothing when the settings format can hold it. The other clause is the one
    /// a condition can be moved to.
    /// </summary>
    /// <param name="clause">The conditions in the clause.</param>
    /// <param name="otherClause">The name of the other clause.</param>
    /// <returns>The refusal message, or null when the clause can be written.</returns>
    public static string Refusal(IEnumerable<ConditionDraft> clause, string otherClause)
    {
        foreach(var group in GroupByProperty(clause))
        {
            if(!CanBeWritten(group.Comparisons))
                return $"A clause can hold one condition per property, or \"is at least\" with \"is at most\" as a range. Join the other conditions on {group.PropertyName} into one, or move one to {otherClause}.";
        }

        return null;
    }

    private static List<PropertyComparisons> GroupByProperty(IEnumerable<ConditionDraft> clause)
    {
        var ordered = new List<PropertyComparisons>();

        foreach(var condition in clause)
        {
            var group = FindGroup(ordered, condition.PropertyName);

            if(group == null)
            {
                group = new PropertyComparisons(condition.PropertyName);
                ordered.Add(group);
            }

            group.Comparisons.Add(condition.Comparison);
        }

        return ordered;
    }

    private static PropertyComparisons FindGroup(List<PropertyComparisons> groups, string propertyName)
    {
        foreach(var group in groups)
        {
            if(string.CompareOrdinal(group.PropertyName, propertyName) == 0)
                return group;
        }

        return null;
    }

    private static bool CanBeWritten(List<Comparison> comparisons)
    {
        if(comparisons.Count <= 1)
            return true;

        return comparisons.Count == 2 && comparisons.Contains(Comparison.AtLeast) && comparisons.Contains(Comparison.AtMost);
    }
}