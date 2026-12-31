using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using CF.Analysis.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Tells whether a variable can change between "var" and its written type and stay the same variable.
/// </summary>
/// <remarks>
/// Nullable annotations on references never count: "var" always declares the nullable form, and the SDK asks for the change
/// all the same. The names of a tuple, "dynamic" and a nullable value type do count.
/// </remarks>
internal static class VariableTypeSafety
{
    private static string VarName { get; } = "var";

    /// <summary>
    /// Whether a type can be written at a place: every type it is made of has a name and is accessible from there.
    /// </summary>
    /// <param name="type">The type, or null when there is none.</param>
    /// <param name="model">The model of the file.</param>
    /// <param name="position">Where the type would be written.</param>
    /// <returns>False also for a type that did not resolve.</returns>
    public static bool CanSpell(ITypeSymbol type, SemanticModel model, int position)
    {
        if(type is IArrayTypeSymbol array)
            return CanSpell(array.ElementType, model, position);

        if(type is IPointerTypeSymbol pointer)
            return CanSpell(pointer.PointedAtType, model, position);

        if(type is IFunctionPointerTypeSymbol function)
            return CanSpellSignature(function.Signature, model, position);

        if(type is INamedTypeSymbol named)
            return CanSpellNamed(named, model, position);

        return type is ITypeParameterSymbol || type is IDynamicTypeSymbol;
    }

    /// <summary>
    /// Whether a type did not resolve, or holds one that did not, the signature of a function pointer included. So does one
    /// that holds the type parameter of a method whose type arguments could not be inferred.
    /// </summary>
    /// <param name="type">The type, or null when there is none.</param>
    /// <param name="model">The model of the file.</param>
    /// <param name="position">Where the type is used.</param>
    /// <returns>True when the model does not know the whole type.</returns>
    public static bool HasError(ITypeSymbol type, SemanticModel model, int position)
    {
        return ErrorBinding.IsBoundWithError(type, model, position, CancellationToken.None) || HasOpenPart(type, model, position);
    }

    /// <summary>
    /// Whether two types are one and the same but for nullable annotations on references.
    /// </summary>
    public static bool SameType(ITypeSymbol left, ITypeSymbol right)
    {
        return left != null && right != null && SymbolEqualityComparer.Default.Equals(left, right);
    }

    /// <summary>
    /// Whether a declaration leaves its type to the compiler: "var" is written, and it is not the name of a type there.
    /// </summary>
    /// <param name="type">The type as written, without "ref" or "scoped".</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>False for any written type, "@var" included.</returns>
    public static bool IsImplicit(TypeSyntax type, SemanticModel model)
    {
        return type.IsVar && !VarIsShadowed(model, type.SpanStart);
    }

