using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes what follows the last else of an if statement: wraps the body of the else in braces, or takes the braces off a body
/// of one statement. An else that holds an if, and an if without else, have no body to write.
/// </summary>
internal sealed class ElseBodyWriter : IPropertyWriter
{
    // The words the reader gives elseBody for a body in braces, for one statement and for an else if.
    private static string Block { get; } = "block";

    private static string Statement { get; } = "statement";

    private static string ElseIf { get; } = "if";

    /// <inheritdoc />
    public string ArtifactType { get; } = CSharpNames.IfStatement;

    /// <inheritdoc />
    public string Property { get; } = IfStatementType.ElseBody;

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var current = place.Artifact.FindProperty(Property);

        if(current == null || current.Value.Type != PropertyValueType.Text)
            return ReachableValues.Of(new List<ReachableValue>());

        if(string.CompareOrdinal(current.Value.Text, CSharpNames.None) == 0)
            return ReachableValues.Refused(WriterReasons.NoElseToWrite());

        if(string.CompareOrdinal(current.Value.Text, ElseIf) == 0)
            return ReachableValues.Refused(WriterReasons.ElseIsAnElseIf());

        var other = string.CompareOrdinal(current.Value.Text, Block) == 0 ? Statement : Block;
        var values = new List<ReachableValue>
        {
            new ReachableValue(PropertyValue.FromText(other), true)
        };

        return ReachableValues.Of(values);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return new List<PropertyValue>
        {
            PropertyValue.FromText(Block),
            PropertyValue.FromText(Statement)
        };
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        var body = BracedBody.OfElse(place.Node);

        if(body == null || value.Type != PropertyValueType.Text)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        var isBlock = body.Body is BlockSyntax;

        if(string.CompareOrdinal(value.Text, Block) == 0)
            return WriteBlock(place, body, isBlock);

        if(string.CompareOrdinal(value.Text, Statement) == 0)
            return WriteStatement(place, body, isBlock);

        return WriteResult.Refused(RunReasons.NotFoundAgain());
    }

    private static WriteResult WriteBlock(Place place, BracedBody body, bool isBlock)
    {
        if(isBlock)
            return WriteResult.Refused(WriterReasons.AlreadyHasTheValue());

        return new BraceAdding(place, body).Write();
    }

    private static WriteResult WriteStatement(Place place, BracedBody body, bool isBlock)
    {
        if(!isBlock)
            return WriteResult.Refused(WriterReasons.AlreadyHasTheValue());

        return new BraceRemoving(place, body).Write();
    }
}