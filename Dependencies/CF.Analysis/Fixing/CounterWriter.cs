using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes the name of the counter of a for loop: the first variable it declares and every use of it in the loop. The word is
/// open: the writer reaches each value the rule names that is a name a variable can have and that is free in the loop. A nested
/// for loop that declares a variable is touched without a change, so it waits for the next pass and sees the new name. The
/// counter is left alone when it is not that of a for loop, when the name is taken, when the loop names the counter inside
/// nameof, when a use does not resolve, and where the name is part of what the program gets.
/// </summary>
internal sealed class CounterWriter : IPropertyWriter, INameRewriting, IOwnNameProof
{
    /// <inheritdoc />
    public string ArtifactType { get; } = LoopType.Loop;

    /// <inheritdoc />
    public string Property { get; } = LoopType.Counter;

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var spot = CounterSpot.Read(place);

        if(!spot.IsOpen)
            return ReachableValues.Refused(spot.Reason);

        var values = new List<ReachableValue>();
        var taken = (string)null;

        foreach(var value in named)
        {
            if(!IsAnotherName(value, spot))
                continue;

            var reason = CounterNames.ReasonTaken(place.Model, spot.Loop, value.Text);

            if(reason != null)
            {
                if(taken == null)
                    taken = reason;

                continue;
            }

            values.Add(new ReachableValue(value, true));
        }

        if(values.Count == 0 && taken != null)
            return ReachableValues.Refused(taken);

        return ReachableValues.Of(values);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        var values = new List<PropertyValue>();

        foreach(var value in named)
        {
            if(value.Type == PropertyValueType.Text && CounterNames.IsWritable(value.Text))
                values.Add(value);
        }

        return values;
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        var spot = CounterSpot.Read(place);

        if(!spot.IsOpen)
            return WriteResult.Refused(spot.Reason);

        if(value.Type != PropertyValueType.Text || !CounterNames.IsWritable(value.Text))
            return WriteResult.Refused(NameReasons.NotAWritableName());

        if(string.CompareOrdinal(value.Text, spot.Counter.Name) == 0)
            return WriteResult.Refused(WriterReasons.AlreadyHasTheValue());

        var taken = CounterNames.ReasonTaken(place.Model, spot.Loop, value.Text);

        if(taken != null)
            return WriteResult.Refused(taken);

        var edits = new CounterEdits();

        edits.Rename(CounterSpot.DeclaratorOf(spot.Loop).Identifier, value.Text);

        foreach(var use in spot.Uses)
        {
            edits.Rename(use.Identifier, value.Text);
        }

        TouchNestedCounters(edits, spot.Loop);

        return edits.ToResult();
    }

    /// <inheritdoc />
    public string CheckName(ProofInput input, TakenPlace place)
    {
        return CounterProof.Check(input, place);
    }

    // A text that is a name a variable can have and is not the name the counter has.
    private static bool IsAnotherName(PropertyValue value, CounterSpot spot)
    {
        return value.Type == PropertyValueType.Text && CounterNames.IsWritable(value.Text) && string.CompareOrdinal(value.Text, spot.Counter.Name) != 0;
    }

    // The counter of a for loop inside this one is written again as it is: its own place then touches this one's changes, and
    // waits for the next pass, where the name it is given is seen next to the name given here.
    private static void TouchNestedCounters(CounterEdits edits, ForStatementSyntax loop)
    {
        foreach(var node in loop.DescendantNodes())
        {
            if(!(node is ForStatementSyntax inner))
                continue;

            var declarator = CounterSpot.DeclaratorOf(inner);

            if(declarator != null)
                edits.Touch(declarator.Identifier);
        }
    }
}