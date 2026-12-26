using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// What gives a lambda its type, read from the lambda outwards: the lambdas around it and the calls and operators that
/// choose an overload by it. It tells whether the lambda's other body would leave all of that as it is.
/// </summary>
/// <remarks>
/// <para>
/// Only the file's own model is asked. It may hold a single file of the project, so an overload can be missing from it
/// without any error. A call therefore proves something only when no other file can add an overload to it: a partial type
/// can have more methods elsewhere, and so can the extensions of any type.
/// </para>
/// <para>
/// Braces around an expression bind as the expression does once the call is known. The other direction can let a lambda
/// that gave no value give one, <c>() => { _n = 1; }</c>, so the changed code is bound too, unless the type is written in
/// the code or there is no second overload.
/// </para>
/// </remarks>
internal sealed class LambdaBinding
{
    private static string TreeName { get; } = "Expression";
    private static string TreeNamespace { get; } = "System.Linq.Expressions";
    private static string CollectionNamespace { get; } = "System.Collections.Generic";

    private readonly SemanticModel _model;
    private readonly LambdaExpressionSyntax _lambda;

    // the lambda, then those around it whose own type matters for it
    private readonly List<AnonymousFunctionExpressionSyntax> _functions = new List<AnonymousFunctionExpressionSyntax>();

    // calls, elements of a collection initializer, which are calls of Add, and operators that a type declares
    private readonly List<SyntaxNode> _calls = new List<SyntaxNode>();

    // the part of a query that is a lambda without being written as one
    private SyntaxNode _queryPart;

    // no type is written where the lambda ends up, as in "var f = () => 1;", or a "new[]" around it takes its
    // own type from it
    private bool _isNatural;

    private LambdaBinding(SemanticModel model, LambdaExpressionSyntax lambda)
    {
        _model = model;
        _lambda = lambda;
        _functions.Add(lambda);
        ReadOutwards();
    }

    /// <summary>
    /// Whether a lambda can have its other body, braces or an expression, and still become the same delegate for the same
    /// method.
    /// </summary>
    /// <param name="model">The model of the lambda's file.</param>
    /// <param name="lambda">The lambda, with a body that can have the other form.</param>
    /// <returns>True when that is proven, false when it is known not to be so, and null when the model does not tell.</returns>
    public static bool? IsKept(SemanticModel model, LambdaExpressionSyntax lambda)
    {
        return new LambdaBinding(model, lambda).Judge();
    }

    private bool? Judge()
    {
        if(IsOtherThanDelegate())
            return false;

        if(_queryPart != null || !IsResolved())
            return null;

        if(_lambda.Block != null && (_isNatural || !HaveOneCandidate()))
        {
            if(!IsStatementKnown())
                return null;

            var changed = WithExpression();

            if(changed == null)
                return null;

            if(!BindsAs(changed))
                return false;
        }

        return AreCallsClosed() ? true : null;
    }

    private void ReadOutwards()
    {
        SyntaxNode child = _lambda;

        // whether the code around still decides the type of what was read so far
        var isOpen = true;

        for(var node = _lambda.Parent; node != null && !(node is MemberDeclarationSyntax); node = node.Parent)
        {
            if(IsLambdaOfQuery(node))
            {
                _queryPart = node;

                return;
            }

            if(node is StatementSyntax || node is EqualsValueClauseSyntax || node is ArrowExpressionClauseSyntax)
            {
                // a lambda with braces is in no expression tree, so nothing further out matters unless it returns this one
                if(!isOpen)
                    return;

                node = ReadEnd(node);

                if(node == null)
                    return;
            }

            if(node is AnonymousFunctionExpressionSyntax function)
            {
                _functions.Add(function);
                isOpen = true;
            }
            else if(isOpen)
            {
                isOpen = StaysOpen(node, child);
            }

            child = node;
        }
    }

    // the lambda that returns the value; null where the value ends in a declaration or a statement
    private AnonymousFunctionExpressionSyntax ReadEnd(SyntaxNode node)
    {
        if(node is ArrowExpressionClauseSyntax || node is YieldStatementSyntax)
            return null;

        if(node is ReturnStatementSyntax)
            return FunctionOf(node);

        if(!(node is EqualsValueClauseSyntax) || IsOfVar(node.Parent))
            _isNatural = true;

        return null;
    }

