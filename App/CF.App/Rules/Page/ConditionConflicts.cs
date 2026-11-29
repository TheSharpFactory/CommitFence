using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// Finds conditions of one clause that no code can satisfy together: on one property, an interval that is empty, a value that is
/// required and excluded, two different values that must each be the one. Only what can be told from the words of the conditions
/// is judged; a condition that is not complete is left out.
/// </summary>
internal static class ConditionConflicts
{
    /// <summary>
    /// The groups of conditions, one group for each property, whose conditions can never all hold.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<ConditionViewModel>> Find(IEnumerable<ConditionViewModel> clause)
    {
        var conflicting = new List<IReadOnlyList<ConditionViewModel>>();

        foreach(var group in GroupsByProperty(clause))
        {
            if(MayConflict(group) && !CanHold(group))
                conflicting.Add(group);
        }

        return conflicting;
    }

    /// <summary>
    /// The complete, valid conditions of a clause, one group for each property, in the order the properties first appear.
    /// </summary>
    private static List<List<ConditionViewModel>> GroupsByProperty(IEnumerable<ConditionViewModel> clause)
    {
        var groups = new List<List<ConditionViewModel>>();
        var byProperty = new Dictionary<string, List<ConditionViewModel>>(StringComparer.Ordinal);

        foreach(var condition in clause)
        {
            if(!condition.IsComplete || condition.IsInvalid || condition.PropertyName == null)
                continue;

            if(!byProperty.TryGetValue(condition.PropertyName, out var group))
            {
                group = new List<ConditionViewModel>();
                byProperty[condition.PropertyName] = group;
                groups.Add(group);
            }

            group.Add(condition);
        }

        return groups;
    }

    /// <summary>
    /// Whether any of the conditions is a range.
    /// </summary>
    /// <param name="conditions">The conditions to look at.</param>
    /// <returns>True when at least one condition is a range.</returns>
    public static bool HasRange(IEnumerable<ConditionViewModel> conditions)
    {
        foreach(var condition in conditions)
        {
            if(condition.IsRange)
                return true;
        }

        return false;
    }

    private static bool MayConflict(List<ConditionViewModel> group)
    {
        return group.Count > 1 || HasRange(group);
    }

    private static bool CanHold(IReadOnlyList<ConditionViewModel> conditions)
    {
        var allowed = (HashSet<string>)null;
        var excluded = new HashSet<string>(StringComparer.Ordinal);
        var low = long.MinValue;
        var high = long.MaxValue;

        foreach(var condition in conditions)
        {
            if(condition.IsRange)
            {
                if(TryNumber(condition.Values, 0, out var lower) && TryNumber(condition.Values, 1, out var upper))
                {
                    low = Math.Max(low, lower);
                    high = Math.Min(high, upper);
                }

                continue;
            }

            switch(condition.Comparison)
            {
                case Comparison.Is:
                case Comparison.IsOneOf:
                    allowed = Narrowed(allowed, condition.Values);
                    break;
                case Comparison.IsNot:
                    excluded.UnionWith(condition.Values);
                    break;
                case Comparison.AtMost when TryNumber(condition.Values, 0, out var most):
                    high = Math.Min(high, most);
                    break;
                case Comparison.AtLeast when TryNumber(condition.Values, 0, out var least):
                    low = Math.Max(low, least);
                    break;
            }
        }

        if(allowed != null)
            return HasAllowedValueWithin(allowed, excluded, low, high);

        return low <= high && IntegersLeft(low, high, excluded);
    }

    private static HashSet<string> Narrowed(HashSet<string> allowed, IReadOnlyList<string> values)
    {
        if(allowed == null)
            return new HashSet<string>(values, StringComparer.Ordinal);

        var narrowed = new HashSet<string>(StringComparer.Ordinal);

        foreach(var value in values)
        {
            if(allowed.Contains(value))
                narrowed.Add(value);
        }

        return narrowed;
    }

    private static bool HasAllowedValueWithin(HashSet<string> allowed, HashSet<string> excluded, long low, long high)
    {
        foreach(var value in allowed)
        {
            if(!excluded.Contains(value) && Within(value, low, high))
                return true;
        }

        return false;
    }

    private static bool Within(string value, long low, long high)
    {
        return !long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || (number >= low && number <= high);
    }

    private static bool IntegersLeft(long low, long high, HashSet<string> excluded)
    {
        if(low == long.MinValue || high == long.MaxValue)
            return true;

        return high - low + 1 > CountWithin(excluded, low, high);
    }

    private static int CountWithin(HashSet<string> excluded, long low, long high)
    {
        var inside = 0;

        foreach(var value in excluded)
        {
            if(long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number >= low && number <= high)
                inside++;
        }

        return inside;
    }

    private static bool TryNumber(IReadOnlyList<string> values, int index, out long number)
    {
        number = 0;
        return values.Count > index && long.TryParse(values[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
    }
}