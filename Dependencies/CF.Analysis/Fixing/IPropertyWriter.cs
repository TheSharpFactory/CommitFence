using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes one property of one artifact type: says which values it can give the property at a place, and writes one.
/// </summary>
internal interface IPropertyWriter
{
    /// <summary>The artifact type the property belongs to.</summary>
    string ArtifactType { get; }

    /// <summary>The property the writer writes.</summary>
    string Property { get; }

    /// <summary>
    /// The values the writer can give the property at a place, in its own order, each marked as keeping the program or
    /// changing it. For an open word, only the values the rule names that the writer can reach are given.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="named">The values the rule names for the property: the literals of its is and is one of conditions.</param>
    ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named);

    /// <summary>
    /// The values the writer could give the property at some place, with no code at hand.
    /// </summary>
    /// <param name="named">The values the rule names for the property.</param>
    IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named);

    /// <summary>Writes the value at the place.</summary>
    /// <param name="place">The place.</param>
    /// <param name="value">One of the values the writer reached at the place.</param>
    WriteResult Write(Place place, PropertyValue value);
}