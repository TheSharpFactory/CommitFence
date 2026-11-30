using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>
/// Where a use is written, as a position in the file.
/// </summary>
/// <remarks>
/// For a use that has no name of its own it is the token a reader would point at (the name of the called method or of
/// the member, the opening bracket of an index, the operator), and the start of the syntax otherwise.
/// </remarks>
internal static class UsePosition
{
    public static int Of(SyntaxNode syntax)
    {
        if(syntax is InvocationExpressionSyntax invocation)
            return NameOf(invocation.Expression).SpanStart;

        if(syntax is MemberAccessExpressionSyntax memberAccess)
            return memberAccess.Name.SpanStart;

        if(syntax is MemberBindingExpressionSyntax binding)
            return binding.Name.SpanStart;

        if(syntax is ElementAccessExpressionSyntax access)
            return access.ArgumentList.SpanStart;

        if(syntax is BinaryExpressionSyntax binary)
            return binary.OperatorToken.SpanStart;

        if(syntax is AssignmentExpressionSyntax assignment)
            return assignment.OperatorToken.SpanStart;

        return syntax.SpanStart;
    }

    private static SyntaxNode NameOf(ExpressionSyntax expression)
    {
        if(expression is MemberAccessExpressionSyntax access)
            return access.Name;

        if(expression is MemberBindingExpressionSyntax binding)
            return binding.Name;

        return expression;
    }
}