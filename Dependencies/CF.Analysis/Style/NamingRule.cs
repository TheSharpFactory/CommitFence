using System;
using System.Collections.Generic;

namespace CF.Analysis.Style;

/// <summary>
/// A complete naming rule of an .editorconfig: which declarations it is for and how it wants them named.
/// </summary>
internal sealed class NamingRule
{
    /// <summary>The name the .editorconfig gives the rule.</summary>
    public string Name { get; init; }

    /// <summary>The rule with the smaller number is used first. 0 when it is not set.</summary>
    public int Priority { get; init; }

    /// <summary>The declarations the rule is for.</summary>
    public NamingGroup Group { get; init; }

    /// <summary>How the rule wants them named.</summary>
    public NamingConvention Convention { get; init; }

    /// <summary>
    /// The check as it reports, or null for a rule that is turned off. Its declarations are then not checked at all: no
    /// broader rule takes over.
    /// </summary>
    public StyleOption Option { get; init; }

    /// <summary>
    /// Picks the one rule that is used for a declaration: by priority, then the narrower group, then the name. The order of
    /// the list does not matter.
    /// </summary>
    /// <param name="rules">The rules, each with a name of its own when case is ignored.</param>
    /// <param name="kind">The bit of the declaration's kind.</param>
    /// <param name="access">The bit of its accessibility.</param>
    /// <param name="modifiers">The bits of its modifiers.</param>
    /// <returns>The rule, also when it is turned off, or null when none is for the declaration.</returns>
    public static NamingRule Select(IReadOnlyList<NamingRule> rules, int kind, int access, int modifiers)
    {
        var used = (NamingRule)null;
        var next = (NamingRule)null;

        // three groups can each be narrower than the next one, in a circle, so the rules are always compared in the order of
        // their names
        do
        {
            var previous = next;

            next = null;

            for(var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];

                if(rule.Group.Matches(kind, access, modifiers) && IsNamedBetween(rule, previous, next))
                    next = rule;
            }

            if(next != null && (used == null || next.ComesBefore(used)))
                used = next;
        }
        while(next != null);

        return used;
    }

    /// <summary>
    /// Whether a rule's name comes after one rule's and before another's. Null is no limit.
    /// </summary>
    private static bool IsNamedBetween(NamingRule rule, NamingRule previous, NamingRule next)
    {
        return (previous == null || CompareNames(rule, previous) > 0) && (next == null || CompareNames(rule, next) < 0);
    }

    /// <summary>
    /// Compares two rules by name, ignoring case as the keys of an .editorconfig do.
    /// </summary>
    private static int CompareNames(NamingRule left, NamingRule right)
    {
        return string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
    }

    private bool ComesBefore(NamingRule other)
    {
        if(Priority != other.Priority)
            return Priority < other.Priority;

        return Group.IsNarrowerThan(other.Group);
    }
}