using System.Collections.Generic;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The one rule of a list that has a given id, as the settings file holds it.
/// </summary>
internal static class RuleWithId
{
    public static RuleDefinition In(IReadOnlyList<RuleDefinition> rules, string id)
    {
        var matches = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Id, id) == 0)
                matches.Add(rule);
        }

        return Assert.Single(matches);
    }
}