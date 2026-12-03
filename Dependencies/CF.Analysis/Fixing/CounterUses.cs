using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CF.Analysis.Fixing;

/// <summary>
/// Looks at the places that use a loop counter for the ones where the name is more than a name: where the text of the name is
/// part of what the program gets or shows, so renaming the counter would change the program.
/// </summary>
internal static class CounterUses
{
    private static string NameofName { get; } = "nameof";

    private static string CallerArgumentName { get; } = "CallerArgumentExpressionAttribute";

    private static string CallerArgumentType { get; } = "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute";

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

    // Each ancestor can put the counter inside an argument whose full expression is captured.
    private static bool IsPassedWhereTheTextIsKept(SemanticModel model, SyntaxNode use, SyntaxNode loop)
    {
        var child = use;

        foreach(var ancestor in use.Ancestors())
        {
            if(ancestor == loop)
                return false;

            if(ancestor is ArgumentSyntax argument && ArgumentKeepsText(model, argument))
                return true;

            if(ancestor is MemberAccessExpressionSyntax access && access.Expression == child && ReceiverTextIsKept(model, access))
                return true;

            if(ancestor.IsKind(SyntaxKind.CollectionInitializerExpression) && child is ExpressionSyntax element && ElementTextIsKept(model, element, use))
                return true;

            child = ancestor;
        }

        return false;
    }

    private static bool ArgumentKeepsText(SemanticModel model, ArgumentSyntax argument)
    {
        if(!(argument.Parent is BaseArgumentListSyntax list) || list.Parent == null)
            return false;

        var symbol = model.GetSymbolInfo(list.Parent).Symbol;

        // Keep the existing conservative refusal for written arguments of ordinary calls.
        if(symbol is IMethodSymbol method)
            return KeepsTheText(method.Parameters, null);

        if(symbol is IPropertySymbol property && model.GetOperation(argument) is IArgumentOperation passed && passed.Parameter != null)
            return KeepsTheText(property.Parameters, passed.Parameter.Name);

        return false;
    }

    private static bool ReceiverTextIsKept(SemanticModel model, MemberAccessExpressionSyntax access)
    {
        if(!(access.Parent is InvocationExpressionSyntax call) || call.Expression != access)
            return false;

        if(!(model.GetSymbolInfo(call).Symbol is IMethodSymbol method) || method.ReducedFrom == null)
            return false;

        var parameters = method.ReducedFrom.Parameters;

        return KeepsTheText(parameters, parameters[0].Name);
    }

    private static bool ElementTextIsKept(SemanticModel model, ExpressionSyntax element, SyntaxNode use)
    {
        if(!(model.GetCollectionInitializerSymbolInfo(element).Symbol is IMethodSymbol add))
            return false;

        if(!(element is InitializerExpressionSyntax arguments) || !arguments.IsKind(SyntaxKind.ComplexElementInitializerExpression))
            return KeepsElementText(add, 0);

        for(var i = 0; i < arguments.Expressions.Count; i++)
        {
            if(arguments.Expressions[i].Span.Contains(use.Span))
                return KeepsElementText(add, i);
        }

        return false;
    }

    private static bool KeepsElementText(IMethodSymbol add, int index)
    {
        return index < add.Parameters.Length && KeepsTheText(add.Parameters, add.Parameters[index].Name);
    }

    private static bool KeepsTheText(ImmutableArray<IParameterSymbol> parameters, string capturedName)
    {
        foreach(var parameter in parameters)
        {
            foreach(var attribute in parameter.GetAttributes())
            {
                if(Captures(attribute, capturedName))
                    return true;
            }
        }

        return false;
    }

    private static bool Captures(AttributeData attribute, string capturedName)
    {
        if(attribute.AttributeClass == null)
            return false;

        if(capturedName == null)
            return string.CompareOrdinal(attribute.AttributeClass.Name, CallerArgumentName) == 0;

        return string.CompareOrdinal(attribute.AttributeClass.ToDisplayString(), CallerArgumentType) == 0
            && attribute.ConstructorArguments.Length == 1
            && attribute.ConstructorArguments[0].Value is string named
            && string.CompareOrdinal(named, capturedName) == 0;
    }
}