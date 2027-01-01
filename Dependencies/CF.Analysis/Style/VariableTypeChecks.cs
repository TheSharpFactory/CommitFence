using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the variables of one source file that are declared with their type where "var" is asked for, IDE0007, or with "var"
/// where the type is, IDE0008, in a single pass.
/// </summary>
/// <remarks>
/// A variable is only told when the change keeps its type. Where it depends on code the model does not hold, and a check
/// that is on would ask for the change, the result says so instead.
/// </remarks>
internal sealed class VariableTypeChecks
{
    private static string VarName { get; } = "var";

    private readonly SemanticModel _model;
    private readonly VariableOptions _options;
    private readonly VariableResult _result = new VariableResult();

    // knows where the variables of the file get their type from, however they are declared, and tells them
    private readonly VariableDeclarations _declarations;

    // what IsInferred keeps for the file
    private readonly HashSet<ISymbol> _settled = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

    private VariableTypeChecks(SemanticModel model, VariableOptions options)
    {
        _model = model;
        _options = options;
        _declarations = new VariableDeclarations(model, options, _result);
    }

    /// <summary>
    /// Finds the variables that are not declared as their preference asks. With every check off the file is not looked at.
    /// </summary>
    /// <param name="model">The model the file's analysis already has.</param>
    /// <param name="options">The checks as they hold for the file.</param>
    /// <returns>The places, and whether a variable was left out for want of evidence.</returns>
    public static VariableResult Find(SemanticModel model, VariableOptions options)
    {
        if(options.AreAllOff)
            return new VariableResult();

        var checks = new VariableTypeChecks(model, options);
        checks.CheckFile();

        return checks._result;
    }

    /// <summary>
    /// Whether "var" is written for a type, "ref" and "scoped" aside.
    /// </summary>
    public static bool IsVar(TypeSyntax type)
    {
        while(type is ScopedTypeSyntax || type is RefTypeSyntax)
        {
            type = type is ScopedTypeSyntax scoped ? scoped.Type : ((RefTypeSyntax)type).Type;
        }

        return type.IsVar;
    }

    /// <summary>
    /// The variables that the type of a value can rest on. A part with a type of its own, such as a cast, has none.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>The local variables, each of them once.</returns>
    public static HashSet<ISymbol> LocalsBehind(ExpressionSyntax value, SemanticModel model)
    {
        var locals = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        foreach(var part in PartsBehind(value, model))
        {
            if(part is IdentifierNameSyntax && model.GetSymbolInfo(part).Symbol is ILocalSymbol local)
                locals.Add(local);
        }

        return locals;
    }

    /// <summary>
    /// The parts of a value that its type can rest on, with the value itself: none when it has a type of its own.
    /// </summary>
    public static List<SyntaxNode> PartsBehind(ExpressionSyntax value, SemanticModel model)
    {
        var parts = new List<SyntaxNode>();
        var pending = new Stack<SyntaxNode>();

        pending.Push(value);

        while(pending.TryPop(out var node))
        {
            if(HasFixedType(node, model))
                continue;

            parts.Add(node);

            foreach(var part in node.ChildNodes())
            {
                if(CanDecideType(part))
                    pending.Push(part);
            }
        }

        return parts;
    }

    /// <summary>
    /// What a variable in a pattern gets its type from: the expression that is matched.
    /// </summary>
    /// <param name="pattern">The pattern that declares the variable.</param>
    /// <param name="model">The model of the file.</param>
    /// <param name="path">The parts that lead to the variable, the outermost on top. Those around the pattern are added, and
    /// those inside a member or an element are dropped, as they are no parts of the expression.</param>
    /// <returns>Null when a type that is written decides instead: that of the pattern or of one around it.</returns>
    public static ExpressionSyntax MatchedBy(PatternSyntax pattern, SemanticModel model, Stack<int> path)
    {
        if(NamesType(pattern, model))
            return null;

        SyntaxNode part = pattern;

        for(var node = pattern.Parent; node != null; node = node.Parent)
        {
            if(node is IsPatternExpressionSyntax test)
                return test.Expression;

            if(node is SwitchStatementSyntax statement)
                return statement.Expression;

            if(node is SwitchExpressionSyntax selection)
                return selection.GoverningExpression;

            if(node is RecursivePatternSyntax whole && NamesType(whole, model))
                return null;

            // what follows "and" only sees what the first pattern lets through
            if(node is BinaryPatternSyntax both && both.Right == part && NamesType(both.Left, model))
                return null;

            if(node is PositionalPatternClauseSyntax parts)
            {
                path.Push(parts.Subpatterns.IndexOf((SubpatternSyntax)part));
            }
            else if(node is PropertyPatternClauseSyntax || node is ListPatternSyntax)
            {
                path.Clear();
            }

            part = node;
        }

        return null;
    }

