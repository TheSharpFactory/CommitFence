using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes the name a usage is written with when the type has two: the keyword (<c>int</c>) or the .NET name (<c>Int32</c>).
/// Writing the keyword replaces the whole written name, qualification included; writing the .NET name writes the simple name
/// only where that name alone means the same type. The compiler lists the types that have a keyword.
/// </summary>
internal sealed class UsageNameWriter : IPropertyWriter, INameRewriting
{
    /// <inheritdoc />
    public string ArtifactType { get; } = CSharpNames.Usage;

    /// <inheritdoc />
    public string Property { get; } = UsageType.WrittenName;

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var spot = UsageNameSpot.Read(place);

        if(!spot.IsOpen)
            return ReachableValues.Refused(spot.Reason);

        var values = new List<ReachableValue>
        {
            new ReachableValue(PropertyValue.FromText(spot.Other), true)
        };

        return ReachableValues.Of(values);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        var values = new List<PropertyValue>();

        foreach(var special in SpecialNames.All)
        {
            values.Add(PropertyValue.FromText(special.Keyword));
            values.Add(PropertyValue.FromText(special.NetName));
        }

        return values;
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        var spot = UsageNameSpot.Read(place);

        if(!spot.IsOpen)
            return WriteResult.Refused(spot.Reason);

        if(value.Type != PropertyValueType.Text || string.CompareOrdinal(value.Text, spot.Other) != 0)
            return WriteResult.Refused(NameReasons.NotTheOtherName());

        var removed = new List<string>();

        foreach(var token in spot.Whole.DescendantTokens())
        {
            removed.Add(token.Text);
        }

        var edits = new List<TextEdit>
        {
            new TextEdit(spot.Whole.SpanStart, spot.Whole.Span.Length, spot.Other)
        };

        return WriteResult.Written(edits, new List<string> { spot.Other }, removed, null);
    }
}