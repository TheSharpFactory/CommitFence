using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// A rule as the library judges it: with no paths, and with the names of the properties its conditions ask about.
/// </summary>
internal sealed class JudgedRule
{
    public JudgedRule(RuleDefinition rule)
    {
        Rule = rule.WithoutPaths();
        PropertyNames = NamesIn(rule);
    }

    /// <summary>The rule with no paths: the caller judges those.</summary>
    public RuleDefinition Rule { get; }

    /// <summary>The name of each property that a condition of the rule asks about.</summary>
    public IReadOnlyList<string> PropertyNames { get; }

    private static List<string> NamesIn(RuleDefinition rule)
    {
        var names = new List<string>();

        foreach(var condition in rule.Where)
        {
            names.Add(condition.PropertyName);
        }

        foreach(var condition in rule.Require)
        {
            names.Add(condition.PropertyName);
        }

        return names;
    }
}