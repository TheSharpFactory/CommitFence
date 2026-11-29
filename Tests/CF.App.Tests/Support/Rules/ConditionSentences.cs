using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The conditions of a clause as the sentences a person reads, in the order of the clause.
/// </summary>
internal static class ConditionSentences
{
    public static List<string> Of(IEnumerable<RuleCondition> conditions)
    {
        var sentences = new List<string>();

        foreach(var condition in conditions)
        {
            sentences.Add(RuleSentence.Condition(condition));
        }

        return sentences;
    }
}