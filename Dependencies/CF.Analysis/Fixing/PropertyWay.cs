using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// What can be done about one property of a place: the values the rule wants that its writer can reach, or why nothing can.
/// </summary>
internal sealed class PropertyWay
{
    private readonly IPropertyWriter _writer;
    private readonly IReadOnlyList<ReachableValue> _values;

    private PropertyWay(IPropertyWriter writer, IReadOnlyList<ReachableValue> values, string reason)
    {
        _writer = writer;
        _values = values;
        Reason = reason;
    }

    /// <summary>True when the writer has a value there that the rule wants; false when there is a reason.</summary>
    public bool IsOpen
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>Why nothing can be done about the property, in plain words; nothing when something can.</summary>
    public string Reason { get; }

    /// <summary>True when the catalog has a writer for the property, whether or not it can write at this place.</summary>
    public bool HasWriter
    {
        get
        {
            return _writer != null;
        }
    }

    /// <summary>Finds the way to change the property of the place, with the writer the catalog has for it.</summary>
    public static PropertyWay Find(RuleDefinition rule, string property, Place place, WriterCatalog writers)
    {
        var writer = writers.FindWriter(rule.ArtifactType, property);

        if(writer == null)
            return Blocked(FixReasons.CannotChange(property));

        var wants = new PropertyWants(rule, property);
        var reached = writer.ReachableAt(place, wants.Named);

        if(reached.Values.Count == 0)
            return BlockedAt(writer, ReasonForNothing(property, reached, wants));

        var values = PropertyWants.Distinct(reached.Values);
        var kept = wants.Keep(values);

        if(kept.Count == 0 && IsOpenWordOfForbidding(rule, writer))
            return BlockedAt(writer, FixReasons.NoValueNamed(property));

        if(kept.Count == 0)
            return BlockedAt(writer, FixReasons.CanOnlyBecome(property, values, wants.Blocking(values)));

        return new PropertyWay(writer, kept, null);
    }

    /// <summary>
    /// The step that changes the property: the first value that keeps the program; when none does, the one value that
    /// changes it; when there are two or more, no fix.
    /// </summary>
    public FixDecision Decide()
    {
        if(!IsOpen)
            return FixDecision.NoFix(Reason);

        foreach(var candidate in _values)
        {
            if(candidate.KeepsProgram)
                return Step(candidate);
        }

        if(_values.Count == 1)
            return Step(_values[0]);

        return FixDecision.NoFix(FixReasons.CanBecome(_writer.Property, _values));
    }

    // An open word reaches only the values the rule names; a rule that forbids names the values it refuses, so there is none to change to.
    private static bool IsOpenWordOfForbidding(RuleDefinition rule, IPropertyWriter writer)
    {
        return rule.Forbid && writer.ReachableAnywhere(new List<PropertyValue>()).Count == 0;
    }

    private static PropertyWay Blocked(string reason)
    {
        return new PropertyWay(null, new List<ReachableValue>(), reason);
    }

    private static PropertyWay BlockedAt(IPropertyWriter writer, string reason)
    {
        return new PropertyWay(writer, new List<ReachableValue>(), reason);
    }

    private static string ReasonForNothing(string property, ReachableValues reached, PropertyWants wants)
    {
        if(reached.Reason != null)
            return reached.Reason;

        if(wants.Named.Count == 0)
            return FixReasons.NoValueNamed(property);

        return FixReasons.CannotChange(property);
    }

    private FixDecision Step(ReachableValue value)
    {
        var steps = new List<FixStep>
        {
            FixStep.Writing(_writer, value)
        };

        return FixDecision.Fix(steps);
    }
}