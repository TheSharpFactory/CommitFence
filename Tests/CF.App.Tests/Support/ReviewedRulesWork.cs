using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// Names, from the rule service, the rule behind every finding of a review's result, as the real review does.
/// </summary>
internal sealed class ReviewedRulesWork
{
    private readonly IRuleService _rules;
    private readonly string _settingsPath;

    public ReviewedRulesWork(IRuleService rules, string settingsPath)
    {
        _rules = rules;
        _settingsPath = settingsPath;
    }

    /// <summary>
    /// Records on the result the rule of each of its findings; a result with no finding, or one that already names its rules, is left as it is.
    /// </summary>
    public void AddTo(ReviewResult result)
    {
        if(result.Findings.Count == 0 || result.ReviewedRules.Count > 0)
            return;

        var team = new Dictionary<string, RuleDefinition>(StringComparer.Ordinal);

        foreach(var rule in _rules.ListRules(_settingsPath))
        {
            team.Add(rule.Id, rule);
        }

        var file = FirstFileRuleById();
        var reviewed = new Dictionary<Finding, ReviewedRule>();

        foreach(var finding in result.Findings)
        {
            reviewed.Add(finding, RuleOf(finding, team, file));
        }

        result.ReviewedRules = reviewed;
    }

    private Dictionary<string, FileRule> FirstFileRuleById()
    {
        var file = new Dictionary<string, FileRule>(StringComparer.Ordinal);

        foreach(var listing in _rules.ListFileRules(_settingsPath))
        {
            foreach(var rule in listing.Rules)
            {
                file.TryAdd(rule.Id, rule);
            }
        }

        return file;
    }

    private static ReviewedRule RuleOf(Finding finding, Dictionary<string, RuleDefinition> team, Dictionary<string, FileRule> file)
    {
        if(finding.Source == FindingSource.CodeRule || finding.Source == FindingSource.StructureRule)
        {
            team.TryGetValue(finding.RuleId, out var found);

            return new ReviewedRule(found, null);
        }

        file.TryGetValue(finding.RuleId, out var fileRule);

        return new ReviewedRule(null, fileRule);
    }
}