    private static AnonymousFunctionExpressionSyntax FunctionOf(SyntaxNode statement)
    {
        for(var node = statement.Parent; node != null; node = node.Parent)
        {
            if(node is AnonymousFunctionExpressionSyntax function)
                return function;

            if(node is LocalFunctionStatementSyntax || node is MemberDeclarationSyntax)
                return null;
        }

        return null;
    }

    private static bool IsOfVar(SyntaxNode declarator)
    {
        return declarator is VariableDeclaratorSyntax && declarator.Parent is VariableDeclarationSyntax declaration && declaration.Type.IsVar;
    }

    private bool StaysOpen(SyntaxNode node, SyntaxNode child)
    {
        if(node is CastExpressionSyntax || node is ArrayCreationExpressionSyntax)
            return false;

        if(IsDeclaredOperator(node))
        {
            _calls.Add(node);

            return false;
        }

        if(node is AssignmentExpressionSyntax assignment)
        {
            // "var (a, b) = ..." and its like
            if(assignment.Left is DeclarationExpressionSyntax || assignment.Left is TupleExpressionSyntax)
                _isNatural = true;

            return false;
        }

        if(node is ArgumentSyntax && !(node.Parent is TupleExpressionSyntax))
        {
            _calls.Add(node.Parent.Parent);

            return false;
        }

        if(node.IsKind(SyntaxKind.CollectionInitializerExpression))
        {
            _calls.Add(child);

            return false;
        }

        if(node is CollectionExpressionSyntax collection && !IsPlain(collection))
        {
            _calls.Add(collection);

            return false;
        }

        // "new[]" chooses its type by its elements, whatever type is written further out
        if(node is ImplicitArrayCreationExpressionSyntax)
            _isNatural = true;

        return true;
    }

    /// <summary>
    /// Whether an operator chooses its overload by the lambda: one that a type declares does, and one the model does not find
    /// can be declared in another file. Delegates are combined, and events subscribed to, without a choice.
    /// </summary>
    private bool IsDeclaredOperator(SyntaxNode node)
    {
        if(!(node is BinaryExpressionSyntax) && !(node is AssignmentExpressionSyntax))
            return false;

        if(node.IsKind(SyntaxKind.SimpleAssignmentExpression) || node.IsKind(SyntaxKind.CoalesceAssignmentExpression))
            return false;

        if(node.IsKind(SyntaxKind.CoalesceExpression) || node.IsKind(SyntaxKind.IsExpression) || node.IsKind(SyntaxKind.AsExpression))
            return false;

        var symbol = _model.GetSymbolInfo(node).Symbol;

        return !(symbol is IMethodSymbol method) || method.MethodKind == MethodKind.UserDefinedOperator;
    }

    // an array or a collection of the framework takes its elements as they are, others can have several Add
    private bool IsPlain(CollectionExpressionSyntax collection)
    {
        var type = _model.GetTypeInfo(collection).ConvertedType;

        return type is IArrayTypeSymbol || IsIn(type, CollectionNamespace);
    }

    private static bool IsLambdaOfQuery(SyntaxNode node)
    {
        // the first source is read before the query and is in no lambda
        if(node is FromClauseSyntax && node.Parent is QueryExpressionSyntax query)
            return query.FromClause != node;

        return node is QueryClauseSyntax || node is SelectOrGroupClauseSyntax || node is OrderingSyntax;
    }

    /// <summary>
    /// Whether a lambda is known to be an expression tree, or to become a type that takes any delegate, such as
    /// <see cref="Delegate" />.
    /// </summary>
    private bool IsOtherThanDelegate()
    {
        foreach(var function in _functions)
        {
            var type = TypeOf(function);

            if(type != null && type.TypeKind != TypeKind.Error && type.TypeKind != TypeKind.Delegate)
                return true;
        }

        return _queryPart != null && TakesTree(QueryMethodOf(_queryPart));
    }

