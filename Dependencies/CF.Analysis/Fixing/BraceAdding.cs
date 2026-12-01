using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// Wraps the body of an if or a loop in braces, laid out as the file lays out its own: the indentation of the line the place
/// is on, the line ending of the line a new line follows, and the brace where the file's first braced block has it.
/// </summary>
internal sealed class BraceAdding
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    private static IReadOnlyList<string> BraceTokens { get; } = new List<string> { "{", "}" };

    private readonly BracedBody _body;
    private readonly FileLayout _layout;
    private readonly string _indent;

    public BraceAdding(Place place, BracedBody body)
    {
        _body = body;
        _layout = new FileLayout(place.Node.SyntaxTree);
        _indent = _layout.IndentOf(body.Owner.GetFirstToken().SpanStart);
    }

    /// <summary>Writes the braces: the changes, with the two tokens declared as added.</summary>
    public WriteResult Write()
    {
        var first = _body.Body.GetFirstToken();
        var last = _body.Body.GetLastToken();
        var edits = new List<TextEdit>();

        if(!TryOpening(first, edits) || !TryClosing(last, edits))
        {
            edits.Clear();
            AddCompact(first, last, edits);
        }

        return WriteResult.Written(edits, BraceTokens, NoTokens, null);
    }

    // The opening brace: on a line of its own above a body that stands on its own line, or at the end of the header line.
    private bool TryOpening(SyntaxToken first, List<TextEdit> edits)
    {
        var header = _body.HeaderEnd;
        var start = first.FullSpan.Start;

        if(_layout.IsLineStart(start))
        {
            AddOpeningAboveBody(start, edits);

            return true;
        }

        if(!_layout.IsBlank(header.Span.End, first.SpanStart))
            return false;

        var ending = _layout.EndingAfter(header.SpanStart);
        var step = _layout.StepFrom(_indent, first.SpanStart);
        var brace = _layout.BraceOnOwnLine() ? ending + _indent + "{" : " {";

        edits.Add(new TextEdit(header.Span.End, first.SpanStart - header.Span.End, brace + ending + _indent + step));

        return true;
    }

    private void AddOpeningAboveBody(int bodyLineStart, List<TextEdit> edits)
    {
        if(_layout.BraceOnOwnLine())
        {
            edits.Add(new TextEdit(bodyLineStart, 0, _indent + "{" + _layout.EndingAfter(bodyLineStart - 1)));
        }
        else
        {
            edits.Add(new TextEdit(_body.HeaderEnd.Span.End, 0, " {"));
        }
    }

    // The closing brace: on a line of its own under the body; what follows the body on its line goes to the next line.
    private bool TryClosing(SyntaxToken last, List<TextEdit> edits)
    {
        var lineBreak = LineBreakOf(last.TrailingTrivia);

        if(lineBreak != null)
        {
            edits.Add(new TextEdit(last.FullSpan.End, 0, _indent + "}" + lineBreak));

            return true;
        }

        var next = last.GetNextToken(true);
        var ending = _layout.EndingAfter(last.Span.End);

        if(next.IsKind(SyntaxKind.EndOfFileToken))
        {
            edits.Add(new TextEdit(last.FullSpan.End, 0, ending + _indent + "}"));

            return true;
        }

        if(!_layout.IsBlank(last.Span.End, next.SpanStart))
            return false;

        edits.Add(new TextEdit(last.Span.End, next.SpanStart - last.Span.End, ending + _indent + "}" + ending + _indent));

        return true;
    }

    // When a comment sits where a line would have to be cut, the braces go on the line of the body, beside it.
    private static void AddCompact(SyntaxToken first, SyntaxToken last, List<TextEdit> edits)
    {
        edits.Add(new TextEdit(first.SpanStart, 0, "{ "));
        edits.Add(new TextEdit(last.Span.End, 0, " }"));
    }

    private static string LineBreakOf(SyntaxTriviaList trivia)
    {
        foreach(var piece in trivia)
        {
            if(piece.IsKind(SyntaxKind.EndOfLineTrivia))
                return piece.ToString();
        }

        return null;
    }
}