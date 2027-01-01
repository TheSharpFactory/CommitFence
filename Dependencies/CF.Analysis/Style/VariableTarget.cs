using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Tells whether a file that the model does not hold can change what a call chooses, or the type that "new(...)" gets from
/// where it goes and with it the constructor.
/// </summary>
/// <remarks>
/// Everything that gives such a type has to be known: a type that is written, or a member, a method, a loop or a
/// deconstruction that no other file can take the place of. Any other place counts as one that can change.
/// </remarks>
internal sealed class VariableTarget
{
    private readonly SemanticModel _model;

    // knows what the variables of the file get their type from
    private readonly VariableDeclarations _declarations;

    public VariableTarget(SemanticModel model, VariableDeclarations declarations)
    {
        _model = model;
        _declarations = declarations;
    }

    /// <summary>
    /// What gives "new(...)" its type, or a lambda that of its parameters.
    /// </summary>
    /// <param name="node">The "new(...)", the lambda, or any other call.</param>
    /// <returns>The arguments it is one of, the assignment it is the value of, or the expression it is a choice in. Null for
    /// any other place, and for any other call.</returns>
    public static SyntaxNode GivenTo(SyntaxNode node)
    {
        if(!NeedsTarget(node))
            return null;

        var value = PassedOn(node);

        if(value.Parent is ArgumentSyntax argument)
            return argument.Parent;

        if(value.Parent is ExpressionElementSyntax)
            return GivenTo(value.Parent.Parent);

        if(value.Parent is AssignmentExpressionSyntax)
            return value.Parent;

        return value == node ? null : value;
    }

    /// <summary>
    /// Whether no file that the model does not hold can add a method or an indexer that a call would choose instead, nor
    /// change the type that "new(...)" gets.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="member">The method or the indexer it chooses.</param>
    /// <param name="isExact">Whether none that is added to the type of that member can be better.</param>
    public bool IsClosed(SyntaxNode call, ISymbol member, bool isExact)
    {
        return IsClosed(call, member, isExact, new HashSet<ISymbol>(SymbolEqualityComparer.Default));
    }

    // "seen" holds the variables looked at so far, here and below
    private bool IsClosed(SyntaxNode call, ISymbol member, bool isExact, HashSet<ISymbol> seen)
    {
        return IsMemberClosed(call, member, isExact) && IsTargetClosed(call, seen);
    }

    // whether something has no type, or a lambda none for its parameters, but from where it goes
    private static bool NeedsTarget(SyntaxNode node)
    {
        if(node is ImplicitObjectCreationExpressionSyntax || node is CollectionExpressionSyntax)
            return true;

        // the parameters of a lambda can be written with their types
        return node is LambdaExpressionSyntax lambda && VariableTypeSafety.NeedsTarget(lambda);
    }

    // the largest expression that gives its own type to a part of it
    private static SyntaxNode PassedOn(SyntaxNode node)
    {
        while(IsPassedOn(node.Parent))
        {
            node = node.Parent;
        }

        return node;
    }

    // whether a part of an expression without a type gets it from where the expression goes, or from the parts beside it
    private static bool IsPassedOn(SyntaxNode node)
    {
        if(node is ParenthesizedExpressionSyntax || node is ConditionalExpressionSyntax || node is LambdaExpressionSyntax || node.IsKind(SyntaxKind.CoalesceExpression))
            return true;

        if(node is SwitchExpressionArmSyntax || node is SwitchExpressionSyntax || node is TupleExpressionSyntax)
            return true;

        // the elements of "new[] { a, b }" decide its type together
        if(node is ImplicitArrayCreationExpressionSyntax || node.Parent is ImplicitArrayCreationExpressionSyntax)
            return true;

        return node is ArgumentSyntax && node.Parent is TupleExpressionSyntax;
    }

