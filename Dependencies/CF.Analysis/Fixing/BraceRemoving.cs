using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Takes the braces off the body of an if or a loop when the body is exactly one statement that can stand alone, keeps every
/// comment where it was, and leaves every else with the if it had.
/// </summary>
internal sealed class BraceRemoving
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    private static IReadOnlyList<string> BraceTokens { get; } = new List<string> { "{", "}" };

    private readonly BracedBody _body;
    private readonly FileLayout _layout;

    public BraceRemoving(Place place, BracedBody body)
    {
        _body = body;
        _layout = new FileLayout(place.Node.SyntaxTree);
    }

    /// <summary>Writes the removal: the changes, with the two tokens declared as removed; or the reason the braces stay.</summary>
    public WriteResult Write()
    {
        var block = (BlockSyntax)_body.Body;
        var reason = ReasonToStay(block);

        if(reason != null)
            return WriteResult.Refused(reason);

        var edits = new List<TextEdit>
        {
            RemovalOf(block.OpenBraceToken),
            RemovalOf(block.CloseBraceToken)
        };

        return WriteResult.Written(edits, NoTokens, BraceTokens, null);
    }

    private string ReasonToStay(BlockSyntax block)
    {
        if(block.Statements.Count != 1)
            return WriterReasons.BodyIsNotOneStatement();

        var only = block.Statements[0];

        if(only is LocalDeclarationStatementSyntax)
            return WriterReasons.BracesCannotBeTakenAway(WriterReasons.BodyIsDeclaration());

        if(only is LabeledStatementSyntax)
            return WriterReasons.BracesCannotBeTakenAway(WriterReasons.BodyIsLabeled());

        if(only is LocalFunctionStatementSyntax)
            return WriterReasons.BracesCannotBeTakenAway(WriterReasons.BodyIsLocalFunction());

        if(_body.IsElse && only is IfStatementSyntax)
            return WriterReasons.BracesCannotBeTakenAway(WriterReasons.BodyIsIfInElse());

        if(ElseOwnership.EndsInIfWithoutElse(only) && ElseFollowsTheBody())
            return WriterReasons.BracesCannotBeTakenAway(WriterReasons.ElseWouldChangeOwner());

        if(HasComment(block.OpenBraceToken) || HasComment(block.CloseBraceToken))
            return WriterReasons.BracesCannotBeTakenAway(WriterReasons.CommentBesideBraces());

        return null;
    }

    // An else that follows the owner, or for the body of an else, the one that follows the whole if statement.
    private bool ElseFollowsTheBody()
    {
        if(_body.IsElse)
            return ElseOwnership.ElseFollowsAfter(_body.Owner);

        return ElseOwnership.ElseFollows(_body.Owner);
    }

    // A brace alone on its line takes the line with it; a brace beside other tokens takes the white space on its one side.
    private TextEdit RemovalOf(SyntaxToken brace)
    {
        var line = _layout.LineOf(brace.SpanStart);
        var startsLine = _layout.IsBlank(line.Start, brace.SpanStart);
        var endsLine = _layout.IsBlank(brace.Span.End, line.End);

        if(startsLine && endsLine)
            return new TextEdit(line.Start, line.EndIncludingLineBreak - line.Start, string.Empty);

        if(!startsLine)
        {
            var start = _layout.BackOverBlanks(brace.SpanStart, line.Start);

            return new TextEdit(start, brace.Span.End - start, SpaceToSeparateTokens(brace, start, brace.Span.End));
        }

        var end = _layout.ForwardOverBlanks(brace.Span.End, line.End);

        return new TextEdit(brace.SpanStart, end - brace.SpanStart, SpaceToSeparateTokens(brace, brace.SpanStart, end));
    }

    private static string SpaceToSeparateTokens(SyntaxToken brace, int start, int end)
    {
        var previous = brace.GetPreviousToken();
        var next = brace.GetNextToken();

        if(previous.IsKind(SyntaxKind.None) || next.IsKind(SyntaxKind.None) || previous.Span.End != start || next.SpanStart != end)
            return string.Empty;

        var joined = SyntaxFactory.ParseToken(previous.Text + next.Text);

        return joined.SpanStart == 0 && joined.Span.Length == previous.Span.Length ? string.Empty : " ";
    }

    private static bool HasComment(SyntaxToken token)
    {
        return HasComment(token.LeadingTrivia) || HasComment(token.TrailingTrivia);
    }

    private static bool IsComment(SyntaxTrivia piece)
    {
        return piece.IsKind(SyntaxKind.SingleLineCommentTrivia) || piece.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || piece.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || piece.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }

    private static bool HasComment(SyntaxTriviaList trivia)
    {
        foreach(var piece in trivia)
        {
            if(IsComment(piece))
                return true;
        }

        return false;
    }
}