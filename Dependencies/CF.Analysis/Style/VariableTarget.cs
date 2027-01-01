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
/// deconstruction that no other file can take the place of. Any other place counts as one that can change. What "new(...)"
/// is given helps to choose the constructor, so that has to be known in the same way.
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
    /// change the type that "new(...)" gets, or the types of what that is given.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="member">The method or the indexer it chooses.</param>
    /// <param name="isExact">Whether none that is added to the type of that member can be better.</param>
    public bool IsClosed(SyntaxNode call, ISymbol member, bool isExact)
    {
        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        if(!IsClosed(call, member, isExact, seen))
            return false;

        if(!(call is ImplicitObjectCreationExpressionSyntax creation) || !HasRival((IMethodSymbol)member))
            return true;

        return IsGivenClosed(creation.ArgumentList, seen);
    }

    /// <summary>
    /// Whether no file that the model does not hold can give a value another type through a partial type: with a better
    /// overload of a call, or a member that hides an inherited one, in the value or in what a variable in it has its type from.
    /// </summary>
    /// <param name="value">The value of a variable.</param>
    public bool IsValueClosed(ExpressionSyntax value)
    {
        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var pending = new Stack<ExpressionSyntax>();

        pending.Push(value);

        while(pending.TryPop(out var source))
        {
            foreach(var part in VariableTypeChecks.PartsBehind(source, _model))
            {
                if(!IsPartKept(part))
                    return false;

                if(!(part is SimpleNameSyntax))
                    continue;

                var used = _model.GetSymbolInfo(part).Symbol;

                if(used is ILocalSymbol && seen.Add(used) && !IsLocalKept(used, pending))
                    return false;

                if(used is IParameterSymbol && seen.Add(used) && !IsParameterKept(used, pending))
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether no other file can change, through a partial type, the methods whose names are not written that give a variable
    /// its type: those of a loop or a deconstruction. For an "out" variable it is the call.
    /// </summary>
    /// <param name="holder">The loop, or the declaration in an expression. Any other declaration has none.</param>
    public bool IsGivenOutAlike(SyntaxNode holder)
    {
        if(holder is ForEachStatementSyntax loop)
            return IsLoopClosed(loop, true);

        if(!(holder is DeclarationExpressionSyntax declaration))
            return true;

        if(VariableDeclarations.IsOut(declaration))
            return IsOverloadClosed(declaration.Parent.Parent.Parent, (BaseArgumentListSyntax)declaration.Parent.Parent);

        return IsTakenApartAlike(declaration, true);
    }

    // whether a part of a value stays, apart from the variables in it
    private bool IsPartKept(SyntaxNode part)
    {
        if(VariableTypeChecks.IsCall(part))
            return IsOverloadClosed(part, VariableTypeChecks.ArgumentsOf(part));

        if(VariableTypeChecks.IsOperator(part))
            return part.IsKind(SyntaxKind.AddressOfExpression) || AreOperandTypesKnown(part) || IsOperatorExact(part);

        return !(part is SimpleNameSyntax) || IsMemberKept(part);
    }

    /// <summary>
    /// Whether no other file can add a better overload to a partial type that a call is looked up in, nor hide what the type
    /// inherits. Extensions that any file can declare do not count here, as then no call of one would be known.
    /// </summary>
    private bool IsOverloadClosed(SyntaxNode call, BaseArgumentListSyntax arguments)
    {
        var member = _model.GetSymbolInfo(call).Symbol;

        // an element of an array has no indexer
        if(member == null || arguments == null)
            return true;

        // a method of the type itself comes before an extension
        if(IsExtension(member) && VariableTypeChecks.LookedUpOn(call) is ExpressionSyntax receiver)
            return IsKnown(TypeOf(receiver));

        return IsMemberClosed(call, member, _declarations.IsExact(arguments, member));
    }

    // whether an operator takes its operands just as they are, so that none that is added fits better
    private bool IsOperatorExact(SyntaxNode node)
    {
        if(!(_model.GetSymbolInfo(node).Symbol is IMethodSymbol method))
            return false;

        var index = 0;

        foreach(var operand in node.ChildNodes())
        {
            if(index >= method.Parameters.Length || !VariableTypeSafety.SameType(method.Parameters[index].Type, TypeOf((ExpressionSyntax)operand)))
                return false;

            index++;
        }

        return true;
    }

    /// <summary>
    /// Whether no other file can hide a member that is named in a value. A method that is not called counts as well, but not
    /// the other overloads it can get in its own type.
    /// </summary>
    private bool IsMemberKept(SyntaxNode name)
    {
        var used = _model.GetSymbolInfo(name).Symbol;

        // what is called is looked at with its call
        if(used is IMethodSymbol ? IsCalled(name) : !IsNamedMember(name, used))
            return true;

        if(IsExtension(used) && VariableTypeChecks.LookedUpOn(name) is ExpressionSyntax receiver)
            return IsKnown(TypeOf(receiver));

        return used.ContainingType == null || IsFoundAlike(name, used.ContainingType, true);
    }

    // whether the methods stay that give a local variable its type; the expressions that do are left to be looked at
    private bool IsLocalKept(ISymbol local, Stack<ExpressionSyntax> pending)
    {
        var holder = VariableDeclarations.HolderOf(local);
        var sources = _declarations.SourcesOf(local);

        if(holder is PatternSyntax pattern)
        {
            if(!IsMatchedAlike(pattern, sources.Count > 0 ? sources[0] : null))
                return false;
        }
        else if(sources != null && sources.Count > 0 && !IsGivenOutAlike(holder))
        {
            return false;
        }

        // null comes from a call for which no method fits, which is no question of partial types
        for(var i = 0; sources != null && i < sources.Count; i++)
        {
            pending.Push(sources[i]);
        }

        return true;
    }

    // the same for the parameter of a lambda without its type, which comes from what the lambda is given to
    private bool IsParameterKept(ISymbol parameter, Stack<ExpressionSyntax> pending)
    {
        var owners = parameter.ContainingSymbol.DeclaringSyntaxReferences;

        if(owners.Length == 0)
            return true;

        var lambda = owners[0].GetSyntax();
        var place = GivenTo(lambda);

        if(place is AssignmentExpressionSyntax assignment)
            pending.Push(assignment.Left);

        if(!(place is BaseArgumentListSyntax arguments))
            return true;

        if(!IsOverloadClosed(arguments.Parent, arguments))
            return false;

        if(arguments.Parent is ExpressionSyntax call && VariableTypeChecks.LookedUpOn(call) is ExpressionSyntax receiver)
            pending.Push(receiver);

        foreach(var argument in arguments.Arguments)
        {
            // what the lambda returns does not give its parameters their types
            if(!argument.Span.Contains(lambda.Span))
                pending.Push(argument.Expression);
        }

        return true;
    }

    /// <summary>
    /// Whether the members, the parts and the elements stay that lead from what is matched to the variable of a pattern.
    /// </summary>
    /// <param name="pattern">The pattern that declares the variable.</param>
    /// <param name="matched">What is matched; null when a type that is written decides.</param>
    private bool IsMatchedAlike(PatternSyntax pattern, ExpressionSyntax matched)
    {
        if(HasType(pattern))
            return true;

        // the model has no type for "var (a, b)"
        if(IsSplit(pattern) && (matched == null || IsInPattern(pattern) || !IsKnown(TypeOf(matched))))
            return false;

        ISymbol member = null;

        for(var node = pattern.Parent; !(node is ExpressionSyntax || node is StatementSyntax); node = node.Parent)
        {
            if(node is SubpatternSyntax part)
                member = part.NameColon == null ? null : _model.GetSymbolInfo(part.NameColon.Name).Symbol;

            if(!(node is RecursivePatternSyntax || node is ListPatternSyntax))
                continue;

            var type = _model.GetTypeInfo(node).ConvertedType;

            if(!IsKnown(type) && (member == null || !VariableTypeChecks.AreMembersClosed(type, member.ContainingType, true)))
                return false;

            // the type that is written decides, and not what is around it
            if(HasType((PatternSyntax)node))
                return true;
        }

        return true;
    }

    // "seen" holds the variables looked at so far, here and below
    private bool IsClosed(SyntaxNode call, ISymbol member, bool isExact, HashSet<ISymbol> seen)
    {
        return IsMemberClosed(call, member, isExact) && IsTargetClosed(call, seen);
    }

    /// <summary>
    /// Whether another constructor can take an "out" variable too, in the type as it is here or in another file. One that
    /// takes none is never chosen instead.
    /// </summary>
    private static bool HasRival(IMethodSymbol constructor)
    {
        if(VariableTypeChecks.IsOpenType(constructor.ContainingType))
            return true;

        foreach(var other in constructor.ContainingType.InstanceConstructors)
        {
            if(SymbolEqualityComparer.Default.Equals(other, constructor))
                continue;

            foreach(var parameter in other.Parameters)
            {
                if(parameter.RefKind == RefKind.Out)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether no other file can change the types of the arguments of "new(...)", nor what those can be converted to.
    /// </summary>
    private bool IsGivenClosed(ArgumentListSyntax arguments, HashSet<ISymbol> seen)
    {
        foreach(var argument in arguments.Arguments)
        {
            // what is given by reference is not converted, and null or a lambda has no type
            if(!argument.RefKindKeyword.IsKind(SyntaxKind.None) || !(_model.GetTypeInfo(argument.Expression).Type is ITypeSymbol given))
                continue;

            if(!IsKnown(given))
                return false;
        }

        return AreTypesClosed(_declarations.SourcesOf(arguments), seen);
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

    /// <summary>
    /// Whether a part of an expression without a type gets it from where the expression goes, or from the parts beside it.
    /// </summary>
    public static bool IsPassedOn(SyntaxNode node)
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

        return IsPlaceClosed(value.Parent, seen);
    }

    // whether a place that is no part of an expression keeps the type it gives
    private bool IsPlaceClosed(SyntaxNode place, HashSet<ISymbol> seen)
    {
        if(place is ReturnStatementSyntax && VariableTypeChecks.LambdaAround(place) is AnonymousFunctionExpressionSyntax lambda)
            return IsReturnClosed(lambda, seen);

        return IsWritten(place);
    }

    /// <summary>
    /// Whether no other file can change the type that a lambda with a body has to return: it is written in the lambda, or the
    /// delegate is known that the lambda goes to. One that goes to a call, or to a variable with "var", counts as open.
    /// </summary>
    private bool IsReturnClosed(AnonymousFunctionExpressionSyntax lambda, HashSet<ISymbol> seen)
    {
        if(lambda is ParenthesizedLambdaExpressionSyntax typed && typed.ReturnType != null)
            return true;

        // as a "Delegate" or an "object" it has its type from what it returns
        var taken = _model.GetTypeInfo(lambda).ConvertedType;

        if(taken == null || taken.TypeKind != TypeKind.Delegate)
            return false;

        var value = PassedOn(lambda);

        if(value != lambda && !IsTypeClosed(value, seen))
            return false;

        if(value.Parent is AssignmentExpressionSyntax assignment)
            return IsAssignedClosed(assignment, seen);

        // the value, the variable and the declaration
        if(value.Parent is EqualsValueClauseSyntax given && given.Parent.Parent is VariableDeclarationSyntax declaration && VariableTypeChecks.IsVar(declaration.Type))
            return false;

        return IsPlaceClosed(value.Parent, seen);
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
            return VariableTypeChecks.LambdaAround(place) == null;

        if(place is ArrayCreationExpressionSyntax || place is StackAllocArrayCreationExpressionSyntax || place is CastExpressionSyntax)
            return true;

        return place is EqualsValueClauseSyntax || place is ArrowExpressionClauseSyntax;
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

        return IsFoundOn(TypeOf(VariableTypeChecks.OwnerOf(initializer)), add, false) && IsTypeClosed(element, seen) && IsOwnerClosed(initializer, seen);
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

        if(VariableTypeChecks.InitializerOf(part) is InitializerExpressionSyntax initializer && !IsOwnerClosed(initializer, seen))
            return false;

        if(VariableTypeChecks.IsOperator(part))
            return AreOperandsKnown(part);

        return !(part is SimpleNameSyntax) || IsNameClosed(part, seen);
    }

    // whether no other file can change what a call chooses; an element of an array has no indexer to choose
    private bool IsChoiceClosed(SyntaxNode call, HashSet<ISymbol> seen)
    {
        var info = _model.GetSymbolInfo(call);

        return info.Symbol == null ? info.CandidateReason == CandidateReason.None : IsClosed(call, info.Symbol, false, seen);
    }

    private bool AreOperandTypesKnown(SyntaxNode node)
    {
        foreach(var operand in node.ChildNodes())
        {
            if(!IsKnown(TypeOf((ExpressionSyntax)operand)))
                return false;
        }

        return true;
    }

    // an operator and "await" use a method of the types they are for
    private bool AreOperandsKnown(SyntaxNode node)
    {
        if(!AreOperandTypesKnown(node))
            return false;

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

        if(!IsNamedMember(name, used))
            return true;

        // a type has one member of a name, so only the types before it can have another
        return !IsExtension(used) && IsFoundAlike(name, used.ContainingType, true);
    }

    // whether a name is that of a field, a property or an event, and is looked up: not as in "(a: 1)" or "new { a = 1 }"
    private static bool IsNamedMember(SyntaxNode name, ISymbol used)
    {
        return (used is IFieldSymbol || used is IPropertySymbol || used is IEventSymbol) && !(name.Parent is NameColonSyntax || name.Parent is NameEqualsSyntax);
    }

    // what is called is looked at with its call
    private static bool IsCalled(SyntaxNode name)
    {
        return GroupOf(name).Parent is InvocationExpressionSyntax || name.Parent is MemberBindingExpressionSyntax;
    }

    // "a.M" for its "M"
    private static SyntaxNode GroupOf(SyntaxNode name)
    {
        return name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
    }

    // whether a method that is named but not called, and so gives a delegate its signature, stays the same one
    private bool IsGroupClosed(SyntaxNode name, ISymbol method)
    {
        if(IsCalled(name))
            return true;

        // "var a = b.M" does not compile with a second signature, so only the types before the one with the method matter
        if(GroupOf(name).Parent is EqualsValueClauseSyntax && !IsExtension(method))
            return IsFoundAlike(name, method.ContainingType, true);

        return IsMemberClosed(name, method, false);
    }

    private bool IsLocalClosed(ISymbol local, HashSet<ISymbol> seen)
    {
        var node = VariableDeclarations.HolderOf(local);

        if(node is PatternSyntax pattern)
            return HasType(pattern) || (!IsSplit(pattern) && !IsInPattern(pattern) && AreTypesClosed(_declarations.SourcesOf(local), seen));

        if(node is DeclarationExpressionSyntax declaration && declaration.Type.IsVar)
        {
            if(VariableDeclarations.IsOut(declaration))
                return AreArgumentsClosed(declaration.Parent.Parent, seen);

            if(!IsTakenApartAlike(declaration, false))
                return false;
        }

        if(node is ForEachStatementSyntax loop && VariableTypeChecks.IsVar(loop.Type) && !IsLoopClosed(loop, false))
            return false;

        return AreTypesClosed(_declarations.SourcesOf(local), seen);
    }

    private static bool HasType(PatternSyntax pattern)
    {
        return pattern is DeclarationPatternSyntax || (pattern is RecursivePatternSyntax whole && whole.Type != null);
    }

    // whether a pattern is "var (a, b)"
    private static bool IsSplit(PatternSyntax pattern)
    {
        return pattern is VarPatternSyntax whole && whole.Designation is ParenthesizedVariableDesignationSyntax;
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

    // whether a deconstruction keeps its methods, and the loop it is in its elements; "isValue" as for IsFoundOn
    private bool IsTakenApartAlike(DeclarationExpressionSyntax part, bool isValue)
    {
        var target = VariableDeclarations.TargetOf(part, new Stack<int>());

        if(target.Parent is ForEachVariableStatementSyntax loop)
            return IsLoopClosed(loop, isValue) && AreMethodsClosed(_model.GetForEachStatementInfo(loop).ElementType, _model.GetDeconstructionInfo(loop), isValue);

        return target.Parent is AssignmentExpressionSyntax assignment && AreMethodsClosed(_model.GetTypeInfo(assignment.Right).Type, _model.GetDeconstructionInfo(assignment), isValue);
    }

    private bool AreMethodsClosed(ITypeSymbol whole, DeconstructionInfo info, bool isValue)
    {
        if(info.Method != null && !IsFoundOn(whole, info.Method, isValue))
            return false;

        for(var i = 0; !info.Nested.IsDefault && i < info.Nested.Length; i++)
        {
            if(!AreMethodsClosed(VariableTypeChecks.PartOf(whole, info, i), info.Nested[i], isValue))
                return false;
        }

        return true;
    }

    private bool IsLoopClosed(CommonForEachStatementSyntax loop, bool isValue)
    {
        var type = TypeOf(loop.Expression);

        if(type is IArrayTypeSymbol)
            return true;

        var info = _model.GetForEachStatementInfo(loop);
        var method = info.GetEnumeratorMethod;

        if(!IsFoundOn(type, method, isValue))
            return false;

        return method == null || IsKnown(method.ReturnType) || (isValue && IsFoundOn(method.ReturnType, info.CurrentProperty, true));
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

    /// <summary>
    /// Whether what is used of a type without its name being written stays the same member.
    /// </summary>
    /// <param name="type">The type it is used of.</param>
    /// <param name="member">The method or the property; null when there is none, as in code with an error.</param>
    /// <param name="isValue">Whether only partial types count, as they do for the type of a value: then an extension stays on a
    /// type that is wholly known, and what a type declares itself stays unless an argument is left out.</param>
    private bool IsFoundOn(ITypeSymbol type, ISymbol member, bool isValue)
    {
        if(isValue && (member == null || IsKnown(type)))
            return true;

        if(member == null || IsExtension(member))
            return false;

        var first = FirstOf(member);
        var leavesOut = member is IMethodSymbol method && method.Parameters.Length > 0 && method.Parameters[method.Parameters.Length - 1].IsOptional;

        return first != null && VariableTypeChecks.AreMembersClosed(type, first.ContainingType, isValue && !leavesOut);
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
        var receiver = VariableTypeChecks.LookedUpOn(place);

        if(receiver != null)
        {
            var type = TypeOf(receiver);

            // "a->b" is looked up in what "a" points to
            return VariableTypeChecks.AreMembersClosed(type is IPointerTypeSymbol pointer ? pointer.PointedAtType : type, declaring, isExact);
        }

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
}