    /// <summary>
    /// Whether no other file can change the type that "new(...)", a list in brackets or a lambda gets from where it goes. All
    /// else has a type of its own.
    /// </summary>
    private bool IsTargetClosed(SyntaxNode node, HashSet<ISymbol> seen)
    {
        if(!NeedsTarget(node))
            return true;

        var value = PassedOn(node);

        if(value.Parent is ArgumentSyntax argument)
            return AreArgumentsClosed(argument.Parent, seen);

        // the parts beside it can give the type as well
        if(value != node && !IsTypeClosed(value, seen))
            return false;

        if(value.Parent is AssignmentExpressionSyntax assignment)
            return IsAssignedClosed(assignment, seen);

        if(value.Parent is ExpressionElementSyntax)
            return IsListKnown(value.Parent.Parent) && IsTargetClosed(value.Parent.Parent, seen);

        if(value.Parent.IsKind(SyntaxKind.CollectionInitializerExpression) || value.Parent.IsKind(SyntaxKind.ComplexElementInitializerExpression))
            return IsAddClosed(value, seen);

        return IsWritten(value.Parent);
    }

    // whether a place has a type that is written there, or in the member it is in
    private static bool IsWritten(SyntaxNode place)
    {
        // "{ a }" of "new A[] { a }" and of "A[] b = { a }"
        while(place.IsKind(SyntaxKind.ArrayInitializerExpression))
        {
            place = place.Parent;
        }

        if(place is ReturnStatementSyntax || place is YieldStatementSyntax)
            return !IsInLambda(place);

        if(place is ArrayCreationExpressionSyntax || place is StackAllocArrayCreationExpressionSyntax || place is CastExpressionSyntax)
            return true;

        return place is EqualsValueClauseSyntax || place is ArrowExpressionClauseSyntax;
    }

    private static bool IsInLambda(SyntaxNode statement)
    {
        for(var node = statement; node != null && !(node is MemberDeclarationSyntax || node is LocalFunctionStatementSyntax); node = node.Parent)
        {
            if(node is AnonymousFunctionExpressionSyntax)
                return true;
        }

        return false;
    }

    private bool AreArgumentsClosed(SyntaxNode arguments, HashSet<ISymbol> seen)
    {
        return IsChoiceClosed(arguments.Parent, seen) && AreTypesClosed(_declarations.SourcesOf(arguments), seen);
    }

    // "+=" gives a lambda its type when it adds one to an event; what else it does is left open
    private bool IsAssignedClosed(AssignmentExpressionSyntax assignment, HashSet<ISymbol> seen)
    {
        var isPlain = assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression);

        if(!isPlain && !(_model.GetSymbolInfo(assignment.Left).Symbol is IEventSymbol))
            return false;