    private IMethodSymbol QueryMethodOf(SyntaxNode part)
    {
        if(part is QueryClauseSyntax clause)
            return _model.GetQueryClauseInfo(clause).OperationInfo.Symbol as IMethodSymbol;

        return _model.GetSymbolInfo(part).Symbol as IMethodSymbol;
    }

    private static bool TakesTree(IMethodSymbol method)
    {
        if(method == null)
            return false;

        foreach(var parameter in method.Parameters)
        {
            if(string.CompareOrdinal(parameter.Type.Name, TreeName) == 0 && IsIn(parameter.Type, TreeNamespace))
                return true;
        }

        return false;
    }

    private static bool IsIn(ITypeSymbol type, string name)
    {
        return type != null && type.ContainingNamespace != null && string.CompareOrdinal(type.ContainingNamespace.ToDisplayString(), name) == 0;
    }

    private bool IsResolved()
    {
        foreach(var function in _functions)
        {
            var type = TypeOf(function);

            if(type == null || HasError(type))
                return false;
        }

        foreach(var call in _calls)
        {
            if(MethodOf(call) == null)
                return false;
        }

        return true;
    }

    private ITypeSymbol TypeOf(AnonymousFunctionExpressionSyntax function)
    {
        return _model.GetTypeInfo(function).ConvertedType;
    }

    // Func<Missing> is a delegate, and yet not known
    private static bool HasError(ITypeSymbol type)
    {
        if(type.TypeKind == TypeKind.Error)
            return true;

        if(type is IArrayTypeSymbol array)
            return HasError(array.ElementType);

        if(!(type is INamedTypeSymbol named))
            return false;

        foreach(var argument in named.TypeArguments)
        {
            if(HasError(argument))
                return true;
        }

        return false;
    }

    // null also for what is no call of a method, such as an indexer
    private IMethodSymbol MethodOf(SyntaxNode call)
    {
        if(call is InvocationExpressionSyntax || call is BaseObjectCreationExpressionSyntax || call is ConstructorInitializerSyntax)
            return _model.GetSymbolInfo(call).Symbol as IMethodSymbol;

        if(IsDeclaredOperator(call))
            return _model.GetSymbolInfo(call).Symbol as IMethodSymbol;

        if(call is ExpressionSyntax element && call.Parent.IsKind(SyntaxKind.CollectionInitializerExpression))
            return _model.GetCollectionInitializerSymbolInfo(element).Symbol as IMethodSymbol;

        return null;
    }

