using System;
using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

/// <summary>
/// The properties of a method.
/// </summary>
internal static class MethodProperties
{
    public static IReadOnlyList<Property> Create(MethodDeclarationSyntax node, SourceLines lines)
    {
        var containingType = DeclarationFacts.ContainingType(node);

        return new PropertyList()
            .Syntax(CSharpNames.Name, node.Identifier.ValueText)
            .Syntax(CSharpNames.WrittenAccess, AccessRules.WrittenAccess(node.Modifiers))
            .Syntax(CSharpNames.Modifiers, DeclarationFacts.ModifierText(node.Modifiers))
            .Syntax(CSharpNames.IsOverride, DeclarationFacts.IsOverride(node.Modifiers))
            .Syntax(CSharpNames.IsPartial, node.Modifiers.Any(SyntaxKind.PartialKeyword))
            .Syntax(CSharpNames.HasBody, node.Body != null || node.ExpressionBody != null)
            .Syntax(CSharpNames.IsExplicitInterfaceImplementation, node.ExplicitInterfaceSpecifier != null)
            .Syntax(CSharpNames.ContainingType, DeclarationFacts.KindOfType(containingType))
            .Syntax(CSharpNames.ContainingTypeName, containingType == null ? string.Empty : containingType.Identifier.ValueText)
            .Syntax(CSharpNames.ContainingTypeWrittenAccess, ContainingTypeWrittenAccess(containingType))
            .Syntax(CSharpNames.ParameterCount, node.ParameterList.Parameters.Count)
            .Syntax(CSharpNames.NestingDepth, node.Body == null ? 0 : NestingDepth(node.Body, 0))
            .Syntax(CSharpNames.Statements, CountStatements(node))
            .Syntax(CSharpNames.Lines, lines.LineCount(node))
            .Syntax(CSharpNames.FitsOnOneLine, lines.FitsOnOneLine(node))
            .Syntax(CSharpNames.DocumentationPresent, DeclarationFacts.HasDocumentation(node))
            .Syntax(DocumentationCompleteness.PropertyName, DocumentationCompleteness.IsComplete(node))
            .Syntax(CSharpNames.Attributes, DeclarationFacts.AttributeNames(node.AttributeLists))
            .ToList();
    }

    private static int NestingDepth(SyntaxNode node, int depth)
    {
        if(node is LocalFunctionStatementSyntax)
            return depth;

        if(HoldsNestedStatements(node))
            depth++;

        var deepest = depth;

        foreach(var child in node.ChildNodes())
        {
            if(child is StatementSyntax || child is ElseClauseSyntax || child is SwitchSectionSyntax || child is CatchClauseSyntax || child is FinallyClauseSyntax)
                deepest = Math.Max(deepest, NestingDepth(child, depth));
        }

        return deepest;
    }

    private static bool HoldsNestedStatements(SyntaxNode node)
    {
        if(node is IfStatementSyntax ifStatement)
            return !(ifStatement.Parent is ElseClauseSyntax);

        return node is ForStatementSyntax
            || node is CommonForEachStatementSyntax
            || node is WhileStatementSyntax
            || node is DoStatementSyntax
            || node is SwitchStatementSyntax
            || node is TryStatementSyntax
            || node is UsingStatementSyntax
            || node is LockStatementSyntax
            || node is FixedStatementSyntax
            || node is CheckedStatementSyntax
            || node is UnsafeStatementSyntax;
    }

    private static string ContainingTypeWrittenAccess(TypeDeclarationSyntax containingType)
    {
        if(containingType == null)
            return CSharpNames.None;

        return AccessRules.WrittenAccess(containingType.Modifiers);
    }

    private static int CountStatements(MethodDeclarationSyntax node)
    {
        if(node.Body != null)
            return node.Body.Statements.Count;

        return node.ExpressionBody != null ? 1 : 0;
    }
}