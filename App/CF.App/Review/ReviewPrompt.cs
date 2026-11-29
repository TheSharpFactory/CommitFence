using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Prompts;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// The prompt for the review as shown, which "Copy all as a prompt" hands over: its findings (only the chosen rule's while a rule
/// is chosen in a folder review), their code and rules, and what the review could not check.
/// </summary>
internal sealed class ReviewPrompt
{
    private readonly ReviewResult _result;
    private readonly Dictionary<Finding, RuleInfo> _rules;
    private readonly string _chosenRule;

    public ReviewPrompt(ReviewResult result, Dictionary<Finding, RuleInfo> rules, string chosenRule)
    {
        _result = result;
        _rules = rules;
        _chosenRule = chosenRule;
    }

    /// <summary>
    /// Whether the review has findings or coverage problems to hand over.
    /// </summary>
    public bool HasAnything()
    {
        if(_result == null)
            return false;

        if(FindingsShown().Count > 0 || _result.Outcome == ReviewOutcome.Incomplete)
            return true;

        return HasUnreviewedCoverage();
    }

    public string Build()
    {
        return AgentPrompt.ForReview(new ReviewPromptRequest
        {
            Findings = FindingsShown(),
            SourceOf = SourceOf,
            RuleOf = RuleOf,
            IsIncomplete = _result != null && _result.Outcome == ReviewOutcome.Incomplete,
            Coverage = CoverageOf()
        });
    }

    /// <summary>
    /// The findings the page shows: all of them, or the rule's own while a rule is chosen in a folder review.
    /// </summary>
    private IReadOnlyList<Finding> FindingsShown()
    {
        if(_result == null)
            return new List<Finding>();

        if(_chosenRule == null)
            return _result.Findings;

        var shown = new List<Finding>();

        foreach(var finding in _result.Findings)
        {
            if(string.Equals(finding.RuleId, _chosenRule, StringComparison.Ordinal))
                shown.Add(finding);
        }

        return shown;
    }

    private bool HasUnreviewedCoverage()
    {
        foreach(var entry in _result.Coverage)
        {
            if(entry.Status != CoverageStatus.Reviewed)
                return true;
        }

        return false;
    }

    private string SourceOf(Finding finding)
    {
        if(_result == null)
            return null;

        return _result.SourceOf(finding);
    }

    private PromptRule RuleOf(Finding finding)
    {
        if(!_rules.TryGetValue(finding, out var rule) || rule == null)
            return null;

        return rule.Prompt;
    }

    private IReadOnlyList<Coverage> CoverageOf()
    {
        if(_result == null)
            return null;

        return _result.Coverage;
    }
}