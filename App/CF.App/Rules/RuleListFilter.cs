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
        return filter switch
        {
            RuleFilter.All => true,
            RuleFilter.Blocks => rule.Enabled && rule.Severity == Severity.Block,
            RuleFilter.Warns => rule.Enabled && rule.Severity == Severity.Warn,
            RuleFilter.Off => !rule.Enabled,
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null)
        };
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
        return filter switch
        {
            RuleFilter.All => "No custom rules yet.",
            RuleFilter.Blocks => "No custom rule blocks.",
            RuleFilter.Warns => "No custom rule warns.",
            RuleFilter.Off => "No custom rule is off.",
            _ => throw new ArgumentOutOfRangeException(nameof(filter))
        };
    }
}