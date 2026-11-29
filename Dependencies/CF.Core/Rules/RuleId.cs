using System;
using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>Checks IDs when creating a rule. Existing settings keep the IDs they already use.</summary>
public static class RuleId
{
    /// <summary>Finds a saved rule whose ID would conflict with a new one.</summary>
    /// <param name="id">The proposed rule identifier.</param>
    /// <param name="rules">The rules already saved.</param>
    /// <returns>The first conflicting rule, or null if the identifier is available.</returns>
    public static RuleDefinition FindTaken(string id, IReadOnlyList<RuleDefinition> rules)
    {
        foreach(var rule in rules)
        {
            // IDs are accepted case-insensitively when checking whether a proposed ID is available.
            if(string.Equals(id, rule.Id, StringComparison.OrdinalIgnoreCase))
                return rule;
        }

        return null;
    }

    /// <summary>Returns the reason a new ID is refused, or null if it is available.</summary>
    /// <param name="id">The proposed rule identifier.</param>
    /// <param name="rules">The rules already saved.</param>
    /// <returns>The reason the identifier is invalid or taken, or null if it can be used.</returns>
    public static string NewRuleProblem(string id, IReadOnlyList<RuleDefinition> rules)
    {
        if(id.Length == 0)
            return "the rule needs an ID.";

        foreach(var letter in id)
        {
            if(char.IsWhiteSpace(letter))
                return "an ID has no spaces.";
        }

        foreach(var letter in id)
        {
            if(!char.IsAsciiLetterOrDigit(letter) && letter != '-' && letter != '_' && letter != '.')
                return "an ID has only letters, digits, -, _ and .";
        }

        var taken = FindTaken(id, rules);

        return taken == null ? null : $"{taken.Id} is already the ID of “{taken.Title}”.";
    }
}