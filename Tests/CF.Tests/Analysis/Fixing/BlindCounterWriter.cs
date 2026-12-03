using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it renames the counter of a for loop and every use of it to the name asked, without asking
/// whether the name is free, declaring the tokens it changes exactly, and leaves the proof of the counter to prove it.
/// </summary>
internal sealed class BlindCounterWriter : IPropertyWriter, INameRewriting, IOwnNameProof
{
    public string ArtifactType { get; } = LoopType.Loop;

    public string Property { get; } = LoopType.Counter;

    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var values = new List<ReachableValue>();

        foreach(var value in named)
        {
            values.Add(new ReachableValue(value, true));
        }

        return ReachableValues.Of(values);
    }

    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return named;
    }

    public WriteResult Write(Place place, PropertyValue value)
    {
        var loop = (ForStatementSyntax)place.Node;
        var declarator = CounterSpot.DeclaratorOf(loop);
        var counter = place.Model.GetDeclaredSymbol(declarator);
        var edits = new List<TextEdit>
        {
            new TextEdit(declarator.Identifier.SpanStart, declarator.Identifier.Span.Length, value.Text)
        };
        var added = new List<string> { value.Text };
        var removed = new List<string> { declarator.Identifier.Text };

        foreach(var node in loop.DescendantNodes())
        {
            if(node is IdentifierNameSyntax name && SymbolEqualityComparer.Default.Equals(place.Model.GetSymbolInfo(name).Symbol, counter))
            {
                edits.Add(new TextEdit(name.Identifier.SpanStart, name.Identifier.Span.Length, value.Text));
                added.Add(value.Text);
                removed.Add(name.Identifier.Text);
            }
        }

        return WriteResult.Written(edits, added, removed, null);
    }

    public string CheckName(ProofInput input, TakenPlace place)
    {
        return CounterProof.Check(input, place);
    }
}