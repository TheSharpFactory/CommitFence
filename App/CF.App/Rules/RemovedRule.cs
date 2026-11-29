using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules;

/// <summary>
/// A rule just removed, kept while "Undo" stands: the rule as it was and the rule that followed it, so that it can be put back
/// where it was.
/// </summary>
internal sealed class RemovedRule
{
    public RemovedRule(RuleDefinition rule, string before)
    {
        Rule = rule;
        Before = before;
    }

    /// <summary>The rule as it was before it was removed.</summary>
    public RuleDefinition Rule { get; }

    /// <summary>The id of the rule that followed it; null when it was the last.</summary>
    public string Before { get; }

    /// <summary>The rule again, as a draft to add.</summary>
    public RuleDraft Draft()
    {
        return new RuleDraft
        {
            Id = Rule.Id,
            Language = Rule.Language,
            ArtifactType = Rule.ArtifactType,
            Severity = Rule.Severity,
            Title = Rule.Title,
            Where = DraftsOf(Rule.Where),
            Require = DraftsOf(Rule.Require),
            Forbid = Rule.Forbid,
            Paths = Rule.Paths,
            Message = Rule.Message,
            Why = Rule.Why
        };
    }

    private static List<ConditionDraft> DraftsOf(IReadOnlyList<RuleCondition> conditions)
    {
        var drafts = new List<ConditionDraft>();

        foreach(var condition in conditions)
        {
            drafts.Add(new ConditionDraft(condition.PropertyName, ConditionValueTexts.Of(condition), condition.Comparison, condition.IsList));
        }

        return drafts;
    }
}