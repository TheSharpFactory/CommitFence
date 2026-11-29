using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// The properties of a loop statement: for, foreach, while or do.
/// </summary>
internal static class LoopProperties
{
    /// <summary>Reads the properties of one loop statement.</summary>
    public static IReadOnlyList<Property> Create(StatementSyntax node, SourceLines lines)
    {
        var forNode = node as ForStatementSyntax;
        var firstVariable = FirstDeclaredVariable(forNode);

        return new PropertyList()
            .Syntax(LoopType.Kind, KindOf(node))
            .Syntax(CSharpNames.Braces, BodyOf(node) is BlockSyntax)
            .Syntax(LoopType.Counter, firstVariable == null ? string.Empty : firstVariable.Identifier.ValueText)
            .Syntax(LoopType.StartsAtZero, IsZeroLiteral(firstVariable))
            .Syntax(LoopType.ForDepth, ForDepthOf(node))
            .Syntax(CSharpNames.Lines, lines.LineCount(node))
            .ToList();
    }

    private static string KindOf(StatementSyntax node)
    {
        if(node is ForStatementSyntax)
            return "for";

        if(node is CommonForEachStatementSyntax)
            return "foreach";

        return node is WhileStatementSyntax ? "while" : "do";
    }

    private static StatementSyntax BodyOf(StatementSyntax node)
    {
        if(node is ForStatementSyntax forNode)
            return forNode.Statement;

        if(node is CommonForEachStatementSyntax foreachNode)
            return foreachNode.Statement;

        if(node is WhileStatementSyntax whileNode)
            return whileNode.Statement;

        return ((DoStatementSyntax)node).Statement;
    }

    private static VariableDeclaratorSyntax FirstDeclaredVariable(ForStatementSyntax node)
    {
        if(node == null || node.Declaration == null || node.Declaration.Variables.Count == 0)
            return null;

        return node.Declaration.Variables[0];
    }

    private static bool IsZeroLiteral(VariableDeclaratorSyntax variable)
    {
        if(variable == null || variable.Initializer == null)
            return false;

        var literal = variable.Initializer.Value as LiteralExpressionSyntax;

        if(literal == null || !literal.IsKind(SyntaxKind.NumericLiteralExpression))
            return false;

        return (literal.Token.Value is int intValue && intValue == 0)
            || (literal.Token.Value is long longValue && longValue == 0);
    }

    private static int ForDepthOf(SyntaxNode node)
    {
        var depth = 0;

        for(var current = node.Parent; current != null; current = current.Parent)
        {
            if(current is AnonymousFunctionExpressionSyntax || current is LocalFunctionStatementSyntax || current is MemberDeclarationSyntax || current is AccessorDeclarationSyntax)
                break;

            if(current is ForStatementSyntax outerFor && FirstDeclaredVariable(outerFor) != null)
                depth++;
        }

        return depth;
    }
}