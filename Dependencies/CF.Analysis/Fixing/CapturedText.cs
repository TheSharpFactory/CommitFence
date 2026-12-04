using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// An expression whose text a called method can receive through a parameter marked CallerArgumentExpression, with the node that
/// passes it: an argument of a call, a creation or an indexer; an argument of an attribute that goes to a parameter of its
/// constructor; the receiver of an extension method, which its this parameter takes; an element of a collection initializer, which
/// its Add method takes. It is found from the syntax alone; the compiler is asked only which method the call binds to. The text is
/// kept when a parameter of that method marked CallerArgumentExpression names the parameter the expression is passed to, and the
/// call as written gives that marked parameter no argument of its own.
/// </summary>
internal sealed class CapturedText
{
    private static string CallerArgumentType { get; } = "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute";

    private CapturedText(SyntaxNode passer, ExpressionSyntax expression)
    {
        Passer = passer;
        Expression = expression;
    }

    /// <summary>
    /// The node that passes the expression: the argument, the argument of the attribute, the member access of the call, or the
    /// collection initializer.
    /// </summary>
    public SyntaxNode Passer { get; }

    /// <summary>The expression whose text the method can receive.</summary>
    public ExpressionSyntax Expression { get; }

    /// <summary>
    /// The expression the ancestor passes on the way up from a node, read from the syntax; nothing when it passes none there.
    /// </summary>
    /// <param name="ancestor">A node on the way up.</param>
    /// <param name="child">The node under the ancestor on the way up; nothing when the way starts at the ancestor.</param>
    /// <param name="inner">The span the way up started from.</param>
    public static CapturedText At(SyntaxNode ancestor, SyntaxNode child, TextSpan inner)
    {
        if(ancestor is ArgumentSyntax argument)
            return new CapturedText(argument, argument.Expression);

        if(ancestor is AttributeArgumentSyntax attributeArgument && attributeArgument.NameEquals == null)
            return new CapturedText(attributeArgument, attributeArgument.Expression);

        if(ancestor is MemberAccessExpressionSyntax access && access.Expression == child && access.Parent is InvocationExpressionSyntax call && call.Expression == access)
            return new CapturedText(access, access.Expression);

        if(ancestor.IsKind(SyntaxKind.CollectionInitializerExpression) && child is ExpressionSyntax element)
            return ElementAt(ancestor, element, inner);

        return null;
    }

    /// <summary>
    /// Whether the called method receives the text of the expression: true only when the call binds to one member, a parameter of
    /// it marked CallerArgumentExpression names the parameter the expression is passed to, and this call gives that marked
    /// parameter no argument.
    /// </summary>
    /// <param name="model">What the compiler says of the text the expression is in.</param>
    public bool IsKeptBy(SemanticModel model)
    {
        if(Passer is ArgumentSyntax argument)
            return IsArgumentKept(model, argument);

        if(Passer is AttributeArgumentSyntax attributeArgument)
            return IsAttributeArgumentKept(model, attributeArgument);

        if(Passer is MemberAccessExpressionSyntax access)
            return IsReceiverKept(model, (InvocationExpressionSyntax)access.Parent);

        return IsElementKept(model);
    }

    // An element of a collection initializer is one argument of Add; an element written in braces gives Add several arguments.
    private static CapturedText ElementAt(SyntaxNode initializer, ExpressionSyntax element, TextSpan inner)
    {
        if(!(element is InitializerExpressionSyntax arguments) || !arguments.IsKind(SyntaxKind.ComplexElementInitializerExpression))
            return new CapturedText(initializer, element);

        foreach(var expression in arguments.Expressions)
        {
            if(expression.Span.Contains(inner))
                return new CapturedText(initializer, expression);
        }

        return null;
    }

    private static bool IsArgumentKept(SemanticModel model, ArgumentSyntax argument)
    {
        if(!(argument.Parent is BaseArgumentListSyntax list) || list.Parent == null)
            return false;

        var parameters = ParametersOf(model.GetSymbolInfo(list.Parent).Symbol);
        var passedTo = ParameterOf(argument.NameColon, list.Arguments.IndexOf(argument), parameters);

        return KeepsTheText(parameters, passedTo, Given(NamesOf(list), parameters));
    }

    // An argument of an attribute goes to a parameter of the constructor the attribute binds to; one that sets a property or a field
    // of the attribute goes to none, and comes after those that do.
    private static bool IsAttributeArgumentKept(SemanticModel model, AttributeArgumentSyntax argument)
    {
        if(!(argument.Parent is AttributeArgumentListSyntax list) || !(list.Parent is AttributeSyntax attribute))
            return false;

        if(!(model.GetSymbolInfo(attribute).Symbol is IMethodSymbol constructor))
            return false;

        var parameters = constructor.Parameters;
        var passedTo = ParameterOf(argument.NameColon, list.Arguments.IndexOf(argument), parameters);

        return KeepsTheText(parameters, passedTo, Given(NamesOf(list), parameters));
    }

