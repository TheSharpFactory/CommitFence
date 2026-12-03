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
/// only whether the method keeps the text, and by which parameter. The text is known to be kept only when the call binds to one
/// method, indexer or Add that keeps it.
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

    /// <summary>
    /// Whether the called method keeps the text of the expression, as the compiler tells it: true only when the call binds to one
    /// member and that member keeps the text.
    /// </summary>
    /// <param name="model">What the compiler says of the text the expression is in.</param>
    public bool IsKeptBy(SemanticModel model)
    {
        if(Passer is ArgumentSyntax argument)
            return IsArgumentKept(model, argument);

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

        var called = model.GetSymbolInfo(list.Parent).Symbol;

        // A method that keeps the text of one of its arguments is taken to keep the text of each of them.
        if(called is IMethodSymbol method)
            return KeepsTheText(method.Parameters, null);

        if(called is IPropertySymbol property && model.GetOperation(argument) is IArgumentOperation passed && passed.Parameter != null)
            return KeepsTheText(property.Parameters, passed.Parameter.Name);

        return false;
    }

    private static bool IsReceiverKept(SemanticModel model, InvocationExpressionSyntax call)
    {
        if(!(model.GetSymbolInfo(call).Symbol is IMethodSymbol method) || method.ReducedFrom == null)
            return false;

        var parameters = method.ReducedFrom.Parameters;

        return KeepsTheText(parameters, parameters[0].Name);
    }

    private bool IsElementKept(SemanticModel model)
    {
        var element = Expression;

        if(Expression.Parent != Passer)
            element = (ExpressionSyntax)Expression.Parent;

        if(!(model.GetCollectionInitializerSymbolInfo(element).Symbol is IMethodSymbol add))
            return false;

        var index = IndexInElement(element);

        return index < add.Parameters.Length && KeepsTheText(add.Parameters, add.Parameters[index].Name);
    }

    private int IndexInElement(ExpressionSyntax element)
    {
        if(element == Expression)
            return 0;

        return ((InitializerExpressionSyntax)element).Expressions.IndexOf(Expression);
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