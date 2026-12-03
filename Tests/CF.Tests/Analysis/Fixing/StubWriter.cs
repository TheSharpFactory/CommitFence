using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Code;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it reaches the values it was told to, in the order it was told, and writes nothing.
/// </summary>
internal sealed class StubWriter : IPropertyWriter
{
    private readonly List<ReachableValue> _values = new List<ReachableValue>();

    public StubWriter(string artifactType, string property)
    {
        ArtifactType = artifactType;
        Property = property;
    }

    public string ArtifactType { get; }

    public string Property { get; }

    /// <summary>When true the writer is for an open word: it reaches only the values it was given that it can reach.</summary>
    public bool IsOpenWord { get; init; }

    /// <summary>The reason given when the writer reaches nothing.</summary>
    public string Reason { get; init; }

    /// <summary>The values the rule named, as the writer was last given them.</summary>
    public IReadOnlyList<PropertyValue> Named { get; private set; } = new List<PropertyValue>();

    public StubWriter Keeping(PropertyValue value)
    {
        _values.Add(new ReachableValue(value, true));

        return this;
    }

    public StubWriter Changing(PropertyValue value)
    {
        _values.Add(new ReachableValue(value, false));

        return this;
    }

    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        Named = named;

        var offered = Offered(named);

        if(offered.Count == 0 && Reason != null)
            return ReachableValues.Refused(Reason);

        return ReachableValues.Of(offered);
    }

    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        var values = new List<PropertyValue>();

        foreach(var reachable in Offered(named))
        {
            values.Add(reachable.Value);
        }

        return values;
    }

    public WriteResult Write(Place place, PropertyValue value)
    {
        return WriteResult.Refused("a stub writes nothing");
    }

    private List<ReachableValue> Offered(IReadOnlyList<PropertyValue> named)
    {
        if(!IsOpenWord)
            return _values;

        var offered = new List<ReachableValue>();

        foreach(var reachable in _values)
        {
            if(Contains(named, reachable.Value))
                offered.Add(reachable);
        }

        return offered;
    }

    private static bool Contains(IReadOnlyList<PropertyValue> values, PropertyValue value)
    {
        foreach(var candidate in values)
        {
            if(candidate.Equals(value))
                return true;
        }

        return false;
    }
}