    private static ImmutableArray<IParameterSymbol> ParametersOf(ISymbol called)
    {
        if(called is IMethodSymbol method)
            return method.Parameters;

        if(called is IPropertySymbol property)
            return property.Parameters;

        return ImmutableArray<IParameterSymbol>.Empty;
    }

    // The receiver of an extension method is its this parameter; the arguments of the call go to the parameters after it.
    private static bool IsReceiverKept(SemanticModel model, InvocationExpressionSyntax call)
    {
        if(!(model.GetSymbolInfo(call).Symbol is IMethodSymbol method) || method.ReducedFrom == null)
            return false;

        var parameters = method.ReducedFrom.Parameters;

        return KeepsTheText(parameters, parameters[0].Name, Given(NamesOf(call.ArgumentList), method.Parameters));
    }

    private bool IsElementKept(SemanticModel model)
    {
        var element = Expression;

        if(Expression.Parent != Passer)
            element = (ExpressionSyntax)Expression.Parent;

        if(!(model.GetCollectionInitializerSymbolInfo(element).Symbol is IMethodSymbol add))
            return false;

        var index = IndexInElement(element);

        if(index >= add.Parameters.Length)
            return false;

        return KeepsTheText(add.Parameters, add.Parameters[index].Name, GivenToAdd(element, add.Parameters));
    }

    private int IndexInElement(ExpressionSyntax element)
    {
        if(element == Expression)
            return 0;

        return ((InitializerExpressionSyntax)element).Expressions.IndexOf(Expression);
    }

    // An argument goes to the parameter it names, or else to the parameter at its position; past the last parameter, to an
    // array of params.
    private static string ParameterOf(NameColonSyntax nameColon, int position, ImmutableArray<IParameterSymbol> parameters)
    {
        if(nameColon != null)
            return nameColon.Name.Identifier.ValueText;

        if(position < parameters.Length)
            return parameters[position].Name;

        if(parameters.Length == 0)
            return null;

        var last = parameters[parameters.Length - 1];

        if(last.IsParams)
            return last.Name;

        return null;
    }

    // The name each argument of a call is written with, in order; nothing for an argument written by its position.
    private static List<NameColonSyntax> NamesOf(BaseArgumentListSyntax list)
    {
        var names = new List<NameColonSyntax>();

        foreach(var argument in list.Arguments)
        {
            names.Add(argument.NameColon);
        }

        return names;
    }

    // The name each argument of an attribute that goes to a parameter of its constructor is written with, in order; nothing for an
    // argument written by its position.
    private static List<NameColonSyntax> NamesOf(AttributeArgumentListSyntax list)
    {
        var names = new List<NameColonSyntax>();

        foreach(var argument in list.Arguments)
        {
            if(argument.NameEquals == null)
                names.Add(argument.NameColon);
        }

        return names;
    }

    // The parameters the call as written gives an argument, by position and by name.
    private static HashSet<string> Given(List<NameColonSyntax> names, ImmutableArray<IParameterSymbol> parameters)
    {
        var given = new HashSet<string>(StringComparer.Ordinal);

        for(var i = 0; i < names.Count; i++)
        {
            var name = ParameterOf(names[i], i, parameters);

            if(name != null)
                given.Add(name);
        }

        return given;
    }

    // An element written alone gives Add one argument; an element written in braces gives it one argument per expression, by
    // position.
    private static HashSet<string> GivenToAdd(ExpressionSyntax element, ImmutableArray<IParameterSymbol> parameters)
    {
        var given = new HashSet<string>(StringComparer.Ordinal);
        var count = 1;

        if(element is InitializerExpressionSyntax braces)
            count = braces.Expressions.Count;

        for(var i = 0; i < count && i < parameters.Length; i++)
        {
            given.Add(parameters[i].Name);
        }

        return given;
    }

    // A parameter keeps the text of the one it names only when the call gives it no argument, so that it takes its default.
    private static bool KeepsTheText(ImmutableArray<IParameterSymbol> parameters, string passedTo, HashSet<string> given)
    {
        if(passedTo == null)
            return false;

        foreach(var parameter in parameters)
        {
            if(given.Contains(parameter.Name))
                continue;

            foreach(var attribute in parameter.GetAttributes())
            {
                if(Captures(attribute, passedTo))
                    return true;
            }
        }

        return false;
    }

    private static bool Captures(AttributeData attribute, string capturedName)
    {
        if(attribute.AttributeClass == null)
            return false;

        return string.CompareOrdinal(attribute.AttributeClass.ToDisplayString(), CallerArgumentType) == 0
            && attribute.ConstructorArguments.Length == 1
            && attribute.ConstructorArguments[0].Value is string named
            && string.CompareOrdinal(named, capturedName) == 0;
    }
}