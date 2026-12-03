using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// The writer of a property that is true or false: it reaches only the value the place does not have, and that value keeps
/// the program.
/// </summary>
internal abstract class FlagWriter : IPropertyWriter
{
    protected FlagWriter(string artifactType, string property)
    {
        ArtifactType = artifactType;
        Property = property;
    }

    /// <inheritdoc />
    public string ArtifactType { get; }

    /// <inheritdoc />
    public string Property { get; }

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var current = place.Artifact.FindProperty(Property);
        var values = new List<ReachableValue>();

        if(current != null && current.Value.Type == PropertyValueType.Boolean)
            values.Add(new ReachableValue(PropertyValue.FromBoolean(!current.Value.Flag), true));

        return ReachableValues.Of(values);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return new List<PropertyValue>
        {
            PropertyValue.FromBoolean(true),
            PropertyValue.FromBoolean(false)
        };
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        if(place.Node == null || value.Type != PropertyValueType.Boolean)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        return WriteFlag(place, value.Flag);
    }

    /// <summary>Writes the value at the place; the place has its syntax node.</summary>
    /// <param name="place">The place.</param>
    /// <param name="flag">The value to give the property.</param>
    public abstract WriteResult WriteFlag(Place place, bool flag);
}