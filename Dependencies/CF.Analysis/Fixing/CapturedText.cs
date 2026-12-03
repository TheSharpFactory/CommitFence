using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// An expression whose text a called method can receive through a parameter marked CallerArgumentExpression, with the node that
/// passes it: an argument of a call, a creation or an indexer; the receiver of an extension method, which its this parameter takes;
/// an element of a collection initializer, which its Add method takes. It is found from the syntax alone; the compiler is asked
/// only whether the method keeps the text, and by which parameter.
/// </summary>
internal sealed class CapturedText
{
    private static string CallerArgumentName { get; } = "CallerArgumentExpressionAttribute";

    private static string CallerArgumentType { get; } = "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute";

    private CapturedText(SyntaxNode passer, ExpressionSyntax expression)
    {
        Passer = passer;
        Expression = expression;
    }

    /// <summary>The node that passes the expression: the argument, the member access of the call, or the collection initializer.</summary>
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

        if(ancestor is MemberAccessExpressionSyntax access && access.Expression == child && access.Parent is InvocationExpressionSyntax call && call.Expression == access)
            return new CapturedText(access, access.Expression);

        if(ancestor.IsKind(SyntaxKind.CollectionInitializerExpression) && child is ExpressionSyntax element)
            return ElementAt(ancestor, element, inner);

        return null;
    }

    /// <summary>Whether the called method keeps the text of the expression, as the compiler tells it.</summary>
    /// <param name="model">What the compiler says of the text the expression is in.</param>
    public TextCapture ReadFrom(SemanticModel model)
    {
        if(Passer is ArgumentSyntax argument)
            return ArgumentCapture(model, argument);

        if(Passer is MemberAccessExpressionSyntax access)
            return ReceiverCapture(model, (InvocationExpressionSyntax)access.Parent);

        return ElementCapture(model);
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

    private static TextCapture ArgumentCapture(SemanticModel model, ArgumentSyntax argument)
    {
        if(!(argument.Parent is BaseArgumentListSyntax list) || list.Parent == null)
            return TextCapture.NotKept;

        var called = model.GetSymbolInfo(list.Parent);

        // A method that keeps the text of one of its arguments is taken to keep the text of each of them.
        if(called.Symbol is IMethodSymbol method)
            return Answer(KeepsTheText(method.Parameters, null));

        if(called.Symbol is IPropertySymbol property)
            return IndexCapture(model, argument, property);

        if(called.Symbol == null)
            return UnresolvedCapture(model, called, TypedNodeOf(list.Parent));

        return TextCapture.NotKept;
    }

    private static TextCapture IndexCapture(SemanticModel model, ArgumentSyntax argument, IPropertySymbol indexer)
    {
        if(!(model.GetOperation(argument) is IArgumentOperation passed) || passed.Parameter == null)
            return TextCapture.NotKept;

        return Answer(KeepsTheText(indexer.Parameters, passed.Parameter.Name));
    }

    private static TextCapture ReceiverCapture(SemanticModel model, InvocationExpressionSyntax call)
    {
        var called = model.GetSymbolInfo(call);

        if(called.Symbol is IMethodSymbol method)
        {
            if(method.ReducedFrom == null)
                return TextCapture.NotKept;

            var parameters = method.ReducedFrom.Parameters;

            return Answer(KeepsTheText(parameters, parameters[0].Name));
        }

        if(called.Symbol == null)
            return UnresolvedCapture(model, called, call);

        return TextCapture.NotKept;
    }

    private TextCapture ElementCapture(SemanticModel model)
    {
        var element = Expression;

        if(Expression.Parent != Passer)
            element = (ExpressionSyntax)Expression.Parent;

        var added = model.GetCollectionInitializerSymbolInfo(element);

        if(added.Symbol is IMethodSymbol add)
            return Answer(KeepsElementText(add, IndexInElement(element)));

        if(added.Symbol == null)
            return UnresolvedCapture(model, added, CollectionOf(Passer));

        return TextCapture.NotKept;
    }

    private int IndexInElement(ExpressionSyntax element)
    {
        if(element == Expression)
            return 0;

        return ((InitializerExpressionSyntax)element).Expressions.IndexOf(Expression);
    }

    private static bool KeepsElementText(IMethodSymbol add, int index)
    {
        return index < add.Parameters.Length && KeepsTheText(add.Parameters, add.Parameters[index].Name);
    }

    // The node whose type tells whether the called member is known: the value indexed, or the call or creation itself.
    private static ExpressionSyntax TypedNodeOf(SyntaxNode called)
    {
        if(called is ElementAccessExpressionSyntax access)
            return access.Expression;

        return called as ExpressionSyntax;
    }

    // The value a collection initializer fills: the creation it follows, or the member it is assigned to.
    private static ExpressionSyntax CollectionOf(SyntaxNode initializer)
    {
        if(initializer.Parent is AssignmentExpressionSyntax assignment)
            return assignment.Left;

        return initializer.Parent as ExpressionSyntax;
    }

    // A call binds to nothing. When the compiler names the members it could not choose from, the text may be kept when one of
    // them keeps the text of an argument. When it names none, nothing is known if the type of the call, or of what it is called
    // on, is not known.
    private static TextCapture UnresolvedCapture(SemanticModel model, SymbolInfo called, ExpressionSyntax typed)
    {
        if(called.CandidateSymbols.Length > 0)
            return AnyKeepsTheText(called.CandidateSymbols) ? TextCapture.NotKnown : TextCapture.NotKept;

        if(typed == null)
            return TextCapture.NotKept;

        var type = model.GetTypeInfo(typed).Type;

        if(type == null || type.TypeKind == TypeKind.Error)
            return TextCapture.NotKnown;

        return TextCapture.NotKept;
    }

    private static bool AnyKeepsTheText(ImmutableArray<ISymbol> candidates)
    {
        foreach(var candidate in candidates)
        {
            if(candidate is IMethodSymbol method && KeepsTheText(ParametersOf(method), null))
                return true;

            if(candidate is IPropertySymbol property && KeepsTheText(property.Parameters, null))
                return true;
        }

        return false;
    }

    // The parameters of a method as it is declared: an extension method called on a value has its this parameter too.
    private static ImmutableArray<IParameterSymbol> ParametersOf(IMethodSymbol method)
    {
        if(method.ReducedFrom != null)
            return method.ReducedFrom.Parameters;

        return method.Parameters;
    }

    private static TextCapture Answer(bool kept)
    {
        return kept ? TextCapture.Kept : TextCapture.NotKept;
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