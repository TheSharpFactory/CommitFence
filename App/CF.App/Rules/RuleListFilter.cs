using System;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.App.Rules;

/// <summary>
/// Which of the team's rules the list shows: those that pass the filter chosen and match the search, and what the group says
/// when none does.
/// </summary>
internal static class RuleListFilter
{
    public static bool Passes(RuleFilter filter, RuleDefinition rule)
    {
        switch(filter)
        {
            case RuleFilter.All:
                return true;
            case RuleFilter.Blocks:
                return rule.Enabled && rule.Severity == Severity.Block;
            case RuleFilter.Warns:
                return rule.Enabled && rule.Severity == Severity.Warn;
            case RuleFilter.Off:
                return !rule.Enabled;
            default:
                throw new ArgumentOutOfRangeException(nameof(filter), filter, null);
        }
    }

    /// <summary>Whether the rule's id or title holds the search text; every rule does while the search is empty.</summary>
    public static bool MatchesSearch(RuleDefinition rule, string searchText)
    {
        var text = searchText.Trim();

        if(text.Length == 0)
            return true;

        return rule.Id.Contains(text, StringComparison.OrdinalIgnoreCase) || rule.Title.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>What the group of the team's rules says when the filter leaves none of them.</summary>
    public static string EmptyGroupText(RuleFilter filter)
    {
        switch(filter)
        {
            case RuleFilter.All:
                return "No custom rules yet.";
            case RuleFilter.Blocks:
                return "No custom rule blocks.";
            case RuleFilter.Warns:
                return "No custom rule warns.";
            case RuleFilter.Off:
                return "No custom rule is off.";
            default:
                throw new ArgumentOutOfRangeException(nameof(filter));
        }
    }
}