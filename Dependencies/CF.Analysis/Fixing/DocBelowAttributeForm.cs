using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes the documentation comment of a member above its attributes: the comment that sits between the attributes and the
/// declaration moves above the first attribute, its lines unchanged.
/// </summary>
internal sealed class DocBelowAttributeForm : IPlainForm
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    /// <inheritdoc />
    public string Kind { get; } = ConstructKinds.DocBelowAttribute;

    /// <inheritdoc />
    public WriteResult WriteWithout(Place place)
    {
        var list = place.Node as AttributeListSyntax;
        var member = list == null ? null : list.Parent as MemberDeclarationSyntax;

        if(member == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        var holder = list.CloseBracketToken.GetNextToken();
        var first = member.AttributeLists[0].GetFirstToken();
        var reason = ReasonToStay(first, holder);

        if(reason != null)
            return WriteResult.Refused(reason);

        return Move(new FileLayout(list.SyntaxTree), first, DocOf(holder));
    }

    // The documentation comments among the leading trivia of a token.
    private static List<SyntaxTrivia> DocsOf(SyntaxToken token)
    {
        var docs = new List<SyntaxTrivia>();

        foreach(var piece in token.LeadingTrivia)
        {
            if(IsDoc(piece))
                docs.Add(piece);
        }

        return docs;
    }

    private static SyntaxTrivia DocOf(SyntaxToken holder)
    {
        return DocsOf(holder)[0];
    }

    private static bool IsDoc(SyntaxTrivia piece)
    {
        return piece.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || piece.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }

    private static string ReasonToStay(SyntaxToken first, SyntaxToken holder)
    {
        var docs = DocsOf(holder);

        if(docs.Count == 0)
            return RunReasons.NotFoundAgain();

        if(docs.Count > 1)
            return WriterReasons.MoreThanOneDoc();

        if(docs[0].IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
            return WriterReasons.DocIsWrittenWithStars();

        if(DocsOf(first).Count > 0)
            return WriterReasons.DocAlreadyAbove();

        if(!OnlyWhiteSpaceBetween(first, holder))
            return WriterReasons.SomethingBetweenDocAndAttributes();

        return null;
    }

    // From the first attribute to the token that holds the comment, only white space and the comment itself.
    private static bool OnlyWhiteSpaceBetween(SyntaxToken first, SyntaxToken holder)
    {
        for(var token = first; ; token = token.GetNextToken())
        {
            if(token != first && !OnlyWhiteSpace(token.LeadingTrivia, token == holder))
                return false;

            if(token == holder)
                return true;

            if(!OnlyWhiteSpace(token.TrailingTrivia, false))
                return false;
        }
    }

    private static bool OnlyWhiteSpace(SyntaxTriviaList trivia, bool allowDoc)
    {
        foreach(var piece in trivia)
        {
            if(piece.IsKind(SyntaxKind.WhitespaceTrivia) || piece.IsKind(SyntaxKind.EndOfLineTrivia))
                continue;

            if(allowDoc && IsDoc(piece))
                continue;

            return false;
        }

        return true;
    }

    // The comment goes to the line the first attribute is on, and its own lines go.
    private static WriteResult Move(FileLayout layout, SyntaxToken first, SyntaxTrivia doc)
    {
        var text = doc.SyntaxTree.GetText();
        var contentEnd = ContentEnd(text, doc);
        var firstLine = layout.LineOf(doc.FullSpan.Start);
        var lastLine = layout.LineOf(contentEnd - 1);
        var attributeLine = layout.LineOf(first.SpanStart);

        if(!layout.IsBlank(attributeLine.Start, first.SpanStart))
            return WriteResult.Refused(WriterReasons.AttributeDoesNotStartItsLine());

        if(!layout.IsBlank(firstLine.Start, doc.FullSpan.Start) || !layout.IsBlank(contentEnd, lastLine.End))
            return WriteResult.Refused(WriterReasons.DocHasCompany());

        var ending = layout.EndingAfter(attributeLine.Start > 0 ? attributeLine.Start - 1 : 0);
        var comment = text.ToString(TextSpan.FromBounds(doc.FullSpan.Start, contentEnd));
        var edits = new List<TextEdit>
        {
            new TextEdit(attributeLine.Start, 0, layout.IndentOf(first.SpanStart) + comment + ending),
            new TextEdit(firstLine.Start, lastLine.EndIncludingLineBreak - firstLine.Start, string.Empty)
        };

        return WriteResult.Written(edits, NoTokens, NoTokens, null);
    }

    // Where the comment ends, not counting the line break that ends its last line. The full span starts at the slashes.
    private static int ContentEnd(SourceText text, SyntaxTrivia doc)
    {
        var end = doc.FullSpan.End;

        while(end > doc.FullSpan.Start + 1 && (text[end - 1] == '\r' || text[end - 1] == '\n'))
        {
            end--;
        }

        return end;
    }
}