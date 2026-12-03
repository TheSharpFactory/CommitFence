using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes the attribute list of a type or a member alone on its line: the attribute stays, and what follows it on the same
/// line goes to the next line, with the indentation of the attribute.
/// </summary>
internal sealed class InlineAttributeForm : IPlainForm
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    /// <inheritdoc />
    public string Kind { get; } = ConstructKinds.InlineAttribute;

    /// <inheritdoc />
    public WriteResult WriteWithout(Place place)
    {
        var list = place.Node as AttributeListSyntax;

        if(list == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        if(!(list.Parent is MemberDeclarationSyntax) || IsOfReturnValue(list))
            return WriteResult.Refused(WriterReasons.AttributeIsNotOfATypeOrMember());

        var layout = new FileLayout(list.SyntaxTree);
        var first = list.GetFirstToken();
        var next = list.CloseBracketToken.GetNextToken();

        if(!layout.IsBlank(layout.LineOf(first.SpanStart).Start, first.SpanStart))
            return WriteResult.Refused(WriterReasons.AttributeDoesNotStartItsLine());

        if(!layout.IsBlank(list.CloseBracketToken.Span.End, next.SpanStart))
            return WriteResult.Refused(WriterReasons.CommentBesideAttribute());

        var end = list.CloseBracketToken.Span.End;
        var edits = new List<TextEdit>
        {
            new TextEdit(end, next.SpanStart - end, layout.EndingAfter(end) + layout.IndentOf(first.SpanStart))
        };

        return WriteResult.Written(edits, NoTokens, NoTokens, null);
    }

    private static bool IsOfReturnValue(AttributeListSyntax list)
    {
        return list.Target != null && list.Target.Identifier.IsKind(SyntaxKind.ReturnKeyword);
    }
}