using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>
/// Turns one syntax tree and its semantic model into facts: what each declaration is and what each name, and each thing
/// the compiler resolved without a name, refers to; and what the compiler knows of the constructs the syntax reader finds.
/// </summary>
internal static class FactCollector
{
    public static IReadOnlyList<string> Collect(SemanticModel model, CancellationToken cancellation)
    {
        var facts = new List<string>();
        var collector = new UseCollector(model, cancellation);

        foreach(var node in model.SyntaxTree.GetRoot(cancellation).DescendantNodes())
        {
            var declaration = DeclarationFactWriter.Write(model, node, cancellation);

            if(declaration != null)
                facts.Add(declaration);

            if(node is SwitchStatementSyntax statement)
                AddIfAnswered(facts, SwitchFactWriter.Write(model, statement, cancellation));

            var construct = ReadConstructFact(model, node, collector.Constants, cancellation);

            if(construct != null)
                facts.Add(construct);

            collector.Take(node);
        }

        facts.AddRange(collector.Uses.ToFacts());
        facts.AddRange(collector.Constants.ToFacts());
        return facts;
    }

    // a name the compiler cannot resolve gives no fact
    private static void AddIfAnswered(List<string> facts, string fact)
    {
        if(fact != null)
            facts.Add(fact);
    }

    private static string ReadConstructFact(SemanticModel model, SyntaxNode node, ConstFactWriter constants, CancellationToken cancellation)
    {
        if(node is BinaryExpressionSyntax comparison)
            return ConstructFactWriter.WriteNullComparison(model, comparison, cancellation);

        if(node is MemberAccessExpressionSyntax access)
            return ConstructFactWriter.WriteThisAccess(model, access, cancellation);

        if(node is FieldDeclarationSyntax field)
            return constants.WriteDeclaration(field);

        return null;
    }
}