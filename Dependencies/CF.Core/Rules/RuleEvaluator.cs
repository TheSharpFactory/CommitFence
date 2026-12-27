using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Structure;

namespace CF.Core.Rules;

/// <summary>
/// Runs a code rule on artifacts and returns the findings. It knows nothing of any language: it only compares
/// properties.
/// </summary>
public static class RuleEvaluator
{
    /// <summary>
    /// A finding for each artifact the rule looks at that breaks it. An artifact lacking a property the rule asks about
    /// is a bug of its reader and throws.
    /// </summary>
    /// <param name="rule">The rule to evaluate.</param>
    /// <param name="artifacts">The artifacts to check in source order.</param>
    /// <returns>The findings in artifact order.</returns>
    public static IReadOnlyList<Finding> Evaluate(RuleDefinition rule, IReadOnlyList<Artifact> artifacts)
    {
        var findings = new List<Finding>();

        for(var i = 0; i < artifacts.Count; i++)
        {
            var artifact = artifacts[i];

            if(IsLookedAt(rule, artifact) && IsBroken(rule, artifact))
                findings.Add(CreateFinding(rule, artifact));
        }

        return findings;
    }

    private static bool IsLookedAt(RuleDefinition rule, Artifact artifact)
    {
        if(string.CompareOrdinal(artifact.Language, rule.Language) != 0 || string.CompareOrdinal(artifact.Type, rule.ArtifactType) != 0)
            return false;

        if(!PathFilter.Matches(rule.Paths, artifact.File))
            return false;

        return AllHold(rule.Where, artifact);
    }

    private static bool IsBroken(RuleDefinition rule, Artifact artifact)
    {
        if(rule.Forbid)
            return true;

        return !AllHold(rule.Require, artifact);
    }

    private static bool AllHold(IReadOnlyList<RuleCondition> conditions, Artifact artifact)
    {
        for(var i = 0; i < conditions.Count; i++)
        {
            var condition = conditions[i];

            if(!condition.IsMetBy(ValueOf(condition.PropertyName, artifact)))
                return false;
        }

        return true;
    }

    internal static PropertyValue ValueOf(string propertyName, Artifact artifact)
    {
        var property = artifact.FindProperty(propertyName);

        if(property == null)
            throw new InvalidOperationException($"The {artifact.Type} at {artifact.File}({artifact.Span.StartLine},{artifact.Span.StartColumn}) has no property '{propertyName}'; its reader must supply every property of its catalog.");

        return property.Value;
    }

    private static Finding CreateFinding(RuleDefinition rule, Artifact artifact)
    {
        var message = rule.Message == null ? rule.Title : rule.Message;

        return new Finding
        {
            RuleId = rule.Id,
            Source = FindingSource.CodeRule,
            Severity = rule.Severity,
            Language = artifact.Language,
            File = artifact.File,
            Line = artifact.Span.StartLine,
            Column = artifact.Span.StartColumn,
            Message = message,
            Why = rule.Why,
            Reach = artifact.Reach,
            CoveredRuleId = artifact.CoveredRuleId,
            CoveredMessage = artifact.CoveredMessage
        };
    }
}