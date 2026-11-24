namespace CF.Core.Rules;

/// <summary>
/// A rule said in words, as the command line says it: the conditions one by one, and the whole rule as one sentence.
/// </summary>
public static class RuleSentence
{
    /// <summary>
    /// One condition: the property, then "is" or "is one of", then the values.
    /// </summary>
    public static string Condition(RuleCondition condition)
    {
        var values = string.Join(", ", condition.ExpectedValues);
        if(condition.Comparison == Comparison.IsOneOf)
            return $"{condition.PropertyName} is one of {values}";

        return $"{condition.PropertyName} is {values}";
    }

    /// <summary>
    /// The whole rule: what it is for, where it applies, and what it requires or forbids. For example: For method, where
    /// access is public, require documentationPresent is True.
    /// </summary>
    public static string Of(RuleDefinition rule)
    {
        var parts = new List<string> { "For " + rule.ArtifactType };
        if(rule.Where.Count > 0)
            parts.Add("where " + string.Join(" and ", rule.Where.Select(Condition)));

        if(rule.Forbid)
            parts.Add("no such artifact may exist");
        else if(rule.Require.Count > 0)
            parts.Add("require " + string.Join(" and ", rule.Require.Select(Condition)));

        return string.Join(", ", parts) + ".";
    }
}