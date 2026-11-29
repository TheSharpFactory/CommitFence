using System;
using CF.App.Rules;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The rows of the list of the Rules screen, found by the id of their rule: a team rule or a rule of .editorconfig.
/// </summary>
internal static class RuleListRows
{
    /// <summary>
    /// Finds the row of a team rule.
    /// </summary>
    /// <param name="rules">The Rules screen.</param>
    /// <param name="id">The id of the rule.</param>
    /// <returns>The row of the team rule with that id; the list holds each rule once.</returns>
    public static TeamRuleRowViewModel TeamRowWithId(RulesViewModel rules, string id)
    {
        foreach(var item in rules.Items)
        {
            if(item is TeamRuleRowViewModel row && string.CompareOrdinal(row.Id, id) == 0)
                return row;
        }

        throw new InvalidOperationException("The list has no team rule " + id + ".");
    }

    /// <summary>
    /// Finds the row of a rule of .editorconfig.
    /// </summary>
    /// <param name="rules">The Rules screen.</param>
    /// <param name="id">The id of the rule.</param>
    /// <returns>The row of the rule of .editorconfig with that id; the list holds each rule once.</returns>
    public static FileRuleRowViewModel FileRowWithId(RulesViewModel rules, string id)
    {
        foreach(var item in rules.Items)
        {
            if(item is FileRuleRowViewModel row && string.CompareOrdinal(row.Id, id) == 0)
                return row;
        }

        throw new InvalidOperationException("The list has no rule of .editorconfig " + id + ".");
    }
}