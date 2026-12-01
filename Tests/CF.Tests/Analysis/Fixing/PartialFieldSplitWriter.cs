using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it splits the field declaration int a, b, c; into int a; and int b, c;, declaring the tokens it
/// adds and removes exactly. The second declaration still has two variables, so it breaks the rule it was written for.
/// </summary>
internal sealed class PartialFieldSplitWriter : IPropertyWriter
{
    public string ArtifactType { get; } = FieldType.Field;

    public string Property { get; } = FieldType.Variables;

    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var current = place.Artifact.FindProperty(Property);
        var values = new List<ReachableValue>();

        if(current != null && current.Value.Number > 2)
            values.Add(new ReachableValue(PropertyValue.FromNumber(1), true));

        return ReachableValues.Of(values);
    }

    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return new List<PropertyValue> { PropertyValue.FromNumber(1) };
    }

    public WriteResult Write(Place place, PropertyValue value)
    {
        var field = (FieldDeclarationSyntax)place.Node;
        var edits = new List<TextEdit>
        {
            new TextEdit(field.SpanStart, field.Span.Length, "int a;\n    int b, c;")
        };

        return WriteResult.Written(edits, new List<string> { ";", "int" }, new List<string> { "," }, null);
    }
}