    /// <summary>
    /// Whether every type in which a member is looked up, before or together with the one that declares it, is wholly known.
    /// </summary>
    /// <param name="type">The type the member is looked up in.</param>
    /// <param name="declaring">The type that declares it.</param>
    /// <param name="isExact">Whether it does not matter what else the declaring type has.</param>
    /// <returns>False when another file can add a member that counts.</returns>
    public static bool AreMembersClosed(ITypeSymbol type, INamedTypeSymbol declaring, bool isExact)
    {
        if(type is ITypeParameterSymbol parameter)
        {
            foreach(var constraint in parameter.ConstraintTypes)
            {
                if(!AreMembersClosed(constraint, declaring, isExact))
                    return false;
            }

            return true;
        }

        // no file can add a member to an array, and an extension is in neither of these types
        if(type is IArrayTypeSymbol)
            return declaring.SpecialType == SpecialType.System_Array || declaring.SpecialType == SpecialType.System_Object;

        if(!(type is INamedTypeSymbol))
            return false;

        for(var current = (INamedTypeSymbol)type; current != null; current = current.BaseType)
        {
            var isDeclaring = IsSameDefinition(current, declaring);

            if(IsOpenType(current) && !(isDeclaring && isExact))
                return false;

            // a method that fits hides those of the base types
            if(isDeclaring)
                return true;
        }

        // an interface has its members from others
        foreach(var inherited in type.AllInterfaces)
        {
            if(type.TypeKind == TypeKind.Interface && IsOpenType(inherited) && !(isExact && IsSameDefinition(inherited, declaring)))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a type is another one or has it as a base type, whatever their type arguments are.
    /// </summary>
    public static bool IsOrInherits(INamedTypeSymbol type, INamedTypeSymbol other)
    {
        for(var current = type; current != null; current = current.BaseType)
        {
            if(IsSameDefinition(current, other))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a type does not resolve, or can have members in another file.
    /// </summary>
    public static bool IsOpenType(INamedTypeSymbol type)
    {
        if(type.TypeKind == TypeKind.Error)
            return true;

        foreach(var reference in type.DeclaringSyntaxReferences)
        {
            if(reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The parameter an argument is for, or null when a method or an indexer has none for it.
    /// </summary>
    public static IParameterSymbol ParameterOf(ISymbol member, ArgumentSyntax argument)
    {
        var parameters = member is IPropertySymbol indexer ? indexer.Parameters : ((IMethodSymbol)member).Parameters;

        if(argument.NameColon == null)
        {
            var index = ((BaseArgumentListSyntax)argument.Parent).Arguments.IndexOf(argument);

            return index < parameters.Length ? parameters[index] : null;
        }

        foreach(var parameter in parameters)
        {
            if(string.CompareOrdinal(parameter.Name, argument.NameColon.Name.Identifier.ValueText) == 0)
                return parameter;
        }

        return null;
    }

    /// <summary>
    /// The type of a part of what is deconstructed: what its Deconstruct method gives out, or an element of a tuple.
    /// </summary>
    /// <param name="whole">The type that is deconstructed.</param>
    /// <param name="info">How that is done.</param>
    /// <param name="index">Which part it is.</param>
    /// <returns>Null when neither is known.</returns>
    public static ITypeSymbol PartOf(ITypeSymbol whole, DeconstructionInfo info, int index)
    {
        if(info.Method != null)
        {
            // an extension also has what it is called on
            var first = info.Method.Parameters.Length - info.Nested.Length;

            return info.Method.Parameters[first + index].Type;
        }

        return whole is INamedTypeSymbol named && named.IsTupleType && index < named.TupleElements.Length ? named.TupleElements[index].Type : null;
    }

    /// <summary>
    /// Whether a method, a constructor or an indexer is chosen by the arguments of a node.
    /// </summary>
    public static bool IsCall(SyntaxNode node)
    {
        if(node is ConstructorInitializerSyntax || node is PrimaryConstructorBaseTypeSyntax)
            return true;

        // "a[b]" and the "[b]" of "a?[b]"
        if(node is ElementAccessExpressionSyntax || node is ElementBindingExpressionSyntax)
            return true;

        return node is InvocationExpressionSyntax || node is BaseObjectCreationExpressionSyntax;
    }

    /// <summary>
    /// Whether a node is an operator or an "await", which use a method of the types they are for. "??" uses none.
    /// </summary>
    public static bool IsOperator(SyntaxNode node)
    {
        return node is PrefixUnaryExpressionSyntax || node is AwaitExpressionSyntax || (node is BinaryExpressionSyntax && !node.IsKind(SyntaxKind.CoalesceExpression));
    }

    /// <summary>
    /// What a method is called with or an indexer is used with, or null for any other expression.
    /// </summary>
    public static BaseArgumentListSyntax ArgumentsOf(SyntaxNode call)
    {
        if(call is InvocationExpressionSyntax invocation)
            return invocation.ArgumentList;

        if(call is ElementAccessExpressionSyntax element)
            return element.ArgumentList;

        return call is ElementBindingExpressionSyntax binding ? binding.ArgumentList : null;
    }

    /// <summary>
    /// What stands before the "?" for the M of "a?.M()": "a", and ".B" for that of "a?.B?.M()"; null for any other
    /// expression. "a?[b]" and "a?.B = b" have one as well.
    /// </summary>
    public static ExpressionSyntax ReceiverOf(ExpressionSyntax call)
    {
        SyntaxNode child = call;

        for(var node = call.Parent; node is ExpressionSyntax; node = node.Parent)
        {
            if(node is ConditionalAccessExpressionSyntax access && access.WhenNotNull == child)
                return access.Expression;

            child = node;
        }

        return null;
    }

    /// <summary>
    /// What an indexer, or a name alone or in a call, is looked up on; null for a bare name.
    /// </summary>
    public static ExpressionSyntax LookedUpOn(SyntaxNode place)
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

        return name is SimpleNameSyntax && !(name.Parent is MemberBindingExpressionSyntax) ? null : ReceiverOf((ExpressionSyntax)name);
    }

    /// <summary>
    /// The "{ ... }" that something is set in: the "[b]" and the "B" of "new A { [b] = c, B = c }".
    /// </summary>
    public static InitializerExpressionSyntax InitializerOf(SyntaxNode set)
    {
        return set.Parent is AssignmentExpressionSyntax assignment && assignment.Left == set ? assignment.Parent as InitializerExpressionSyntax : null;
    }

    /// <summary>
    /// What the "{ ... }" belongs to: the "new A", or the "B" of "B = { ... }".
    /// </summary>
    public static ExpressionSyntax OwnerOf(InitializerExpressionSyntax initializer)
    {
        return initializer.Parent is AssignmentExpressionSyntax outer ? outer.Left : initializer.Parent as ExpressionSyntax;
    }

    /// <summary>
    /// The lambda or the "delegate { }" that a statement is in, or null when a member or a local function is nearer.
    /// </summary>
    public static AnonymousFunctionExpressionSyntax LambdaAround(SyntaxNode statement)
    {
        for(var node = statement; node != null && !(node is MemberDeclarationSyntax || node is LocalFunctionStatementSyntax); node = node.Parent)
        {
            if(node is AnonymousFunctionExpressionSyntax lambda)
                return lambda;
        }

        return null;
    }

    /// <summary>
    /// What is chosen together with a call. The parameters of a lambda that are written without a type have one for each
    /// method the lambda can be given to, so the call can decide which of those fits. The same goes for a query. A lambda that
    /// another one returns goes where that one is given to.
    /// </summary>
    /// <returns>The outermost call that is given such a lambda, or the lambda when it goes elsewhere; the query; or else the
    /// call itself. Two calls with the same answer can decide together.</returns>
    public static SyntaxNode ChosenWith(SyntaxNode call)
    {
        var outermost = call;
        var isGiven = false;

        // from the "return" of a lambda up to the function it is in, the statements in between do not matter
        var isReturned = false;

        for(var node = call.Parent; node != null && !(node is MemberDeclarationSyntax); node = node.Parent)
        {
            if(node is AnonymousFunctionExpressionSyntax)
                isReturned = false;

            if(node is QueryExpressionSyntax || (node is LambdaExpressionSyntax lambda && VariableTypeSafety.NeedsTarget(lambda)))
            {
                outermost = node;
                isGiven = node is LambdaExpressionSyntax;
            }
            else if(isGiven && IsCall(node))
            {
                outermost = node;
                isGiven = false;
            }
            else if(node is ReturnStatementSyntax)
            {
                isReturned = isGiven;
            }
            else if(node is LocalFunctionStatementSyntax || (node is StatementSyntax && !isReturned))
            {
                isGiven = false;
                isReturned = false;
            }
        }

        return outermost;
    }

    /// <summary>
    /// Whether what a variable gets its type from can be another type once something else is chosen: it uses a variable that
    /// is declared in there, such as the parameter of a lambda. A value that uses none stays what it is.
    /// </summary>
    /// <param name="variable">The type of the variable as written, or its declaration.</param>
    /// <param name="chosen">What <see cref="ChosenWith" /> gives for it.</param>
    /// <param name="model">The model of the file.</param>
    public static bool RestsOnChoice(SyntaxNode variable, SyntaxNode chosen, SemanticModel model)
    {
        // a lambda that is given to no call has its parameters from the only type it can have
        if(!IsCall(chosen) && !(chosen is QueryExpressionSyntax))
            return false;

        foreach(var node in ValueOf(variable).DescendantNodesAndSelf())
        {
            if(!(node is IdentifierNameSyntax))
                continue;

            var used = model.GetSymbolInfo(node).Symbol;

            if(!(used is IParameterSymbol || used is ILocalSymbol || used is IRangeVariableSymbol) || used.DeclaringSyntaxReferences.Length == 0)
                continue;

            if(chosen.Span.Contains(used.DeclaringSyntaxReferences[0].Span))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The least code around a node that can be bound by itself: a statement with nothing but an expression, the expression a
    /// larger statement starts with, or what gives a member its value. "new(...)" has no type by itself, so it is bound with
    /// the statement that gives it one, and so is the expression around it that "yield return" or the variable of a "for"
    /// gives one. What a lambda returns has its type from where the lambda goes, so that is bound as well.
    /// </summary>
    public static SyntaxNode RootOf(SyntaxNode start)
    {
        ExpressionSyntax expression = null;
        var isInNew = false;

        // whether the last expression has a "new(...)" that gets its type from what is around that expression
        var needsType = false;

        for(var node = start; node != null; node = node.Parent)
        {
            if(node is ImplicitObjectCreationExpressionSyntax)
            {
                isInNew = true;
                needsType = true;
            }
            else if(node is ExpressionSyntax && !VariableTarget.IsPassedOn(node) && !(node is CollectionExpressionSyntax))
            {
                needsType = false;
            }

            if(needsType && node is ReturnStatementSyntax && LambdaAround(node) is AnonymousFunctionExpressionSyntax lambda)
            {
                expression = lambda;
                node = lambda;

                continue;
            }

            if(node is YieldStatementSyntax && isInNew)
                return node;

            if(node is StatementSyntax statement)
                return RootInStatement(statement, start, expression, needsType);

            if(IsMemberValue(node))
                return node;

            if(node is ExpressionSyntax larger)
                expression = larger;
        }

        return null;
    }

    /// <summary>
    /// A variable declared the other way: "var" for its type, or the type the model has for its "var".
    /// </summary>
    /// <param name="variable">The type as written, or "var"; the whole declaration for "var (a, b)".</param>
    /// <param name="model">The model of the file.</param>
    public static SyntaxNode Changed(SyntaxNode variable, SemanticModel model)
    {
        if(variable is DeclarationExpressionSyntax whole)
            return WrittenOut(whole.Designation, model);

        var type = (TypeSyntax)variable;

        if(!type.IsVar)
            return SyntaxFactory.IdentifierName(VarName);

        // the word "var" itself can have no type in "new(out var a)", while the declaration does
        return Written(model.GetTypeInfo(type.Parent is DeclarationExpressionSyntax declaration ? declaration : type).Type);
    }

    /// <summary>
    /// A model of changed code in the place of what <see cref="RootOf" /> gives, without a new compilation.
    /// </summary>
    /// <param name="original">The model of the file.</param>
    /// <param name="position">Where the code stands.</param>
    /// <param name="changed">The changed code.</param>
    /// <returns>Null when the code cannot be bound there.</returns>
    public static SemanticModel ModelOf(SemanticModel original, int position, SyntaxNode changed)
    {
        SemanticModel model = null;

        if(changed is StatementSyntax statement)
        {
            original.TryGetSpeculativeSemanticModel(position, statement, out model);
        }
        else if(changed is ArrowExpressionClauseSyntax arrow)
        {
            original.TryGetSpeculativeSemanticModel(position, arrow, out model);
        }
        else if(changed is EqualsValueClauseSyntax value)
        {
            original.TryGetSpeculativeSemanticModel(position, value, out model);
        }
        else if(changed is ConstructorInitializerSyntax initializer)
        {
            original.TryGetSpeculativeSemanticModel(position, initializer, out model);
        }
        else if(changed is PrimaryConstructorBaseTypeSyntax baseType)
        {
            original.TryGetSpeculativeSemanticModel(position, baseType, out model);
        }

        return model;
    }

    /// <summary>
    /// What <see cref="RootOf" /> gives once it reaches a statement: the statement itself or the expression it starts with.
    /// </summary>
    /// <param name="statement">The statement around the node.</param>
    /// <param name="start">The node.</param>
    /// <param name="expression">The largest expression around the node within the statement; null when there is none.</param>
    /// <param name="needsType">Whether that expression has a "new(...)" that gets its type from the statement.</param>
    private static SyntaxNode RootInStatement(StatementSyntax statement, SyntaxNode start, ExpressionSyntax expression, bool needsType)
    {
        if(statement is ExpressionStatementSyntax || statement is LocalDeclarationStatementSyntax || statement is ReturnStatementSyntax)
            return statement;

        if(needsType && statement is ForStatementSyntax loop && loop.Declaration != null && loop.Declaration.Span.Contains(start.Span))
            return statement;

        return VariableTypeSafety.WithoutParentheses(expression) is ImplicitObjectCreationExpressionSyntax ? statement : expression;
    }

    // whether a node is what gives a member its value, or what a constructor hands on: nothing around it is bound with it
    private static bool IsMemberValue(SyntaxNode node)
    {
        if(node is ArrowExpressionClauseSyntax || node is ConstructorInitializerSyntax || node is PrimaryConstructorBaseTypeSyntax)
            return true;

        return node is EqualsValueClauseSyntax && !(node.Parent.Parent.Parent is StatementSyntax);
    }

    // "(int a, (string b, var _))" for "(a, (b, _))"
    private static ExpressionSyntax WrittenOut(VariableDesignationSyntax designation, SemanticModel model)
    {
        if(designation is ParenthesizedVariableDesignationSyntax group)
        {
            var parts = new List<ArgumentSyntax>();

            foreach(var part in group.Variables)
            {
                parts.Add(SyntaxFactory.Argument(WrittenOut(part, model)));
            }

            return SyntaxFactory.TupleExpression(SyntaxFactory.SeparatedList(parts));
        }

        TypeSyntax type = SyntaxFactory.IdentifierName(VarName);

        if(designation is SingleVariableDesignationSyntax single)
            type = Written(((ILocalSymbol)model.GetDeclaredSymbol(single)).Type);

        return SyntaxFactory.DeclarationExpression(type.WithTrailingTrivia(SyntaxFactory.Space), designation);
    }

    private static TypeSyntax Written(ITypeSymbol type)
    {
        return SyntaxFactory.ParseTypeName(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
    }

    // the value of a local variable, what is taken apart, or the collection of a loop
    private static ExpressionSyntax ValueOf(SyntaxNode variable)
    {
        var node = variable.Parent;

        while(!(node is VariableDeclarationSyntax || node is AssignmentExpressionSyntax || node is CommonForEachStatementSyntax))
        {
            node = node.Parent;
        }

        if(node is VariableDeclarationSyntax declaration)
            return declaration.Variables[0].Initializer.Value;

        return node is AssignmentExpressionSyntax assignment ? assignment.Right : ((CommonForEachStatementSyntax)node).Expression;
    }

    // whether a pattern gives a type to what it matches: "Thing a", "Thing { }", "Thing", also beside "and"
    private static bool NamesType(PatternSyntax pattern, SemanticModel model)
    {
        while(pattern is ParenthesizedPatternSyntax parenthesized)
        {
            pattern = parenthesized.Pattern;
        }

        if(pattern is BinaryPatternSyntax both)
            return both.IsKind(SyntaxKind.AndPattern) && (NamesType(both.Left, model) || NamesType(both.Right, model));

        // beside "and" the name of a type is written as a constant is
        if(pattern is ConstantPatternSyntax constant)
            return model.GetSymbolInfo(constant.Expression).Symbol is ITypeSymbol;

        return pattern is DeclarationPatternSyntax || pattern is TypePatternSyntax || (pattern is RecursivePatternSyntax whole && whole.Type != null);
    }

    private static bool IsSameDefinition(INamedTypeSymbol type, INamedTypeSymbol other)
    {
        return SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, other.OriginalDefinition);
    }

    // what is made, cast to, compared or named is of the same type whatever the variables in it are
    private static bool HasFixedType(SyntaxNode node, SemanticModel model)
    {
        if(node is BaseObjectCreationExpressionSyntax || node is ArrayCreationExpressionSyntax || node is StackAllocArrayCreationExpressionSyntax)
            return true;

        if(node is CastExpressionSyntax || node is InterpolatedStringExpressionSyntax || node is IsPatternExpressionSyntax)
            return true;

        if(node.IsKind(SyntaxKind.AsExpression) || node.IsKind(SyntaxKind.LogicalNotExpression))
            return true;

        // the only call that is a constant is "nameof"
        if(node is InvocationExpressionSyntax)
            return model.GetConstantValue(node).HasValue;

        return node is BinaryExpressionSyntax && model.GetTypeInfo(node).Type is ITypeSymbol type && type.SpecialType == SpecialType.System_Boolean;
    }

    // whether the type of an expression can rest on one of its parts: not on a condition, nor on what a lambda does before it returns
    private static bool CanDecideType(SyntaxNode part)
    {
        if(part.Parent is ConditionalExpressionSyntax choice)
            return part != choice.Condition;

        if(part.Parent is SwitchExpressionSyntax selection)
            return part != selection.GoverningExpression;

        if(part is WhenClauseSyntax || part is VariableDeclarationSyntax)
            return false;

        return part is StatementSyntax || part.Parent is ReturnStatementSyntax || !(part.Parent is StatementSyntax);
    }

    private void CheckFile()
    {
        foreach(var node in _model.SyntaxTree.GetRoot().DescendantNodes())
        {
            if(node is LocalDeclarationStatementSyntax local)
            {
                if(!local.IsConst)
                    CheckLocal(local.Declaration, local.Span);
            }
            else if(node is UsingStatementSyntax statement)
            {
                CheckLocal(statement.Declaration, TextSpan.FromBounds(statement.UsingKeyword.SpanStart, statement.CloseParenToken.Span.End));
            }
            else if(node is ForStatementSyntax loop && loop.Declaration != null)
            {
                CheckLocal(loop.Declaration, loop.Declaration.Span);
            }
            else if(node is ForEachStatementSyntax iteration)
            {
                VariableIteration.Check(iteration, _model, _declarations);
            }
            else if(node is DeclarationExpressionSyntax declaration)
            {
                _declarations.Check(declaration);
            }
        }
    }

    /// <summary>
    /// Checks one declaration of a single variable that has a value.
    /// </summary>
    /// <param name="declaration">The declaration; null for a "using" of an expression.</param>
    /// <param name="reach">The code a change has to touch for a finding to be about it.</param>
    private void CheckLocal(VariableDeclarationSyntax declaration, TextSpan reach)
    {
        if(declaration == null || declaration.Variables.Count != 1 || declaration.Variables[0].Initializer == null)
            return;

        var type = declaration.Type is RefTypeSyntax reference ? reference.Type : declaration.Type;
        var value = declaration.Variables[0].Initializer.Value;

        if(type is ScopedTypeSyntax || value.IsMissing || VariableTypeSafety.NeedsTarget(value))
            return;

        // what is written tells the only direction a change can have
        if(type.IsVar ? !_options.WantsExplicit : !_options.WantsVar)
            return;

        if(VariableTypeSafety.VarIsShadowed(_model, type.SpanStart) || !(_model.GetDeclaredSymbol(declaration.Variables[0]) is ILocalSymbol local))
            return;

        if(type.IsVar)
        {
            CheckImplicit(type, value, local, reach);
        }
        else
        {
            CheckExplicit(type, value, local, reach);
        }
    }

    private void CheckImplicit(TypeSyntax type, ExpressionSyntax value, ILocalSymbol local, TextSpan reach)
    {
        if(VariableTypeSafety.HasUnnamedPart(local.Type))
            return;

        if(_declarations.IsOpen(value))
        {
            if(VariableCategory.CanAskForType(_options, value, _model))
                _result.RecordMissingBinding();

            return;
        }

        var option = OptionFor(type, value, local.Type, StylePreference.ExplicitType);

        if(option == null)
            return;

        if(VariableTypeSafety.HasError(local.Type, _model, type.SpanStart))
        {
            _result.RecordMissingBinding();
        }
        else if(VariableTypeSafety.CanSpell(local.Type, _model, type.SpanStart))
        {
            _declarations.Ask(option, type, _declarations.IsValueClosed(value) ? true : null, reach);
        }
    }

    private void CheckExplicit(TypeSyntax type, ExpressionSyntax value, ILocalSymbol local, TextSpan reach)
    {
        var isInferred = IsInferred(local.Type, value);

        if((isInferred.HasValue && !isInferred.Value) || VariableTypeSafety.UsesName(value, local.Name, _model))
            return;

        var option = OptionFor(type, value, local.Type, StylePreference.ImplicitType);

        if(option == null)
            return;

        // another file can give the value another type, which "var" would take over
        if(isInferred.HasValue && !_declarations.IsValueClosed(value))
            isInferred = null;

        _declarations.Ask(option, type, isInferred, reach);
    }

    /// <summary>
    /// Whether "var" would give a variable the type that is written; null when the model does not tell.
    /// </summary>
    private bool? IsInferred(ITypeSymbol type, ExpressionSyntax value)
    {
        // "dynamic" and a lambda are left to the author whatever is in the value
        var isLeft = type is IDynamicTypeSymbol || VariableTypeSafety.WithoutParentheses(value) is AnonymousFunctionExpressionSyntax;

        // the type of a value that rests on an open call proves nothing, whether it fits or not
        if(!isLeft && _declarations.IsOpen(value))
            return null;

        return VariableTypeSafety.IsInferred(type, value, _model, _settled);
    }

    /// <summary>
    /// The check that asks for a change of a variable, or null. When its kind is not known the result says so.
    /// </summary>
    private StyleOption OptionFor(TypeSyntax type, ExpressionSyntax value, ITypeSymbol declared, StylePreference change)
    {
        if(VariableCategory.IsUncertain(_options, type, value, _model))
        {
            _result.RecordMissingBinding();

            return null;
        }

        var option = VariableCategory.Select(_options, declared, value, _model);

        return option != null && option.Choice == change ? option : null;
    }
}