    /// <summary>
    /// Whether "var" is the name of a type, a type parameter or an alias of a type at a place, so that it cannot stand for
    /// the type of a value there.
    /// </summary>
    /// <param name="model">The model of the file.</param>
    /// <param name="position">The place.</param>
    /// <returns>True when the word means that type.</returns>
    public static bool VarIsShadowed(SemanticModel model, int position)
    {
        foreach(var symbol in model.LookupNamespacesAndTypes(position, null, VarName))
        {
            // "var<T>" is another name
            if(symbol is INamedTypeSymbol named && named.Arity > 0)
                continue;

            var target = symbol is IAliasSymbol alias ? alias.Target : symbol;

            if(target is ITypeSymbol)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a type holds one that C# has no name for, such as an anonymous type, so that it can never be written.
    /// </summary>
    /// <param name="type">The type, or null when there is none.</param>
    /// <returns>True when a part has no name, whatever else is unknown about the type.</returns>
    public static bool HasUnnamedPart(ITypeSymbol type)
    {
        if(type is IArrayTypeSymbol array)
            return HasUnnamedPart(array.ElementType);

        if(!(type is INamedTypeSymbol named) || named.TypeKind == TypeKind.Error)
            return false;

        if(named.IsAnonymousType || !named.CanBeReferencedByName)
            return true;

        foreach(var argument in named.TypeArguments)
        {
            if(HasUnnamedPart(argument))
                return true;
        }

        return HasUnnamedPart(named.ContainingType);
    }

    /// <summary>
    /// Whether a value only gets its type from where it goes, as its syntax shows: "null", "default", "new()", a list in
    /// brackets or braces, and a lambda with a parameter that has no type.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>True when "var" could never be declared with it.</returns>
    public static bool NeedsTarget(ExpressionSyntax value)
    {
        var inner = WithoutParentheses(value);

        if(inner is ParenthesizedLambdaExpressionSyntax lambda)
            return HasUntypedParameter(lambda);

        return inner.IsKind(SyntaxKind.NullLiteralExpression)
            || inner.IsKind(SyntaxKind.DefaultLiteralExpression)
            || inner is ImplicitObjectCreationExpressionSyntax
            || inner is InitializerExpressionSyntax
            || inner is CollectionExpressionSyntax
            || inner is SimpleLambdaExpressionSyntax;
    }

    /// <summary>
    /// Whether a value uses a name that would mean the variable itself once that is declared with "var", which the compiler
    /// refuses: in "Thing Thing = Thing.Create();" the type gives way to the variable.
    /// </summary>
    /// <param name="value">The value the variable gets its type from.</param>
    /// <param name="name">The name of the variable.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>True when the name is looked up from the value.</returns>
    public static bool UsesName(ExpressionSyntax value, string name, SemanticModel model)
    {
        foreach(var node in value.DescendantNodesAndSelf())
        {
            if(!(node is IdentifierNameSyntax identifier) || string.CompareOrdinal(identifier.Identifier.ValueText, name) != 0)
                continue;

            if(CanMeanVariable(identifier) && !IsDeclaredInside(value, model.GetSymbolInfo(identifier).Symbol))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether "var" would give a variable the type that is written: the value has that very type before it is converted.
    /// </summary>
    /// <param name="type">The type the variable has.</param>
    /// <param name="value">The value it is declared with.</param>
    /// <param name="model">The model of the file.</param>
    /// <param name="settled">What <see cref="RestsOnOpenCall" /> keeps for the file.</param>
    /// <returns>True when that is proven, false when it is known not to be so, and null when the model does not tell.</returns>
    public static bool? IsInferred(ITypeSymbol type, ExpressionSyntax value, SemanticModel model, HashSet<ISymbol> settled)
    {
        var source = value is RefExpressionSyntax reference ? reference.Expression : value;

        // "dynamic" and delegates written for a lambda are left to the author, as in the SDK
        if(type is IDynamicTypeSymbol || WithoutParentheses(source) is AnonymousFunctionExpressionSyntax)
            return false;

        // the same words make a pointer behind "var" and a span behind Span<int>
        if(IsStackAlloc(source) && !(type is IPointerTypeSymbol))
            return false;

        if(RestsOnOpenCall(source, model, settled))
            return null;

        var natural = model.GetTypeInfo(source).Type;

        if(natural == null)
            return false;

        var isTypeUnknown = HasError(type, model, value.SpanStart);
        var isValueUnknown = HasError(natural, model, value.SpanStart);

        if(isTypeUnknown || isValueUnknown)
            return CanBeSame(type, natural) ? null : false;

        return SameType(type, natural) && model.GetConversion(source).IsIdentity;
    }

    /// <summary>
    /// Whether the type of a value rests on a call for which no method fits, as when an argument is not known. The compiler
    /// then gives the type of the methods it sees, while the one that is meant can be in another file and return another.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="model">The model of the file.</param>
    /// <param name="settled">The variables of the file known to rest on no such call. More are added here.</param>
    /// <returns>True also when the call is in the value of a "var" that this one uses.</returns>
    public static bool RestsOnOpenCall(ExpressionSyntax value, SemanticModel model, HashSet<ISymbol> settled)
    {
        var followed = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var pending = new Stack<SyntaxNode>();

        pending.Push(value);

        while(pending.TryPop(out var node))
        {
            if(HasFixedType(node))
                continue;

            if(IsOpenCall(node, model))
                return true;

            if(!(node is IdentifierNameSyntax name))
            {
                AddParts(node, pending);
            }
            else if(model.GetSymbolInfo(name).Symbol is ILocalSymbol local && !settled.Contains(local) && followed.Add(local))
            {
                var source = SourceOf(local);

                if(source != null)
                    pending.Push(source);
            }
        }

        settled.UnionWith(followed);

        return false;
    }

    /// <summary>
    /// Whether a type is one the model has nothing on, not even a name, as that of a call it cannot find.
    /// </summary>
    public static bool IsNameless(ITypeSymbol type)
    {
        return type == null || (type.TypeKind == TypeKind.Error && type.Name.Length == 0);
    }

    /// <summary>
    /// The expression inside any parentheses around it.
    /// </summary>
    public static ExpressionSyntax WithoutParentheses(ExpressionSyntax value)
    {
        while(value is ParenthesizedExpressionSyntax parenthesized)
        {
            value = parenthesized.Expression;
        }

        return value;
    }

    /// <summary>
    /// Whether two types, one of which is not wholly known, can turn out to be the same. A name that does not resolve is not
    /// that of a type that does.
    /// </summary>
    private static bool CanBeSame(ITypeSymbol left, ITypeSymbol right)
    {
        if(IsNameless(left) || IsNameless(right) || left is ITypeParameterSymbol || right is ITypeParameterSymbol)
            return true;

        if(left.TypeKind == TypeKind.Error || right.TypeKind == TypeKind.Error)
            return left.TypeKind == right.TypeKind && string.CompareOrdinal(left.Name, right.Name) == 0;

        if(left is IArrayTypeSymbol array)
            return right is IArrayTypeSymbol otherArray && array.Rank == otherArray.Rank && CanBeSame(array.ElementType, otherArray.ElementType);

        if(left is IPointerTypeSymbol pointer)
            return right is IPointerTypeSymbol other && CanBeSame(pointer.PointedAtType, other.PointedAtType);

        if(!(left is INamedTypeSymbol named) || !(right is INamedTypeSymbol otherNamed))
            return left.TypeKind == right.TypeKind;

        return SameType(named.OriginalDefinition, otherNamed.OriginalDefinition) && CanAllBeSame(named.TypeArguments, otherNamed.TypeArguments);
    }

    private static bool CanAllBeSame(ImmutableArray<ITypeSymbol> left, ImmutableArray<ITypeSymbol> right)
    {
        for(var i = 0; i < left.Length; i++)
        {
            if(!CanBeSame(left[i], right[i]))
                return false;
        }

        return true;
    }

    private static bool IsStackAlloc(SyntaxNode node)
    {
        return node is StackAllocArrayCreationExpressionSyntax || node is ImplicitStackAllocArrayCreationExpressionSyntax;
    }

    /// <summary>
    /// Whether an expression has the same type whatever the calls in it return: it names the type, or it is a condition.
    /// </summary>
    private static bool HasFixedType(SyntaxNode node)
    {
        if(node is BaseObjectCreationExpressionSyntax || node is ArrayCreationExpressionSyntax || node is CastExpressionSyntax || IsStackAlloc(node))
            return true;

        if(node is LiteralExpressionSyntax || node is InterpolatedStringExpressionSyntax || node is IsPatternExpressionSyntax)
            return true;

        switch(node.Kind())
        {
            case SyntaxKind.AsExpression:
            case SyntaxKind.IsExpression:
            case SyntaxKind.LogicalNotExpression:
            case SyntaxKind.LogicalAndExpression:
            case SyntaxKind.LogicalOrExpression:
            case SyntaxKind.EqualsExpression:
            case SyntaxKind.NotEqualsExpression:
            case SyntaxKind.LessThanExpression:
            case SyntaxKind.LessThanOrEqualExpression:
            case SyntaxKind.GreaterThanExpression:
            case SyntaxKind.GreaterThanOrEqualExpression:
                return true;
            default:
                return false;
        }
    }

    // a delegate or a function pointer gives its type whatever the arguments are
    private static bool IsOpenCall(SyntaxNode node, SemanticModel model)
    {
        if(!(node is InvocationExpressionSyntax || node is ElementAccessExpressionSyntax || node is ElementBindingExpressionSyntax))
            return false;

        var info = model.GetSymbolInfo(node);

        if(info.CandidateReason != CandidateReason.OverloadResolutionFailure)
            return false;

        foreach(var candidate in info.CandidateSymbols)
        {
            if(candidate is IPropertySymbol || (candidate is IMethodSymbol method && method.MethodKind != MethodKind.DelegateInvoke))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Adds the parts of an expression that its type can rest on.
    /// </summary>
    private static void AddParts(SyntaxNode node, Stack<SyntaxNode> pending)
    {
        if(node is ConditionalExpressionSyntax choice)
        {
            pending.Push(choice.WhenTrue);
            pending.Push(choice.WhenFalse);
        }
        else if(node is MemberAccessExpressionSyntax access)
        {
            pending.Push(access.Expression);
        }
        else if(node is BlockSyntax body)
        {
            // of the statements of a lambda only what it returns
            foreach(var inner in body.DescendantNodes())
            {
                if(inner is ReturnStatementSyntax returned && returned.Expression != null)
                    pending.Push(returned.Expression);
            }
        }
        else
        {
            foreach(var part in node.ChildNodes())
            {
                pending.Push(part);
            }
        }
    }

    /// <summary>
    /// What a variable declared with "var" gets its type from, or null for any other.
    /// </summary>
    private static ExpressionSyntax SourceOf(ILocalSymbol local)
    {
        if(local.DeclaringSyntaxReferences.Length == 0)
            return null;

        var node = local.DeclaringSyntaxReferences[0].GetSyntax();

        if(node is ForEachStatementSyntax loop)
            return loop.Type.IsVar ? loop.Expression : null;

        if(!(node is VariableDeclaratorSyntax variable) || variable.Initializer == null || !(variable.Parent is VariableDeclarationSyntax declaration))
            return null;

        var type = declaration.Type is RefTypeSyntax reference ? reference.Type : declaration.Type;

        return type.IsVar ? variable.Initializer.Value : null;
    }

    private static bool CanSpellNamed(INamedTypeSymbol type, SemanticModel model, int position)
    {
        if(type.TypeKind == TypeKind.Error || type.IsAnonymousType || !type.CanBeReferencedByName)
            return false;

        if(!model.IsAccessible(position, type) || !CanSpellAll(type.TypeArguments, model, position))
            return false;

        return type.ContainingType == null || CanSpellNamed(type.ContainingType, model, position);
    }

    private static bool CanSpellSignature(IMethodSymbol signature, SemanticModel model, int position)
    {
        foreach(var parameter in signature.Parameters)
        {
            if(!CanSpell(parameter.Type, model, position))
                return false;
        }

        return CanSpell(signature.ReturnType, model, position);
    }

    private static bool CanSpellAll(ImmutableArray<ITypeSymbol> types, SemanticModel model, int position)
    {
        foreach(var type in types)
        {
            if(!CanSpell(type, model, position))
                return false;
        }

        return true;
    }

    // looks at any depth for function pointers and for type parameters that mean nothing here
    private static bool HasOpenPart(ITypeSymbol type, SemanticModel model, int position)
    {
        if(type is IArrayTypeSymbol array)
            return HasOpenPart(array.ElementType, model, position);

        if(type is IPointerTypeSymbol pointer)
            return HasOpenPart(pointer.PointedAtType, model, position);

        if(type is ITypeParameterSymbol parameter)
            return !IsInScope(parameter, model, position);

        if(type is IFunctionPointerTypeSymbol function)
            return IsSignatureUnknown(function.Signature, model, position);

        if(!(type is INamedTypeSymbol named))
            return false;

        foreach(var argument in named.TypeArguments)
        {
            if(HasOpenPart(argument, model, position))
                return true;
        }

        return HasOpenPart(named.ContainingType, model, position);
    }

    private static bool IsInScope(ITypeParameterSymbol parameter, SemanticModel model, int position)
    {
        for(var symbol = model.GetEnclosingSymbol(position); symbol != null; symbol = symbol.ContainingSymbol)
        {
            if(SymbolEqualityComparer.Default.Equals(symbol, parameter.ContainingSymbol))
                return true;
        }

        return false;
    }

    private static bool IsSignatureUnknown(IMethodSymbol signature, SemanticModel model, int position)
    {
        foreach(var parameter in signature.Parameters)
        {
            if(HasError(parameter.Type, model, position))
                return true;
        }

        return HasError(signature.ReturnType, model, position);
    }

    private static bool HasUntypedParameter(ParenthesizedLambdaExpressionSyntax lambda)
    {
        foreach(var parameter in lambda.ParameterList.Parameters)
        {
            if(parameter.Type == null)
                return true;
        }

        return false;
    }

    // a type, a member after a dot and the name of an argument or a member to set are not looked up among the variables
    private static bool CanMeanVariable(IdentifierNameSyntax identifier)
    {
        var parent = identifier.Parent;

        if(parent is MemberAccessExpressionSyntax access && access.Name == identifier)
            return false;

        if(parent is MemberBindingExpressionSyntax || parent is NameColonSyntax || parent is NameEqualsSyntax)
            return false;

        if(parent is AssignmentExpressionSyntax assignment && assignment.Left == identifier && assignment.Parent.IsKind(SyntaxKind.ObjectInitializerExpression))
            return false;

        return !SyntaxFacts.IsInTypeOnlyContext(identifier);
    }

    private static bool IsDeclaredInside(ExpressionSyntax value, ISymbol symbol)
    {
        if(symbol == null)
            return false;

        foreach(var declaration in symbol.DeclaringSyntaxReferences)
        {
            if(declaration.SyntaxTree == value.SyntaxTree && value.Span.Contains(declaration.Span))
                return true;
        }

        return false;
    }
}