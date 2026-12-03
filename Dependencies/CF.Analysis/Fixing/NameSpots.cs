using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Finds the expression of a name where a place starts, in the text before a fix and in the text after it.
/// </summary>
internal static class NameSpots
{
    /// <summary>
    /// The expression of the name where a place starts, as written before the fix: the member access of a this-access place,
    /// and for any other place the simple name or keyword with the qualification written before it. Nothing when none starts there.
    /// </summary>
    /// <param name="root">The root of the original text.</param>
    /// <param name="start">Where the place starts.</param>
    public static SyntaxNode Before(SyntaxNode root, int start)
    {
        var token = TokenAt(root, start);

        if(token.IsKind(SyntaxKind.None))
            return null;

        if(token.IsKind(SyntaxKind.ThisKeyword))
            return ThisAccessOf(token);

        return Whole(token.Parent);
    }

    /// <summary>
    /// The simple name or the keyword that starts at the position of the fixed text. Nothing when none starts there.
    /// </summary>
    /// <param name="root">The root of the fixed text.</param>
    /// <param name="position">The position the expression started at in the original text, as it moved.</param>
    public static SyntaxNode After(SyntaxNode root, int position)
    {
        var token = TokenAt(root, position);

        if(token.IsKind(SyntaxKind.None))
            return null;

        return NameOrKeyword(token.Parent);
    }

    /// <summary>The simple name of an expression as it is written, without its qualification or type arguments.</summary>
    /// <param name="expression">The expression.</param>
    public static string WrittenNameOf(SyntaxNode expression)
    {
        if(expression is MemberAccessExpressionSyntax access)
            return WrittenNameOf(access.Name);

        if(expression is QualifiedNameSyntax qualified)
            return WrittenNameOf(qualified.Right);

        if(expression is AliasQualifiedNameSyntax aliased)
            return WrittenNameOf(aliased.Name);

        if(expression is SimpleNameSyntax name)
            return name.Identifier.Text;

        if(expression is PredefinedTypeSyntax predefined)
            return predefined.Keyword.Text;

        return expression.ToString();
    }

    /// <summary>
    /// The simple name or keyword with the qualification written before it: the whole of System.Int32 for the name Int32 in it.
    /// </summary>
    /// <param name="node">The simple name or the keyword.</param>
    public static SyntaxNode Whole(SyntaxNode node)
    {
        var whole = NameOrKeyword(node);

        if(whole == null)
            return null;

        while(IsRightPartOfQualification(whole))
        {
            whole = whole.Parent;
        }

        return whole;
    }

    private static SyntaxToken TokenAt(SyntaxNode root, int position)
    {
        if(position < 0 || position >= root.FullSpan.End)
            return default;

        var token = root.FindToken(position);

        if(token.SpanStart != position)
            return default;

        return token;
    }

    private static SyntaxNode ThisAccessOf(SyntaxToken token)
    {
        var expression = token.Parent;

        if(expression == null || !expression.IsKind(SyntaxKind.ThisExpression))
            return null;

        var access = expression.Parent as MemberAccessExpressionSyntax;

        if(access == null || access.Expression != expression)
            return null;

        return access;
    }

    private static SyntaxNode NameOrKeyword(SyntaxNode node)
    {
        if(node is SimpleNameSyntax || node is PredefinedTypeSyntax)
            return node;

        return null;
    }

    private static bool IsRightPartOfQualification(SyntaxNode node)
    {
        var parent = node.Parent;

        if(parent is QualifiedNameSyntax qualified)
            return qualified.Right == node;

        if(parent is AliasQualifiedNameSyntax aliased)
            return aliased.Name == node;

        if(parent is MemberAccessExpressionSyntax access)
            return access.IsKind(SyntaxKind.SimpleMemberAccessExpression) && access.Name == node && !access.Expression.IsKind(SyntaxKind.ThisExpression);

        return false;
    }
}