    private bool AreCallsClosed()
    {
        foreach(var call in _calls)
        {
            if(!IsClosed(call))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether no file that the model does not hold can add an overload to a call.
    /// </summary>
    private bool IsClosed(SyntaxNode call)
    {
        var method = MethodOf(call);

        if(method == null || method.IsExtensionMethod)
            return false;

        if(HasOneSignature(method))
            return true;

        if(method.MethodKind == MethodKind.Constructor)
            return !IsPartial(method.ContainingType);

        if(method.MethodKind == MethodKind.UserDefinedOperator)
        {
            // "a += b" takes an instance operator of any base type before a static one
            if(method.IsStatic && call is AssignmentExpressionSyntax && !AreBasesClosed(method.ContainingType))
                return false;

            return IsClosedBetween(OtherOperandOf(call), method.ContainingType);
        }

        // an override is chosen where the method was first declared, among the overloads there
        while(method.OverriddenMethod != null)
        {
            method = method.OverriddenMethod;
        }

        return !method.IsOverride && IsClosedBetween(LookedUpIn(call), method.ContainingType);
    }

    private static bool HasOneSignature(IMethodSymbol method)
    {
        return method.MethodKind == MethodKind.LocalFunction || method.MethodKind == MethodKind.DelegateInvoke;
    }

    // the type a name is looked up in first: a method that fits there hides those of its base types
    private INamedTypeSymbol LookedUpIn(SyntaxNode call)
    {
        if(call is InvocationExpressionSyntax invocation)
        {
            if(invocation.Expression is SimpleNameSyntax)
            {
                var enclosing = _model.GetEnclosingSymbol(call.SpanStart);

                return enclosing == null ? null : enclosing.ContainingType;
            }

            if(invocation.Expression is MemberBindingExpressionSyntax binding)
            {
                var receiver = ReceiverOf(binding);

                return receiver == null ? null : _model.GetTypeInfo(receiver).Type as INamedTypeSymbol;
            }

            if(!(invocation.Expression is MemberAccessExpressionSyntax access))
                return null;

            if(_model.GetSymbolInfo(access.Expression).Symbol is INamedTypeSymbol named)
                return named;

            return _model.GetTypeInfo(access.Expression).Type as INamedTypeSymbol;
        }

        // the collection an element is added to
        var owner = call.Parent.Parent;

        if(owner is AssignmentExpressionSyntax assignment)
            owner = assignment.Left;

        return owner is ExpressionSyntax collection ? _model.GetTypeInfo(collection).Type as INamedTypeSymbol : null;
    }

    // the type beside the lambda, where the overloads of the operator are looked up
    private INamedTypeSymbol OtherOperandOf(SyntaxNode call)
    {
        ExpressionSyntax other;

        if(call is BinaryExpressionSyntax binary)
        {
            other = binary.Left.Span.Contains(_lambda.Span) ? binary.Right : binary.Left;
        }
        else
        {
            other = ((AssignmentExpressionSyntax)call).Left;
        }

        if(!(_model.GetTypeInfo(other).Type is INamedTypeSymbol type))
            return null;

        // the operators of "S?" are those of S
        return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? type.TypeArguments[0] as INamedTypeSymbol : type;
    }

    // what stands before the "?" of a binding: "a" for the M of "a?.M()", and ".B" for that of "a?.B?.M()"
    private static ExpressionSyntax ReceiverOf(MemberBindingExpressionSyntax binding)
    {
        SyntaxNode child = binding;

        for(var node = binding.Parent; node != null; node = node.Parent)
        {
            if(node is ConditionalAccessExpressionSyntax conditional && conditional.WhenNotNull == child)
                return conditional.Expression;

            child = node;
        }

        return null;
    }

    private static bool IsClosedBetween(INamedTypeSymbol first, INamedTypeSymbol last)
    {
        for(var type = first; type != null; type = type.BaseType)
        {
            if(IsOpen(type))
                return false;

            if(SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, last.OriginalDefinition))
                return true;
        }

        return false;
    }

    private static bool AreBasesClosed(INamedTypeSymbol type)
    {
        for(var baseType = type.BaseType; baseType != null; baseType = baseType.BaseType)
        {
            if(IsOpen(baseType))
                return false;
        }

        return true;
    }

    // a type that can have members the model does not show
    private static bool IsOpen(INamedTypeSymbol type)
    {
        return type.TypeKind == TypeKind.Error || IsPartial(type);
    }

    private static bool IsPartial(INamedTypeSymbol type)
    {
        foreach(var reference in type.DeclaringSyntaxReferences)
        {
            if(reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
                return true;
        }

        return false;
    }

    private bool HaveOneCandidate()
    {
        foreach(var call in _calls)
        {
            if(!HasOneCandidate(call))
                return false;
        }

        return true;
    }

    // the one method there is stays the choice, unless its type arguments are inferred from the lambda
    private bool HasOneCandidate(SyntaxNode call)
    {
        var method = MethodOf(call);

        if(method.IsGenericMethod)
            return false;

        if(HasOneSignature(method))
            return true;

        if(method.MethodKind == MethodKind.Constructor)
            return method.ContainingType.InstanceConstructors.Length == 1;

        return call is InvocationExpressionSyntax invocation && _model.GetMemberGroup(invocation.Expression).Length == 1;
    }

    /// <summary>
    /// Whether it is known if the one statement in the braces has a value: that is what makes it a Func behind an arrow. A
    /// value that is returned was one before.
    /// </summary>
    private bool IsStatementKnown()
    {
        var statement = _lambda.Block.Statements[0];

        if(statement is ThrowStatementSyntax)
            return true;

        if(statement is ReturnStatementSyntax returned)
        {
            var given = _model.GetTypeInfo(returned.Expression).Type;

            // null, default or a lambda has no type of its own
            return given == null || !HasError(given);
        }

        var expression = ((ExpressionStatementSyntax)statement).Expression;
        var type = _model.GetTypeInfo(expression).Type;

        if(type == null || HasError(type))
            return false;

        if(expression is AwaitExpressionSyntax awaited)
            expression = awaited.Expression;

        // "a?.B?.M()" is one access inside another, with the call in the innermost
        while(expression is ConditionalAccessExpressionSyntax conditional)
        {
            expression = conditional.WhenNotNull;
        }

        // another overload of the method called here could give a value
        return !(expression is InvocationExpressionSyntax) || IsClosed(expression);
    }

    private bool BindsAs(LambdaBinding other)
    {
        if(_functions.Count != other._functions.Count || _calls.Count != other._calls.Count)
            return false;

        for(var i = 0; i < _functions.Count; i++)
        {
            if(!SymbolEqualityComparer.Default.Equals(TypeOf(_functions[i]), other.TypeOf(other._functions[i])))
                return false;
        }

        for(var i = 0; i < _calls.Count; i++)
        {
            if(!SymbolEqualityComparer.Default.Equals(MethodOf(_calls[i]), other.MethodOf(other._calls[i])))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Binds the statement or the initializer the lambda is in once more, with the lambda's expression in place of its
    /// braces. The file and its model stay as they are.
    /// </summary>
    /// <returns>The lambda in the changed code; null when the model cannot bind it.</returns>
    private LambdaBinding WithExpression()
    {
        var root = RootOf(_lambda);

        if(root == null)
            return null;

        var mark = new SyntaxAnnotation();
        var lambda = _lambda.WithBody(ExpressionOf(_lambda.Block.Statements[0])).WithAdditionalAnnotations(mark);
        var changed = root.ReplaceNode(_lambda, lambda);
        var model = ModelOf(root.SpanStart, changed);

        if(model == null)
            return null;

        foreach(var node in changed.GetAnnotatedNodes(mark))
        {
            return new LambdaBinding(model, (LambdaExpressionSyntax)node);
        }

        return null;
    }

    private static ExpressionSyntax ExpressionOf(StatementSyntax statement)
    {
        if(statement is ReturnStatementSyntax returned)
            return returned.Expression;

        if(statement is ThrowStatementSyntax thrown)
            return SyntaxFactory.ThrowExpression(thrown.ThrowKeyword, thrown.Expression);

        return ((ExpressionStatementSyntax)statement).Expression;
    }

    // around the outermost lambda, since the call that one is given to can depend on the lambdas inside it
    private static SyntaxNode RootOf(LambdaExpressionSyntax lambda)
    {
        SyntaxNode outermost = lambda;

        for(var node = lambda.Parent; node != null; node = node.Parent)
        {
            if(node is AnonymousFunctionExpressionSyntax)
                outermost = node;
        }

        for(var node = outermost.Parent; node != null; node = node.Parent)
        {
            if(node is StatementSyntax || node is ArrowExpressionClauseSyntax || node is ConstructorInitializerSyntax)
                return node;

            if(node is EqualsValueClauseSyntax && !(node.Parent.Parent.Parent is StatementSyntax))
                return node;
        }

        return null;
    }

    private SemanticModel ModelOf(int position, SyntaxNode changed)
    {
        SemanticModel model = null;

        if(changed is StatementSyntax statement)
        {
            _model.TryGetSpeculativeSemanticModel(position, statement, out model);
        }
        else if(changed is ArrowExpressionClauseSyntax arrow)
        {
            _model.TryGetSpeculativeSemanticModel(position, arrow, out model);
        }
        else if(changed is EqualsValueClauseSyntax value)
        {
            _model.TryGetSpeculativeSemanticModel(position, value, out model);
        }
        else if(changed is ConstructorInitializerSyntax initializer)
        {
            _model.TryGetSpeculativeSemanticModel(position, initializer, out model);
        }

        return model;
    }
}