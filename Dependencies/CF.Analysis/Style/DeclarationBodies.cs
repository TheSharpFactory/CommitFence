using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the methods, constructors, conversions, operators and local functions whose body is not in the form its check
/// asks for: IDE0021 to IDE0024 and IDE0061. A finalizer is left alone, as the SDK does.
/// </summary>
internal static class DeclarationBodies
{
    /// <summary>
    /// Checks one node by itself. What is declared inside its body is for a call of its own.
    /// </summary>
    /// <param name="node">Any node of the file.</param>
    /// <param name="context">The file it is in.</param>
    /// <param name="result">Where a body that is to change is added.</param>
    public static void Check(SyntaxNode node, BodyContext context, BodyResult result)
    {
        var option = OptionOf(node, context.Options);

        if(option == null)
            return;

        var body = BodyOf(node);

        if(BodyConversion.IsDue(node, body, option.Choice, context.Project))
            result.Add(option, BodyConversion.MatchAt(node, body, option));
    }

    // null for a check that is off and for any other kind of node
    private static StyleOption OptionOf(SyntaxNode node, BodyOptions options)
    {
        switch(node.Kind())
        {
            case SyntaxKind.MethodDeclaration:
                return options.Methods;

            case SyntaxKind.ConstructorDeclaration:
                return options.Constructors;

            case SyntaxKind.ConversionOperatorDeclaration:
                return options.Conversions;

            case SyntaxKind.OperatorDeclaration:
                return options.Operators;

            case SyntaxKind.LocalFunctionStatement:
                return options.LocalFunctions;

            default:
                return null;
        }
    }

    private static SyntaxNode BodyOf(SyntaxNode node)
    {
        if(node is LocalFunctionStatementSyntax function)
            return function.Body != null ? function.Body : function.ExpressionBody;

        var member = (BaseMethodDeclarationSyntax)node;

        return member.Body != null ? member.Body : member.ExpressionBody;
    }
}