        return IsTypeClosed(assignment.Left, seen);
    }

    // "{ a }" and "{ { a, b } }" call "Add" for each element, which can be another one
    private bool IsAddClosed(SyntaxNode value, HashSet<ISymbol> seen)
    {
        var element = value.Parent.IsKind(SyntaxKind.ComplexElementInitializerExpression) ? value.Parent : value;
        var initializer = (InitializerExpressionSyntax)element.Parent;
        var add = _model.GetCollectionInitializerSymbolInfo((ExpressionSyntax)element).Symbol;

        return IsMethodClosed(TypeOf(OwnerOf(initializer)), add) && IsTypeClosed(element, seen) && IsOwnerClosed(initializer, seen);
    }

    // whether the type of what "{ ... }" belongs to stays: of "new A { ... }", "new() { ... }", "a with { ... }" or "B = { ... }"
    private bool IsOwnerClosed(InitializerExpressionSyntax initializer, HashSet<ISymbol> seen)
    {
        if(initializer.Parent is AssignmentExpressionSyntax outer)
            return IsTypeClosed(outer.Left, seen);

        if(initializer.Parent is WithExpressionSyntax copy)
            return IsTypeClosed(copy.Expression, seen);

        return IsTargetClosed(initializer.Parent, seen);
    }

    private bool IsTypeClosed(SyntaxNode expression, HashSet<ISymbol> seen)
    {
        return AreTypesClosed(_declarations.SourcesOf(expression), seen);
    }

    /// <summary>
    /// Whether no other file can change the types of some expressions, with those of the variables they use.
    /// </summary>
    /// <param name="sources">The expressions. Null comes from a call for which no method fits.</param>
    /// <param name="seen">The variables looked at so far.</param>
    private bool AreTypesClosed(List<ExpressionSyntax> sources, HashSet<ISymbol> seen)
    {
        if(sources == null)
            return false;

        foreach(var source in sources)
        {
            foreach(var part in VariableTypeChecks.PartsBehind(source, _model))
            {
                if(!IsPartClosed(part, seen))
                    return false;
            }
        }

        return true;
    }

    private bool IsPartClosed(SyntaxNode part, HashSet<ISymbol> seen)
    {
        if((VariableTypeChecks.IsCall(part) || part is ImplicitElementAccessSyntax) && !IsChoiceClosed(part, seen))
            return false;

        if(InitializerOf(part) is InitializerExpressionSyntax initializer && !IsOwnerClosed(initializer, seen))
            return false;

        if(part is PrefixUnaryExpressionSyntax || part is AwaitExpressionSyntax || (part is BinaryExpressionSyntax && !part.IsKind(SyntaxKind.CoalesceExpression)))
            return AreOperandsKnown(part);

        return !(part is SimpleNameSyntax) || IsNameClosed(part, seen);
    }

    // whether no other file can change what a call chooses; an element of an array has no indexer to choose
    private bool IsChoiceClosed(SyntaxNode call, HashSet<ISymbol> seen)
    {
        var info = _model.GetSymbolInfo(call);

        return info.Symbol == null ? info.CandidateReason == CandidateReason.None : IsClosed(call, info.Symbol, false, seen);
    }

    // an operator and "await" use a method of the types they are for
    private bool AreOperandsKnown(SyntaxNode node)
    {
        foreach(var operand in node.ChildNodes())
        {
            if(!IsKnown(TypeOf((ExpressionSyntax)operand)))
                return false;
        }

        var method = node is AwaitExpressionSyntax wait ? _model.GetAwaitExpressionInfo(wait).GetAwaiterMethod : _model.GetSymbolInfo(node).Symbol;

        return method == null || !IsExtension(method);
    }

    private bool IsNameClosed(SyntaxNode name, HashSet<ISymbol> seen)
    {
        var used = _model.GetSymbolInfo(name).Symbol;

        if(used is ILocalSymbol)
            return !seen.Add(used) || IsLocalClosed(used, seen);

        if(used is IParameterSymbol)
        {
            var owners = used.ContainingSymbol.DeclaringSyntaxReferences;

            return owners.Length == 0 || !seen.Add(used) || IsTargetClosed(owners[0].GetSyntax(), seen);
        }

        // the variable of a query has its type from methods that are not followed here
        if(used is IRangeVariableSymbol)
            return false;

        if(used is IMethodSymbol)
            return IsGroupClosed(name, used);

        if(!(used is IFieldSymbol || used is IPropertySymbol || used is IEventSymbol) || name.Parent is NameColonSyntax)
            return true;

        // nothing can hide a member of an array
        if(used.ContainingType.SpecialType == SpecialType.System_Array)
            return true;

        // a type has one member of a name, so only the types before it can have another
        return !IsExtension(used) && IsFoundAlike(name, used.ContainingType, true);
    }

    // whether a method that is named but not called, and so gives a delegate its signature, stays the same one
    private bool IsGroupClosed(SyntaxNode name, ISymbol method)
    {
        var group = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;

        // what is called is looked at with its call
        if(group.Parent is InvocationExpressionSyntax || name.Parent is MemberBindingExpressionSyntax)
            return true;

        // nothing can hide a method of an array
        if(method.ContainingType.SpecialType == SpecialType.System_Array)
            return true;

        // "var a = b.M" does not compile with a second signature, so only the types before the one with the method matter
        if(group.Parent is EqualsValueClauseSyntax && !IsExtension(method))
            return IsFoundAlike(name, method.ContainingType, true);

        return IsMemberClosed(name, method, false);
    }

    private bool IsLocalClosed(ISymbol local, HashSet<ISymbol> seen)
    {
        var node = local.DeclaringSyntaxReferences[0].GetSyntax();
        var isPart = node.Parent is ParenthesizedVariableDesignationSyntax;

        while(node is VariableDesignationSyntax)
        {
            node = node.Parent;
        }

        if(node is PatternSyntax pattern)
            return HasType(pattern) || (!isPart && !IsInPattern(pattern) && AreTypesClosed(_declarations.SourcesOf(local), seen));

        if(node is DeclarationExpressionSyntax declaration && declaration.Type.IsVar)
        {
            if(VariableDeclarations.IsOut(declaration))
                return AreArgumentsClosed(declaration.Parent.Parent, seen);

            if(!IsTakenApartAlike(declaration))
                return false;
        }

        if(node is ForEachStatementSyntax loop && VariableTypeChecks.IsVar(loop.Type) && !IsLoopClosed(loop))
            return false;

        return AreTypesClosed(_declarations.SourcesOf(local), seen);
    }

    private static bool HasType(PatternSyntax pattern)
    {
        return pattern is DeclarationPatternSyntax || (pattern is RecursivePatternSyntax whole && whole.Type != null);
    }

    // whether a pattern is for a member, a part or an element of what is matched
    private static bool IsInPattern(PatternSyntax pattern)
    {
        for(var node = pattern.Parent; node is PatternSyntax || node is SubpatternSyntax; node = node.Parent)
        {
            if(node is SubpatternSyntax || node is ListPatternSyntax)
                return true;
        }

        return false;
    }

    // whether a deconstruction keeps its methods, and the loop it is in its elements
    private bool IsTakenApartAlike(DeclarationExpressionSyntax part)
    {
        var target = VariableDeclarations.TargetOf(part, new Stack<int>());

        if(target.Parent is ForEachVariableStatementSyntax loop)
            return IsLoopClosed(loop) && AreMethodsClosed(_model.GetForEachStatementInfo(loop).ElementType, _model.GetDeconstructionInfo(loop));

        return target.Parent is AssignmentExpressionSyntax assignment && AreMethodsClosed(_model.GetTypeInfo(assignment.Right).Type, _model.GetDeconstructionInfo(assignment));
    }

    private static bool AreMethodsClosed(ITypeSymbol whole, DeconstructionInfo info)
    {
        if(info.Method != null && !IsMethodClosed(whole, info.Method))
            return false;

        for(var i = 0; !info.Nested.IsDefault && i < info.Nested.Length; i++)
        {
            if(!AreMethodsClosed(VariableTypeChecks.PartOf(whole, info, i), info.Nested[i]))
                return false;
        }

        return true;
    }

    private bool IsLoopClosed(CommonForEachStatementSyntax loop)
    {
        var type = TypeOf(loop.Expression);
        var info = _model.GetForEachStatementInfo(loop);

        if(type is IArrayTypeSymbol)
            return true;

        return IsMethodClosed(type, info.GetEnumeratorMethod) && IsKnown(info.GetEnumeratorMethod.ReturnType);
    }

    // the elements of a list in brackets have the type that a loop over the list gives
    private bool IsListKnown(SyntaxNode list)
    {
        return IsKnown(_model.GetTypeInfo(list).ConvertedType);
    }

    // whether no other file can add a member to a type or to one it inherits from
    private bool IsKnown(ITypeSymbol type)
    {
        if(type is INamedTypeSymbol || type is ITypeParameterSymbol)
            return VariableTypeChecks.AreMembersClosed(type, _model.Compilation.ObjectType, false);

        return type != null;
    }

    // whether the method that is called on a type without its name being written stays the same one
    private static bool IsMethodClosed(ITypeSymbol type, ISymbol method)
    {
        if(method == null || IsExtension(method))
            return false;

        var first = FirstOf(method);

        return first != null && VariableTypeChecks.AreMembersClosed(type, first.ContainingType, false);
    }

    private bool IsMemberClosed(SyntaxNode call, ISymbol member, bool isExact)
    {
        // what a function pointer calls has one signature, and is in no type
        if(member.ContainingType == null)
            return true;

        if(member is IMethodSymbol method)
        {
            // a local function and a delegate have one signature
            if(method.MethodKind == MethodKind.LocalFunction || method.MethodKind == MethodKind.DelegateInvoke)
                return true;

            if(method.MethodKind == MethodKind.Constructor)
                return isExact || !VariableTypeChecks.IsOpenType(method.ContainingType);

            if(method.MethodKind == MethodKind.ReducedExtension)
                return false;
        }

        // any file can declare another extension
        if(member.ContainingType.TypeKind == TypeKind.Extension)
            return false;

        var first = FirstOf(member);

        return first != null && IsFoundAlike(call, first.ContainingType, isExact);
    }

    private static bool IsExtension(ISymbol member)
    {
        return (member is IMethodSymbol method && method.IsExtensionMethod) || (member.ContainingType != null && member.ContainingType.TypeKind == TypeKind.Extension);
    }

    // an override is chosen where the member was first declared, among the members there; null when that is not known
    private static ISymbol FirstOf(ISymbol member)
    {
        while(member != null && member.IsOverride)
        {
            member = member is IPropertySymbol property ? property.OverriddenProperty : ((IMethodSymbol)member).OverriddenMethod;
        }

        return member;
    }

    /// <summary>
    /// Whether a name, or the call it is for, is still looked up as far as the type that declares the member.
    /// </summary>
    /// <param name="place">The name, or the call.</param>
    /// <param name="declaring">The type that declares the member.</param>
    /// <param name="isExact">Whether it does not matter what else that type has.</param>
    private bool IsFoundAlike(SyntaxNode place, INamedTypeSymbol declaring, bool isExact)
    {
        var receiver = LookedUpOn(place);

        if(receiver != null)
            return VariableTypeChecks.AreMembersClosed(TypeOf(receiver), declaring, isExact);

        // a bare name is looked up in the type around the call, then in the one around that
        var enclosing = _model.GetEnclosingSymbol(place.SpanStart);

        for(var type = enclosing == null ? null : enclosing.ContainingType; type != null; type = type.ContainingType)
        {
            if(!VariableTypeChecks.AreMembersClosed(type, declaring, isExact))
                return false;

            if(VariableTypeChecks.IsOrInherits(type, declaring))
                return true;
        }

        return isExact || !VariableTypeChecks.IsOpenType(declaring);
    }

    // the type in which something after an expression is looked up
    private ITypeSymbol TypeOf(ExpressionSyntax receiver)
    {
        var type = _model.GetSymbolInfo(receiver).Symbol is ITypeSymbol owner ? owner : _model.GetTypeInfo(receiver).Type;

        // "a?.M()" on an "S?" is looked up in S
        return type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? named.TypeArguments[0] : type;
    }

    // what an indexer, or a name alone or in a call, is looked up on; null for a bare name
    private static ExpressionSyntax LookedUpOn(SyntaxNode place)
    {
        if(place is ElementAccessExpressionSyntax element)
            return element.Expression;

        if(InitializerOf(place) is InitializerExpressionSyntax initializer)
            return OwnerOf(initializer);

        var name = place is InvocationExpressionSyntax call ? call.Expression : place;

        if(name.Parent is MemberAccessExpressionSyntax whole && whole.Name == name)
            return whole.Expression;

        if(name is MemberAccessExpressionSyntax access)
            return access.Expression;

        return name is SimpleNameSyntax && !(name.Parent is MemberBindingExpressionSyntax) ? null : VariableTypeChecks.ReceiverOf((ExpressionSyntax)name);
    }

    // the "{ ... }" that something is set in: the "[b]" and the "B" of "new A { [b] = c, B = c }"
    private static InitializerExpressionSyntax InitializerOf(SyntaxNode set)
    {
        return set.Parent is AssignmentExpressionSyntax assignment && assignment.Left == set ? assignment.Parent as InitializerExpressionSyntax : null;
    }

    private static ExpressionSyntax OwnerOf(InitializerExpressionSyntax initializer)
    {
        return initializer.Parent is AssignmentExpressionSyntax outer ? outer.Left : initializer.Parent as ExpressionSyntax;
    }
}