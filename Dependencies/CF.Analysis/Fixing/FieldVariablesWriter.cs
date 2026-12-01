using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes how many variables a field declaration declares: one, by splitting the declaration into one field for each variable.
/// </summary>
internal sealed class FieldVariablesWriter : IPropertyWriter
{
    /// <inheritdoc />
    public string ArtifactType { get; } = FieldType.Field;

    /// <inheritdoc />
    public string Property { get; } = FieldType.Variables;

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var current = place.Artifact.FindProperty(Property);
        var values = new List<ReachableValue>();

        if(current != null && current.Value.Type == PropertyValueType.Number && current.Value.Number > 1)
            values.Add(new ReachableValue(PropertyValue.FromNumber(1), true));

        return ReachableValues.Of(values);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return new List<PropertyValue>
        {
            PropertyValue.FromNumber(1)
        };
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        var field = place.Node as FieldDeclarationSyntax;

        if(field == null || value.Type != PropertyValueType.Number || value.Number != 1)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        if(field.Declaration.Variables.Count < 2)
            return WriteResult.Refused(WriterReasons.AlreadyHasTheValue());

        if(field.Modifiers.Any(SyntaxKind.FixedKeyword))
            return WriteResult.Refused(WriterReasons.FixedBuffer());

        return new VariableSplitting(field, field.Declaration).Write();
    }
}