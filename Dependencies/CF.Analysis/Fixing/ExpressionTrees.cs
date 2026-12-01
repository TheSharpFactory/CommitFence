using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells whether code is part of an expression tree: a lambda the compiler turns into one, or a query over a queryable source.
/// A tree is read by a provider that tells a comparison with null from a call of HasValue, and a captured name shows in its text,
/// so what is written inside one is not rewritten.
/// </summary>
internal static class ExpressionTrees
{
    private static string TreeNamespace { get; } = "System.Linq.Expressions";

    private static string QueryNamespace { get; } = "System.Linq";

    private static string QueryableName { get; } = "IQueryable";

    /// <summary>Whether the node is inside a lambda that becomes an expression tree, or a query over a queryable source.</summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="node">The node.</param>
    public static bool IsInside(SemanticModel model, SyntaxNode node)
    {
        foreach(var ancestor in node.Ancestors())
        {
            if(ancestor is LambdaExpressionSyntax lambda && IsTree(model.GetTypeInfo(lambda).ConvertedType))
                return true;

            if(ancestor is QueryExpressionSyntax query && IsOverQueryable(model, query))
                return true;
        }

        return false;
    }

    private static bool IsTree(ITypeSymbol type)
    {
        if(type == null || type.ContainingNamespace == null)
            return false;

        return string.CompareOrdinal(type.ContainingNamespace.ToDisplayString(), TreeNamespace) == 0;
    }

    private static bool IsOverQueryable(SemanticModel model, QueryExpressionSyntax query)
    {
        if(IsQueryable(model.GetTypeInfo(query.FromClause.Expression).Type))
            return true;

        foreach(var clause in query.Body.Clauses)
        {
            if(clause is JoinClauseSyntax join && IsQueryable(model.GetTypeInfo(join.InExpression).Type))
                return true;

            if(clause is FromClauseSyntax from && IsQueryable(model.GetTypeInfo(from.Expression).Type))
                return true;
        }

        return false;
    }

    private static bool IsQueryable(ITypeSymbol type)
    {
        if(type == null)
            return false;

        if(IsQueryableInterface(type))
            return true;

        foreach(var implemented in type.AllInterfaces)
        {
            if(IsQueryableInterface(implemented))
                return true;
        }

        return false;
    }

    private static bool IsQueryableInterface(ITypeSymbol type)
    {
        return string.CompareOrdinal(type.Name, QueryableName) == 0
            && type.ContainingNamespace != null
            && string.CompareOrdinal(type.ContainingNamespace.ToDisplayString(), QueryNamespace) == 0;
    }
}