using System.Collections.Generic;
using System.Linq;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// The rule a page holds, in the forms the body and the page compare and save: its signature, a change to a saved rule, and a
/// draft of a new one.
/// </summary>
internal static class RuleOfPage
{
    /// <summary>What the page's sentence says, field by field, to compare with the rule as saved.</summary>
    public static RuleSignature Signature(RulePageViewModel page)
    {
        var where = page.WhereFlow.OfType<ConditionViewModel>().Select(condition => condition.Signature()).ToList();
        var require = page.IsForbid ? new List<ConditionSignature>() : page.RequireFlow.Select(condition => condition.Signature()).ToList();

        return new RuleSignature(new RuleSignatureParts
        {
            Title = page.Title,
            ArtifactType = page.ArtifactName,
            Forbid = page.IsForbid,
            Message = MessageToSave(page),
            Why = WhyToSave(page),
            Paths = page.PathPatterns,
            Where = where,
            Require = require
        });
    }

    /// <summary>The page's edits as a change to the saved rule.</summary>
    public static RuleChange Change(RulePageViewModel page)
    {
        var where = page.WhereFlow.OfType<ConditionViewModel>().SelectMany(condition => condition.ToDrafts()).ToList();
        IReadOnlyList<ConditionDraft> require = page.IsForbid ? null : page.RequireFlow.SelectMany(condition => condition.ToDrafts()).ToList();

        return new RuleChange
        {
            Title = page.Title,
            ArtifactType = page.ArtifactName,
            Where = where,
            Require = require,
            Forbid = page.IsForbid ? true : null,
            Paths = page.PathPatterns,
            Message = MessageToSave(page),
            Why = WhyToSave(page)
        };
    }

    /// <summary>The page's new rule as a draft to add, with its switch and its effect.</summary>
    public static RuleDraft Draft(RulePageViewModel page)
    {
        var where = page.WhereFlow.OfType<ConditionViewModel>().SelectMany(condition => condition.ToDrafts()).ToList();
        var require = page.IsForbid ? new List<ConditionDraft>() : page.RequireFlow.SelectMany(condition => condition.ToDrafts()).ToList();

        return new RuleDraft
        {
            Id = page.Id,
            Language = page.LanguageId,
            ArtifactType = page.ArtifactName ?? string.Empty,
            Severity = page.Severity,
            Title = page.Title,
            Where = where,
            Require = require,
            Forbid = page.IsForbid,
            Paths = page.PathPatterns,
            Message = MessageToSave(page),
            Why = WhyToSave(page),
            Enabled = page.IsOn
        };
    }

    /// <summary>
    /// The message as it is written: spaces at either end are taken off, and a field of spaces is empty.
    /// </summary>
    private static string MessageToSave(RulePageViewModel page)
    {
        return page.Message.Trim();
    }

    private static string WhyToSave(RulePageViewModel page)
    {
        return page.Why.Trim();
    }
}