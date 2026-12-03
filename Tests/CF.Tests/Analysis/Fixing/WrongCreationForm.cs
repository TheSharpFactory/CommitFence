using System.Collections.Generic;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A plain form written for a test: it writes every new() as the creation of another type, Other, declaring the tokens it adds
/// exactly, and leaves the proof of the creation to prove it.
/// </summary>
internal sealed class WrongCreationForm : IPlainForm, INameRewriting, IOwnNameProof
{
    public string Kind { get; } = "target-typed-new";

    public WriteResult WriteWithout(Place place)
    {
        var creation = (ImplicitObjectCreationExpressionSyntax)place.Node;
        var edits = new List<TextEdit>
        {
            new TextEdit(creation.NewKeyword.Span.End, 0, " Other")
        };

        return WriteResult.Written(edits, new List<string> { "Other" }, new List<string>(), null);
    }

    public string CheckName(ProofInput input, TakenPlace place)
    {
        return CreationProof.Check(input, place);
    }
}