using System.Collections.Generic;
using CF.Analysis.Reader;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes a comparison of a nullable value with null as its plain form: <c>x == null</c> becomes <c>!x.HasValue</c> and
/// <c>x != null</c> becomes <c>x.HasValue</c>, with null on either side. The value keeps its own text. Parentheses are written
/// around the value when it is not a name, a member access, a call, an element access or a parenthesised value, and around the
/// whole only where the comparison stands where a ! could not be put in front of it. The place is left alone when the value is
/// not a nullable value type or does not resolve, inside an expression tree, when an operator was written for the comparison,
/// and when a comment sits inside it.
/// </summary>
internal sealed class NullComparisonForm : IPlainForm, INameRewriting, IOwnNameProof
{
    private static string Open { get; } = "(";

    private static string Close { get; } = ")";

    private static string Not { get; } = "!";

    private static string Dot { get; } = ".";

    private static string HasValue { get; } = "HasValue";

    /// <inheritdoc />
    public string Kind { get; } = ConstructKinds.NullComparison;

    /// <inheritdoc />
    public WriteResult WriteWithout(Place place)
    {
        var spot = NullComparisonSpot.Read(place);

        if(!spot.IsOpen)
            return WriteResult.Refused(spot.Reason);

        var before = BeforeTheValue(spot);
        var after = AfterTheValue(spot);
        var edits = new List<TextEdit>();

        if(spot.IsOnTheLeft)
        {
            if(before.Length > 0)
                edits.Add(new TextEdit(spot.Comparison.SpanStart, 0, before));

            edits.Add(new TextEdit(spot.Operand.Span.End, spot.Comparison.Span.End - spot.Operand.Span.End, after));
        }
        else
        {
            edits.Add(new TextEdit(spot.Comparison.SpanStart, spot.Operand.SpanStart - spot.Comparison.SpanStart, before));
            edits.Add(new TextEdit(spot.Operand.Span.End, 0, after));
        }

        return WriteResult.Written(edits, TokensAdded(spot), TokensRemoved(spot), null);
    }

    /// <inheritdoc />
    public string CheckName(ProofInput input, TakenPlace place)
    {
        return NullComparisonProof.Check(input, place);
    }

    private static string BeforeTheValue(NullComparisonSpot spot)
    {
        var text = string.Empty;

        if(spot.NeedsOuterParentheses)
            text += Open;

        if(spot.MeansNoValue)
            text += Not;

        if(spot.NeedsInnerParentheses)
            text += Open;

        return text;
    }

    private static string AfterTheValue(NullComparisonSpot spot)
    {
        var text = string.Empty;

        if(spot.NeedsInnerParentheses)
            text += Close;

        text += Dot + HasValue;

        if(spot.NeedsOuterParentheses)
            text += Close;

        return text;
    }

    private static List<string> TokensAdded(NullComparisonSpot spot)
    {
        var tokens = new List<string>
        {
            Dot,
            HasValue
        };

        if(spot.MeansNoValue)
            tokens.Add(Not);

        if(spot.NeedsInnerParentheses)
            AddParentheses(tokens);

        if(spot.NeedsOuterParentheses)
            AddParentheses(tokens);

        return tokens;
    }

    private static void AddParentheses(List<string> tokens)
    {
        tokens.Add(Open);
        tokens.Add(Close);
    }

    private static List<string> TokensRemoved(NullComparisonSpot spot)
    {
        var nullSide = spot.IsOnTheLeft ? spot.Comparison.Right : spot.Comparison.Left;

        return new List<string>
        {
            spot.Comparison.OperatorToken.Text,
            nullSide.GetFirstToken().Text
        };
    }
}