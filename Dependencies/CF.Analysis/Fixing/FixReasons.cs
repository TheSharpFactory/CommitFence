using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// The sentences that say why a place has no fix, built from the words of the rule and of the catalog.
/// </summary>
internal static class FixReasons
{
    /// <summary>The most values a reason names one by one; with more, the reason says only that none meets the rule.</summary>
    private static int MostValuesNamed { get; } = 3;

    public static string CannotChange(string property)
    {
        return $"`{property}` cannot be changed automatically";
    }

    public static string NoValueNamed(string property)
    {
        return $"the rule does not name a value for `{property}`";
    }

    public static string NoPlainForm(string kind)
    {
        return $"`{kind}` has no plain form";
    }

    public static string ForbidsEvery(string artifactType)
    {
        return $"the rule forbids every {artifactType}: there is nothing a fix can change";
    }

    public static string MoreThanOneWay(IReadOnlyList<string> words)
    {
        var quoted = new List<string>();

        foreach(var word in words)
        {
            quoted.Add($"`{word}`");
        }

        return $"this can be changed in more than one way ({string.Join(", ", quoted)}) and the rule does not say which";
    }

    public static string CanBecome(string property, IReadOnlyList<ReachableValue> values)
    {
        return $"`{property}` can become {Either(values)}, and the rule does not say which";
    }

    public static string CanOnlyBecome(string property, IReadOnlyList<ReachableValue> values, RuleCondition condition)
    {
        if(values.Count > MostValuesNamed)
            return $"no value a fix can give `{property}` here meets the rule; the rule asks: {RuleSentence.Condition(condition)}";

        return $"`{property}` can only become {Either(values)}; the rule asks: {RuleSentence.Condition(condition)}";
    }

    private static string Either(IReadOnlyList<ReachableValue> values)
    {
        var quoted = new List<string>();

        foreach(var reachable in values)
        {
            quoted.Add(Quoted(reachable.Value));
        }

        if(quoted.Count == 1)
            return quoted[0];

        var last = quoted[quoted.Count - 1];

        quoted.RemoveAt(quoted.Count - 1);

        return string.Join(", ", quoted) + " or " + last;
    }

    private static string Quoted(PropertyValue value)
    {
        if(value.Type == PropertyValueType.Text)
            return $"`{value.Text}`";

        return value.ToString();
    }
}