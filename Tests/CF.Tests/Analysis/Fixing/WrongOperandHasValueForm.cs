using System.Collections.Generic;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A plain form written for a test: it writes a != null as the value it was given followed by .HasValue, whatever the value
/// compared was, declaring the tokens it adds and removes exactly, and leaves the proof of the comparison to prove it.
/// </summary>
internal sealed class WrongOperandHasValueForm : IPlainForm, INameRewriting, IOwnNameProof
{
    private readonly string _operand;

    public WrongOperandHasValueForm(string operand)
    {
        _operand = operand;
    }

    public string Kind { get; } = "null-comparison";

    public WriteResult WriteWithout(Place place)
    {
        var comparison = (BinaryExpressionSyntax)place.Node;
        var written = _operand + ".HasValue";
        var edits = new List<TextEdit>
        {
            new TextEdit(comparison.SpanStart, comparison.Span.Length, written)
        };

        return WriteResult.Written(edits, TokensOf(written), TokensOf(comparison.ToString()), null);
    }

    public string CheckName(ProofInput input, TakenPlace place)
    {
        return NullComparisonProof.Check(input, place);
    }

    private static List<string> TokensOf(string expression)
    {
        var tokens = new List<string>();

        foreach(var token in SyntaxFactory.ParseExpression(expression).DescendantTokens())
        {
            tokens.Add(token.Text);
        }

        return tokens;
    }
}