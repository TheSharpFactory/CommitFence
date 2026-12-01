using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes a member reached through this as its plain form: <c>this.x</c> becomes <c>x</c>. The tokens this and the dot go,
/// and nothing else. The place is left alone when the member does not resolve, when the name alone would mean something else
/// there, when this is not followed by a member name, and when a comment sits among the three.
/// </summary>
internal sealed class ThisAccessForm : IPlainForm, INameRewriting
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    private static IReadOnlyList<string> RemovedTokens { get; } = new List<string>
    {
        "this",
        "."
    };

    /// <inheritdoc />
    public string Kind { get; } = ConstructKinds.ThisAccess;

    /// <inheritdoc />
    public WriteResult WriteWithout(Place place)
    {
        var access = place.Node as MemberAccessExpressionSyntax;

        if(access == null || !access.IsKind(SyntaxKind.SimpleMemberAccessExpression) || !access.Expression.IsKind(SyntaxKind.ThisExpression))
            return WriteResult.Refused(NameReasons.ThisHasNoMemberName());

        if(!IsOnlyWhiteSpace(access))
            return WriteResult.Refused(NameReasons.CommentInThisAccess());

        var name = access.Name.Identifier.Text;
        var member = SymbolIdentity.BoundTo(place.Model, access);

        if(member == null)
            return WriteResult.Refused(NameReasons.CannotBeResolved(name));

        var hidden = ThisAccessHiding.ReasonAlone(place.Model, access, member);

        if(hidden != null)
            return WriteResult.Refused(hidden);

        var edits = new List<TextEdit>
        {
            new TextEdit(access.SpanStart, access.Name.SpanStart - access.SpanStart, string.Empty)
        };

        return WriteResult.Written(edits, NoTokens, RemovedTokens, null);
    }

    // Between this, the dot and the name there is nothing but white space and line endings.
    private static bool IsOnlyWhiteSpace(MemberAccessExpressionSyntax access)
    {
        var thisToken = access.Expression.GetLastToken();

        return IsBlank(thisToken.TrailingTrivia)
            && IsBlank(access.OperatorToken.LeadingTrivia)
            && IsBlank(access.OperatorToken.TrailingTrivia)
            && IsBlank(access.Name.GetFirstToken().LeadingTrivia);
    }

    private static bool IsBlank(SyntaxTriviaList trivia)
    {
        foreach(var piece in trivia)
        {
            if(!piece.IsKind(SyntaxKind.WhitespaceTrivia) && !piece.IsKind(SyntaxKind.EndOfLineTrivia))
                return false;
        }

        return true;
    }
}