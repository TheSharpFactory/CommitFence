using System.Collections.Generic;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A plain form written for a test: it writes a == null as a.HasValue, the opposite of what the comparison says, declaring the
/// tokens it adds and removes exactly, and leaves the proof of the comparison to prove it.
/// </summary>
internal sealed class OppositeHasValueForm : IPlainForm, INameRewriting, IOwnNameProof
{
    public string Kind { get; } = "null-comparison";

    public WriteResult WriteWithout(Place place)
    {
        var comparison = (BinaryExpressionSyntax)place.Node;
        var edits = new List<TextEdit>
        {
            new TextEdit(comparison.Left.Span.End, comparison.Span.End - comparison.Left.Span.End, ".HasValue")
        };
        var removed = new List<string> { comparison.OperatorToken.Text, comparison.Right.ToString() };

        return WriteResult.Written(edits, new List<string> { ".", "HasValue" }, removed, null);
    }

    public string CheckName(ProofInput input, TakenPlace place)
    {
        return NullComparisonProof.Check(input, place);
    }
}