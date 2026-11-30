using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Names the rules that need meaning as not run, for a review that cannot answer them.
/// </summary>
internal static class MeaningRulePass
{
    public static void ReportNotRun(IReadOnlyList<RuleDefinition> rules, IReadOnlyList<ILanguage> languages, string reason, ReviewRun run)
    {
        foreach(var language in languages)
        {
            foreach(var rule in FindRules(rules, language))
            {
                run.AddNotRun(rule.Id, reason);
            }
        }
    }

    private static List<RuleDefinition> FindRules(IReadOnlyList<RuleDefinition> rules, ILanguage language)
    {
        var found = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Language, language.Id) == 0 && MeaningNeeds.Has(rule, language))
                found.Add(rule);
        }

        return found;
    }
}