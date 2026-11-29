using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// What a rule says, kept field by field and item by item, so that two rules are the same only when every field and every
/// list item is the same. It is compared as a whole, never joined into one text that two different rules could share.
/// </summary>
internal sealed class RuleSignature : IEquatable<RuleSignature>
{
    private readonly string _title;
    private readonly string _artifactType;
    private readonly bool _forbid;
    private readonly string _message;
    private readonly string _why;
    private readonly IReadOnlyList<string> _paths;
    private readonly IReadOnlyList<ConditionSignature> _where;
    private readonly IReadOnlyList<ConditionSignature> _require;

    public RuleSignature(RuleSignatureParts parts)
    {
        _title = parts.Title;
        _artifactType = parts.ArtifactType;
        _forbid = parts.Forbid;
        _message = parts.Message;
        _why = parts.Why;
        _paths = parts.Paths;
        _where = parts.Where;
        _require = parts.Require;
    }

    /// <summary>
    /// The signature of a rule as the settings file holds it, its conditions merged into ranges as the page shows them.
    /// </summary>
    public static RuleSignature Of(RuleDefinition rule)
    {
        var where = SignaturesOf(ConditionRanges.Merge(rule.Where));
        var require = rule.Forbid ? new List<ConditionSignature>() : SignaturesOf(ConditionRanges.Merge(rule.Require));

        return new RuleSignature(new RuleSignatureParts
        {
            Title = rule.Title,
            ArtifactType = rule.ArtifactType,
            Forbid = rule.Forbid,
            Message = TextOrEmpty.Of(rule.Message),
            Why = TextOrEmpty.Of(rule.Why),
            Paths = rule.Paths,
            Where = where,
            Require = require
        });
    }

    public bool Equals(RuleSignature other)
    {
        return other != null
            && _title == other._title
            && _artifactType == other._artifactType
            && _forbid == other._forbid
            && _message == other._message
            && _why == other._why
            && _paths.SequenceEqual(other._paths)
            && _where.SequenceEqual(other._where)
            && _require.SequenceEqual(other._require);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as RuleSignature);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_title, _artifactType, _forbid, _paths.Count, _where.Count, _require.Count);
    }

    private static List<ConditionSignature> SignaturesOf(IReadOnlyList<ConditionShape> conditions)
    {
        var signatures = new List<ConditionSignature>();

        foreach(var condition in conditions)
        {
            signatures.Add(ConditionSignatureOf(condition));
        }

        return signatures;
    }

    private static ConditionSignature ConditionSignatureOf(ConditionShape condition)
    {
        return new ConditionSignature(condition.PropertyName, condition.Comparison, condition.IsList, condition.Values);
    }
}