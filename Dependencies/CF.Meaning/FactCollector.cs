using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Meaning;

/// <summary>
/// Turns one syntax tree and its semantic model into facts: what each declaration is and what each name, and each thing
/// the compiler resolved without a name, refers to; and what the compiler knows of the constructs the syntax reader finds.
/// </summary>
internal static class FactCollector
{
    public static IReadOnlyList<string> Collect(SemanticModel model, CancellationToken cancellation)
    {
        var facts = new List<string>();
        var uses = new UseFactWriter(model, cancellation);
        var resolved = new ResolvedUses(model, uses, cancellation);
        var constants = new ConstFactWriter(model, cancellation);

        foreach(var node in model.SyntaxTree.GetRoot(cancellation).DescendantNodes())
        {
            var declaration = DeclarationFactWriter.Write(model, node, cancellation);

            if(declaration != null)
                facts.Add(declaration);

            if(node is SimpleNameSyntax name)
            {
                uses.Add(name);
                constants.Add(name);
            }

            if(node is PredefinedTypeSyntax type)
                uses.Add(type);

            if(node is TupleTypeSyntax tuple)
                uses.Add(tuple);

            if(node is SwitchStatementSyntax statement)
                facts.Add(SwitchFactWriter.Write(model, statement, cancellation));

            AddConstructFacts(model, node, constants, facts, cancellation);
            resolved.Add(node);
        }

        facts.AddRange(uses.ToFacts());
        facts.AddRange(constants.ToFacts());
        return facts;
    }

    private static void AddConstructFacts(SemanticModel model, SyntaxNode node, ConstFactWriter constants, List<string> facts, CancellationToken cancellation)
    {
        var fact = (string)null;

        if(node is BinaryExpressionSyntax comparison)
            fact = ConstructFactWriter.WriteNullComparison(model, comparison, cancellation);

        if(node is MemberAccessExpressionSyntax access)
            fact = ConstructFactWriter.WriteThisAccess(model, access, cancellation);

        if(node is FieldDeclarationSyntax field)
            fact = constants.WriteDeclaration(field);

        if(fact != null)
            facts.Add(fact);
    }
}