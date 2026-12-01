using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Looks at the places that use a loop counter for the ones where the name is more than a name: where the text of the name is
/// part of what the program gets or shows, so renaming the counter would change the program.
/// </summary>
internal static class CounterUses
{
    private static string NameofName { get; } = "nameof";

    private static string CallerArgumentName { get; } = "CallerArgumentExpressionAttribute";

    /// <summary>
    /// The reason the name of the counter cannot change, in plain words; nothing when every use only reads or writes the counter.
    /// </summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="loop">The loop.</param>
    /// <param name="uses">The names in the loop that bind to the counter.</param>
    public static string Reason(SemanticModel model, ForStatementSyntax loop, IReadOnlyList<IdentifierNameSyntax> uses)
    {
        foreach(var use in uses)
        {
            if(IsInsideNameof(model, use, loop))
                return NameReasons.CounterNamedInsideNameof();
        }

        foreach(var use in uses)
        {
            if(ExpressionTrees.IsInside(model, use))
                return NameReasons.CounterInExpressionTree();

            if(GivesItsNameToAMember(use))
                return NameReasons.CounterNamesAMember();

            if(IsPassedWhereTheTextIsKept(model, use, loop))
                return NameReasons.CounterTextIsKept();
        }

        return null;
    }

    private static bool IsInsideNameof(SemanticModel model, SyntaxNode use, SyntaxNode loop)
    {
        foreach(var ancestor in use.Ancestors())
        {
            if(ancestor == loop)
                return false;

            if(ancestor is InvocationExpressionSyntax call && call.Expression is IdentifierNameSyntax name && string.CompareOrdinal(name.Identifier.Text, NameofName) == 0 && model.GetConstantValue(call).HasValue)
                return true;
        }

        return false;
    }

    // A member of an anonymous type or an element of a tuple is named after the name that gives it its value when nothing else does.
    private static bool GivesItsNameToAMember(IdentifierNameSyntax use)
    {
        if(use.Parent is AnonymousObjectMemberDeclaratorSyntax member && member.NameEquals == null)
            return true;

        return use.Parent is ArgumentSyntax argument && argument.NameColon == null && argument.Parent is TupleExpressionSyntax;
    }

    // A parameter marked to receive the text of the argument written for it.
    private static bool IsPassedWhereTheTextIsKept(SemanticModel model, SyntaxNode use, SyntaxNode loop)
    {
        foreach(var ancestor in use.Ancestors())
        {
            if(ancestor == loop)
                return false;

            if(ancestor is ArgumentSyntax argument && argument.Parent is BaseArgumentListSyntax && KeepsTheText(model, argument.Parent.Parent))
                return true;
        }

        return false;
    }

    private static bool KeepsTheText(SemanticModel model, SyntaxNode call)
    {
        if(call == null || !(model.GetSymbolInfo(call).Symbol is IMethodSymbol method))
            return false;

        foreach(var parameter in method.Parameters)
        {
            foreach(var attribute in parameter.GetAttributes())
            {
                if(attribute.AttributeClass != null && string.CompareOrdinal(attribute.AttributeClass.Name, CallerArgumentName) == 0)
                    return true;
            }
        }

        return false;
    }
}