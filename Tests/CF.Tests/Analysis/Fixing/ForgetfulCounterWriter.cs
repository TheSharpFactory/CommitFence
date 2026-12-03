using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using CF.Core.Code;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it renames the counter of a for loop and every use of it but the last, declaring the tokens it
/// changes exactly, and leaves the proof of the counter to prove it. It reaches every value the rule names, free or not.
/// </summary>
internal sealed class ForgetfulCounterWriter : IPropertyWriter, INameRewriting, IOwnNameProof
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
        var spot = CounterSpot.Read(place);
        var declaration = CounterSpot.DeclaratorOf(spot.Loop).Identifier;
        var edits = new List<TextEdit>
        {
            new TextEdit(declaration.SpanStart, declaration.Span.Length, value.Text)
        };

        for(var i = 0; i < spot.Uses.Count - 1; i++)
        {
            var identifier = spot.Uses[i].Identifier;

            edits.Add(new TextEdit(identifier.SpanStart, identifier.Span.Length, value.Text));
        }

        var added = new List<string>();
        var removed = new List<string>();

        for(var i = 0; i < edits.Count; i++)
        {
            added.Add(value.Text);
            removed.Add(spot.Counter.Name);
        }

        return WriteResult.Written(edits, added, removed, null);
    }

    public string CheckName(ProofInput input, TakenPlace place)
    {
        return CounterProof.Check(input, place);
    }
}