using System.Collections.Generic;
using System.Linq;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// Reads the conditions of a clause the way the settings file holds them: a range is one object with "atLeast" and "atMost", so the
/// page draws it as one token, and the two conditions the rule keeps come back out of it when the page is written.
/// </summary>
internal static class ConditionRanges
{
    /// <summary>
    /// The conditions of a clause as the page holds them: the two bounds of a property are one range, standing where the first of
    /// them stood.
    /// </summary>
    public static IReadOnlyList<ConditionShape> Merge(IReadOnlyList<RuleCondition> conditions)
    {
        var shapes = new List<ConditionShape>();
        var used = new HashSet<RuleCondition>();

        foreach(var condition in conditions)
        {
            if(used.Contains(condition))
                continue;

            var other = Partner(conditions, condition, used);

            if(other == null)
            {
                shapes.Add(new ConditionShape
                {
                    PropertyName = condition.PropertyName,
                    Comparison = condition.Comparison,
                    IsList = condition.IsList,
                    Values = Values(condition),
                    IsRange = false
                });
                continue;
            }

            used.Add(other);
            var lower = condition.Comparison == Comparison.AtLeast ? condition : other;
            var upper = condition.Comparison == Comparison.AtLeast ? other : condition;

            shapes.Add(new ConditionShape
            {
                PropertyName = condition.PropertyName,
                Comparison = Comparison.AtLeast,
                IsList = false,
                Values = BothBounds(lower, upper),
                IsRange = true
            });
        }

        return shapes;
    }

    /// <summary>
    /// The conditions a page condition stands for: one, or the two bounds of a range.
    /// </summary>
    public static IEnumerable<ConditionDraft> Drafts(ConditionDraftsRequest request)
    {
        if(!request.IsRange)
        {
            yield return new ConditionDraft(request.PropertyName, request.Values, request.Comparison, request.IsList);
            yield break;
        }

        yield return new ConditionDraft(request.PropertyName, new string[] { request.Values[0] }, Comparison.AtLeast);
        yield return new ConditionDraft(request.PropertyName, new string[] { request.Values[1] }, Comparison.AtMost);
    }

    private static RuleCondition Partner(IReadOnlyList<RuleCondition> conditions, RuleCondition condition, HashSet<RuleCondition> used)
    {
        if(condition.Comparison is not (Comparison.AtLeast or Comparison.AtMost))
            return null;

        var wanted = condition.Comparison == Comparison.AtLeast ? Comparison.AtMost : Comparison.AtLeast;

        return conditions.FirstOrDefault(other => other != condition && !used.Contains(other) && other.PropertyName == condition.PropertyName && other.Comparison == wanted);
    }

    /// <summary>
    /// The values of a range: the lower bound's, then the upper bound's.
    /// </summary>
    private static List<string> BothBounds(RuleCondition lower, RuleCondition upper)
    {
        var values = new List<string>();

        values.AddRange(Values(lower));
        values.AddRange(Values(upper));

        return values;
    }

    private static List<string> Values(RuleCondition condition)
    {
        return condition.ExpectedValues.Select(value => value.ToString()).ToList();
    }
}