using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// What a rule wants of one property: every condition the rule has on it, applied together with the rule's own test. A rule
/// that requires and names the same property in its where and in its require falls back, when no value meets both, to the
/// values that meet the require alone: the rule itself says what the property must be, and the place then leaves the where.
/// </summary>
internal sealed class PropertyWants
{
    private readonly bool _forbids;
    private readonly List<RuleCondition> _conditions = new List<RuleCondition>();
    private readonly List<RuleCondition> _required = new List<RuleCondition>();
    private readonly List<RuleCondition> _looked = new List<RuleCondition>();
    private readonly List<PropertyValue> _named = new List<PropertyValue>();

    public PropertyWants(RuleDefinition rule, string property)
    {
        _forbids = rule.Forbid;

        if(!rule.Forbid)
            AddConditionsOn(rule.Require, property, _required);

        AddConditionsOn(rule.Where, property, _looked);
        _conditions.AddRange(_required);
        _conditions.AddRange(_looked);
        CollectNamedValues();
    }

    /// <summary>The conditions the rule has on the property: for a rule that requires, the require ones and then the where ones; for a rule that forbids, the where ones.</summary>
    public IReadOnlyList<RuleCondition> Conditions
    {
        get
        {
            return _conditions;
        }
    }

    /// <summary>The values the rule names for the property: the literals of its is and is one of conditions, each once.</summary>
    public IReadOnlyList<PropertyValue> Named
    {
        get
        {
            return _named;
        }
    }

    /// <summary>The values once each, in the order they come, when two are equal only the first is kept.</summary>
    public static IReadOnlyList<ReachableValue> Distinct(IReadOnlyList<ReachableValue> values)
    {
        var distinct = new List<ReachableValue>();

        foreach(var candidate in values)
        {
            if(!Contains(distinct, candidate.Value))
                distinct.Add(candidate);
        }

        return distinct;
    }

    /// <summary>
    /// Whether the value is what the rule wants: a rule that requires wants a value every condition accepts; a rule that
    /// forbids wants a value some condition refuses, so that the artifact is no longer looked at.
    /// </summary>
    public bool Wants(PropertyValue value)
    {
        var allMet = true;

        foreach(var condition in _conditions)
        {
            if(!condition.IsMetBy(value))
                allMet = false;
        }

        return _forbids ? !allMet : allMet;
    }

    /// <summary>Whether the rule wants any of the values.</summary>
    public bool WantsAny(IReadOnlyList<PropertyValue> values)
    {
        foreach(var value in values)
        {
            if(Wants(value))
                return true;
        }

        if(!FallsBackToRequire)
            return false;

        foreach(var value in values)
        {
            if(MeetsRequire(value))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The values the rule wants, in the order they come. For a rule that requires and has conditions on the property in its
    /// where as well, when none meets both, the values that meet the require conditions alone.
    /// </summary>
    public IReadOnlyList<ReachableValue> Keep(IReadOnlyList<ReachableValue> values)
    {
        var kept = new List<ReachableValue>();

        foreach(var candidate in values)
        {
            if(Wants(candidate.Value))
                kept.Add(candidate);
        }

        if(kept.Count > 0 || !FallsBackToRequire)
            return kept;

        foreach(var candidate in values)
        {
            if(MeetsRequire(candidate.Value))
                kept.Add(candidate);
        }

        return kept;
    }

    /// <summary>
    /// The condition that stops every one of the values from being wanted: for a rule that requires, the first none of
    /// them meets; for a rule that forbids, the first all of them meet. When no single condition does, the first one. A rule
    /// that requires and looks at the property in its where as well is stopped by a require condition: that is what it asks.
    /// </summary>
    public RuleCondition Blocking(IReadOnlyList<ReachableValue> values)
    {
        var asked = FallsBackToRequire ? _required : _conditions;

        foreach(var condition in asked)
        {
            if(Blocks(condition, values))
                return condition;
        }

        return asked[0];
    }

    // Only a rule that requires has a where that can be set aside: the one that forbids is judged by its where.
    private bool FallsBackToRequire
    {
        get
        {
            return !_forbids && _required.Count > 0 && _looked.Count > 0;
        }
    }

    private bool MeetsRequire(PropertyValue value)
    {
        foreach(var condition in _required)
        {
            if(!condition.IsMetBy(value))
                return false;
        }

        return true;
    }

    private bool Blocks(RuleCondition condition, IReadOnlyList<ReachableValue> values)
    {
        foreach(var candidate in values)
        {
            if(condition.IsMetBy(candidate.Value) != _forbids)
                return false;
        }

        return true;
    }

    private static bool Contains(IReadOnlyList<ReachableValue> values, PropertyValue value)
    {
        foreach(var candidate in values)
        {
            if(candidate.Value.Equals(value))
                return true;
        }

        return false;
    }

    private static void AddConditionsOn(IReadOnlyList<RuleCondition> conditions, string property, List<RuleCondition> into)
    {
        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, property) == 0)
                into.Add(condition);
        }
    }

    private void CollectNamedValues()
    {
        foreach(var condition in _conditions)
        {
            if(condition.Comparison != Comparison.Is && condition.Comparison != Comparison.IsOneOf)
                continue;

            foreach(var value in condition.ExpectedValues)
            {
                if(!_named.Contains(value))
                    _named.Add(value);
            }
        }
    }
}