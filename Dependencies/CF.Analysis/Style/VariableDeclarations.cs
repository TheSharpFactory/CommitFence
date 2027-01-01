using System.Collections.Generic;
using System.Threading;
using CF.Analysis.Facts;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Checks the variables that are declared inside an expression: "out" arguments and the parts of a deconstruction. None of
/// them has an apparent type, so the preference for built-in types decides, or else the one for the rest. The variables of
/// a file that are declared in another way are told here too, as they can decide together.
/// </summary>
/// <remarks>
/// The type of an "out" variable helps to choose the method that is called and its type arguments. A change is only asked for
/// when the call, bound once more with it, is still one of the same method, and no file outside the model can add a method
/// that would be chosen instead. Any variable in a lambda can help to choose the method that the lambda is given to.
/// </remarks>
internal sealed class VariableDeclarations
{
    private static string VarName { get; } = "var";

    private static readonly SyntaxAnnotation _mark = new SyntaxAnnotation();

    private readonly SemanticModel _model;
    private readonly VariableOptions _options;
    private readonly VariableResult _result;
    private readonly SourceLines _lines;

    // knows what another file can change
    private readonly VariableTarget _target;

    // the variables whose type is known to rest on a call for which no method fits, and those known to rest on none
    private readonly HashSet<ISymbol> _open = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _closed = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

    // the variables told so far that help to choose something, in the order of the file, by what they choose together
    private readonly Dictionary<SyntaxNode, List<SyntaxNode>> _told = new Dictionary<SyntaxNode, List<SyntaxNode>>();

    public VariableDeclarations(SemanticModel model, VariableOptions options, VariableResult result)
    {
        _model = model;
        _options = options;
        _result = result;
        _lines = new SourceLines(model.SyntaxTree);
        _target = new VariableTarget(model, this);
    }

    /// <summary>
    /// Checks one declaration. "var (a, b)" is one, whatever it holds. Those of a file are given in its order, as an "out"
    /// variable is only told when it can change along with those told before it.
    /// </summary>
    /// <param name="node">The declaration.</param>
    public void Check(DeclarationExpressionSyntax node)
    {
        if(!CanChange(node.Type))
            return;

        if(IsOut(node))
        {
            CheckOut(node, (ArgumentSyntax)node.Parent);
        }
        else
        {
            CheckDeconstructed(node);
        }
    }

    /// <summary>
    /// Whether a check asks for the only change that what is written can have, and the word "var" is free for it.
    /// </summary>
    /// <param name="type">The type as written, or "var", without "ref".</param>
    /// <returns>False also for a "scoped" type.</returns>
    public bool CanChange(TypeSyntax type)
    {
        if(type is ScopedTypeSyntax || (type.IsVar ? !_options.WantsExplicit : !_options.WantsVar))
            return false;

        return !VariableTypeSafety.VarIsShadowed(_model, type.SpanStart);
    }

    /// <summary>
    /// The check that asks for a change of a variable that is no local declaration, or null.
    /// </summary>
    /// <param name="declared">The type of the variable.</param>
    /// <param name="change">The change.</param>
    public StyleOption OptionFor(ITypeSymbol declared, StylePreference change)
    {
        var option = VariableCategory.Select(_options, declared, null, _model);

        return option != null && option.Choice == change ? option : null;
    }

    /// <summary>
    /// Whether "var" gives a variable the type that is written.
    /// </summary>
    /// <param name="declared">The type that is written.</param>
    /// <param name="given">The type of the value before it is converted.</param>
    /// <param name="isIdentity">Whether the value goes into the variable as it is.</param>
    /// <param name="position">Where the type is written.</param>
    /// <returns>True when that is proven, false when it is known not to be so, and null when the model does not tell.</returns>
    public bool? IsGiven(ITypeSymbol declared, ITypeSymbol given, bool isIdentity, int position)
    {
        if(!VariableTypeSafety.HasError(declared, _model, position) && !VariableTypeSafety.HasError(given, _model, position))
            return isIdentity && VariableTypeSafety.SameType(declared, given);

        if(VariableTypeSafety.IsNameless(declared) || VariableTypeSafety.IsNameless(given) || given is ITypeParameterSymbol)
            return null;

        // a type is still told from one of another name, and an array from its element
        if(declared.Kind == given.Kind || declared.TypeKind == TypeKind.Error || given.TypeKind == TypeKind.Error)
            return string.CompareOrdinal(declared.Name, given.Name) == 0 ? null : false;

        return false;
    }

    /// <summary>
    /// Tells a variable that a check wants to be changed, or that the model does not show enough.
    /// </summary>
    /// <param name="option">The check.</param>
    /// <param name="type">The type as written, or "var".</param>
    /// <param name="isKept">Whether all stays the same with the change; null when that is not known.</param>
    /// <param name="reach">The code a change has to touch for a finding to be about it.</param>
    public void Ask(StyleOption option, TypeSyntax type, bool? isKept, TextSpan reach)
    {
        if(!isKept.HasValue)
        {
            _result.RecordMissingBinding();
        }
        else if(isKept.Value)
        {
            Tell(option, type, reach);
        }
    }

    /// <summary>
    /// Tells a variable that keeps its type with the change a check wants, unless that would give a lambda around it to
    /// another method, by itself or along with the variables told before it.
    /// </summary>
    /// <param name="option">The check.</param>
    /// <param name="type">The type as written, or "var". It is not that of an "out" variable.</param>
    /// <param name="reach">The code a change has to touch for a finding to be about it.</param>
    public void Tell(StyleOption option, TypeSyntax type, TextSpan reach)
    {
        // the types for the "var" of "var (a, b)" are written inside the parentheses
        var isWhole = type.Parent is DeclarationExpressionSyntax whole && whole.Designation is ParenthesizedVariableDesignationSyntax;
        var change = isWhole ? type.Parent : type;
        var chosen = VariableTypeChecks.ChosenWith(change);

        if(VariableTypeChecks.RestsOnChoice(change, chosen, _model))
        {
            if(!StaysAlike(change, chosen))
                return;

            Keep(change, chosen);
        }

        Add(option, type, reach);
    }

    /// <summary>
    /// Tells a variable with "var" whose type a check wants to be written, or that the model does not show enough.
    /// </summary>
    /// <param name="type">The word "var".</param>
    /// <param name="declared">The type of the variable.</param>
    /// <param name="value">What it is a part or an element of.</param>
    /// <param name="reach">The code a change has to touch for a finding to be about it.</param>
    public void AskForType(TypeSyntax type, ITypeSymbol declared, ExpressionSyntax value, TextSpan reach)
    {
        var option = OptionForType(type, declared, IsOpen(value));

        if(option != null)
            Ask(option, type, IsPartClosed(type, value) ? true : null, reach);
    }

    /// <summary>
    /// Whether the type of a value rests on a call for which no method fits: its own, or that of a variable it uses, however
    /// that is declared. <see cref="VariableTypeSafety.RestsOnOpenCall" /> alone does not follow the variables of an "out"
    /// argument, of a deconstruction and of a pattern.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>True when the model gives a type that need not be the one meant.</returns>
    public bool IsOpen(ExpressionSyntax value)
    {
        // every variable met on the way, with the one that gets its type from it; null for the value itself
        var users = new Dictionary<ISymbol, ISymbol>(SymbolEqualityComparer.Default);
        var pending = new Stack<ISymbol>();
        var sources = new List<ExpressionSyntax> { value };
        ISymbol user = null;

        while(AreClosed(sources, user, users, pending))
        {
            if(!pending.TryPop(out user))
            {
                _closed.UnionWith(users.Keys);

                return false;
            }

            sources = SourcesOf(user);
        }

        // only what led to the open call is known to rest on it
        for(var open = user; open != null; open = users[open])
        {
            _open.Add(open);
        }

        return true;
    }

    /// <summary>
    /// Whether no other file can give a value another type through a partial type that something in it is looked up in.
    /// </summary>
    public bool IsValueClosed(ExpressionSyntax value)
    {
        return _target.IsValueClosed(value);
    }

    /// <summary>
    /// The same for the variable of a loop or of a deconstruction, which also rests on methods whose names are not written.
    /// </summary>
    /// <param name="type">The type of the variable as written, or "var".</param>
    /// <param name="value">What the variable is a part or an element of.</param>
    public bool IsPartClosed(TypeSyntax type, ExpressionSyntax value)
    {
        var holder = type.Parent is RefTypeSyntax ? type.Parent.Parent : type.Parent;

        return _target.IsGivenOutAlike(holder) && _target.IsValueClosed(value);
    }

    /// <summary>
    /// Whether no open call shows in the expressions one variable gets its type from. The variables they use, unless they are
    /// known, are left to be looked at.
    /// </summary>
    private bool AreClosed(List<ExpressionSyntax> sources, ISymbol user, Dictionary<ISymbol, ISymbol> users, Stack<ISymbol> pending)
    {
        if(sources == null)
            return false;

        foreach(var source in sources)
        {
            var locals = VariableTypeChecks.LocalsBehind(source, _model);

            foreach(var local in locals)
            {
                if(_open.Contains(local))
                    return false;

                if(!_closed.Contains(local) && users.TryAdd(local, user))
                    pending.Push(local);
            }

            // these variables are followed here, so only the calls in the expression itself are left
            if(VariableTypeSafety.RestsOnOpenCall(source, _model, locals))
                return false;
        }

        return true;
    }

    /// <summary>
    /// The expressions a variable gets its type from: none when that is written, and null when it comes from an open call.
    /// </summary>
    public List<ExpressionSyntax> SourcesOf(ISymbol local)
    {
        var sources = new List<ExpressionSyntax>();

        if(local.DeclaringSyntaxReferences.Length == 0)
            return sources;

        var node = local.DeclaringSyntaxReferences[0].GetSyntax();

        if(node is ForEachStatementSyntax loop)
        {
            if(VariableTypeChecks.IsVar(loop.Type))
                sources.Add(loop.Expression);
        }
        else if(node is VariableDeclaratorSyntax variable)
        {
            if(variable.Initializer != null && VariableTypeChecks.IsVar(((VariableDeclarationSyntax)variable.Parent).Type))
                sources.Add(variable.Initializer.Value);
        }

        var path = new Stack<int>();

        while(node is VariableDesignationSyntax designation)
        {
            if(node.Parent is ParenthesizedVariableDesignationSyntax group)
                path.Push(group.Variables.IndexOf(designation));

            node = node.Parent;
        }

        if(node is PatternSyntax pattern)
        {
            var matched = VariableTypeChecks.MatchedBy(pattern, _model, path);

            if(matched != null)
                sources.Add(PartOf(matched, path));

            return sources;
        }

        if(!(node is DeclarationExpressionSyntax declaration) || !declaration.Type.IsVar)
            return sources;

        if(IsOut(declaration))
            return SourcesOf(declaration.Parent.Parent);

        var whole = SourceOf(TargetOf(declaration, path));

        if(whole != null)
            sources.Add(PartOf(whole, path));

        return sources;
    }

    /// <summary>
    /// The declaration, the loop or the pattern that a variable is declared by, with "var (a, b)" as one.
    /// </summary>
    public static SyntaxNode HolderOf(ISymbol local)
    {
        var node = local.DeclaringSyntaxReferences[0].GetSyntax();

        while(node is VariableDesignationSyntax)
        {
            node = node.Parent;
        }

        return node;
    }

    /// <summary>
    /// The expressions that the call of some arguments is chosen by, or null when no method fits it; or an expression itself.
    /// </summary>
    public List<ExpressionSyntax> SourcesOf(SyntaxNode place)
    {
        var sources = new List<ExpressionSyntax>();
        var arguments = place as BaseArgumentListSyntax;
        var user = arguments == null ? place : arguments.Parent;

        if(arguments != null && _model.GetSymbolInfo(user).Symbol == null)
            return null;

        if(user is ExpressionSyntax expression && (arguments == null || !(user is BaseObjectCreationExpressionSyntax)))
        {
            var receiver = VariableTypeChecks.ReceiverOf(expression);

            sources.Add(expression);

            if(receiver != null)
                sources.Add(receiver);

            return sources;
        }

        foreach(var argument in arguments.Arguments)
        {
            sources.Add(argument.Expression);
        }

        return sources;
    }

    /// <summary>
    /// The check that asks for the type of a variable with "var", if that can be written, or null. When a check may want the
    /// type but the model does not show enough of it, the result says so.
    /// </summary>
    private StyleOption OptionForType(TypeSyntax type, ITypeSymbol declared, bool isOpen)
    {
        if(VariableTypeSafety.HasUnnamedPart(declared))
            return null;

        if(isOpen || IsUnknown(declared))
        {
            if(VariableCategory.CanAskForType(_options, null, _model))
                _result.RecordMissingBinding();

            return null;
        }

        var option = OptionFor(declared, StylePreference.ExplicitType);

        if(option == null)
            return null;

        if(VariableTypeSafety.HasError(declared, _model, type.SpanStart))
        {
            _result.RecordMissingBinding();

            return null;
        }

        return VariableTypeSafety.CanSpell(declared, _model, type.SpanStart) ? option : null;
    }

    // what the model gives for "var" when it finds no type at all
    private static bool IsUnknown(ITypeSymbol declared)
    {
        return VariableTypeSafety.IsNameless(declared) || (declared.TypeKind == TypeKind.Error && string.CompareOrdinal(declared.Name, VarName) == 0);
    }

    public static bool IsOut(DeclarationExpressionSyntax node)
    {
        return node.Parent is ArgumentSyntax argument && argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword) && argument.Parent is ArgumentListSyntax;
    }

    private void Add(StyleOption option, TypeSyntax type, TextSpan reach)
    {
        _result.Add(option, new StyleMatch(_lines.SpanBetween(type.Span), _lines.SpanBetween(reach)));
    }

    private void CheckDeconstructed(DeclarationExpressionSyntax node)
    {
        // which part of which part the declaration is, from the outside in
        var path = new Stack<int>();
        var target = TargetOf(node, path);
        var source = SourceOf(target);

        if(source == null)
            return;

        var reach = target.Parent is ForEachVariableStatementSyntax loop ? VariableIteration.HeaderOf(loop) : target.Parent.Span;
        var value = PartOf(source, path);

        if(node.Designation is ParenthesizedVariableDesignationSyntax)
        {
            CheckWhole(node, value, reach);

            return;
        }

        var declared = _model.GetTypeInfo(node).Type;

        if(node.Type.IsVar)
        {
            AskForType(node.Type, declared, value, reach);

            return;
        }

        var option = OptionFor(declared, StylePreference.ImplicitType);

        // the variables of a loop are not known in what it goes through
        if(option == null || (target.Parent is AssignmentExpressionSyntax && UsesVariable(source, node)))
            return;

        var isKept = IsOpen(value) ? null : IsPartGiven(node, source, path, declared);

        if(isKept.HasValue && isKept.Value && !IsPartClosed(node.Type, value))
            isKept = null;

        Ask(option, node.Type, isKept, reach);
    }

    // what is taken apart into a target, or the collection of a loop; null when the code is neither
    private static ExpressionSyntax SourceOf(ExpressionSyntax target)
    {
        if(target.Parent is ForEachVariableStatementSyntax loop && loop.Variable == target)
            return loop.Expression;

        if(target.Parent is AssignmentExpressionSyntax assignment && assignment.Left == target && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
            return assignment.Right;

        return null;
    }

    /// <summary>
    /// The whole left side that a declaration is a part of. Which part of which part it is goes on the path, the outermost on
    /// top.
    /// </summary>
    public static ExpressionSyntax TargetOf(DeclarationExpressionSyntax node, Stack<int> path)
    {
        ExpressionSyntax target = node;

        while(target.Parent is ArgumentSyntax argument && argument.Parent is TupleExpressionSyntax tuple)
        {
            path.Push(tuple.Arguments.IndexOf(argument));
            target = tuple;
        }

        return target;
    }

    /// <summary>
    /// Checks "var (a, b)", which has a single "var" for all its variables. Each of them then needs a type that can be
    /// written; a "_" needs none.
    /// </summary>
    private void CheckWhole(DeclarationExpressionSyntax node, ExpressionSyntax value, TextSpan reach)
    {
        var option = _options.Elsewhere;

        if(option == null || option.Choice != StylePreference.ExplicitType)
            return;

        var isOpen = IsOpen(value);
        var isKnown = true;

        foreach(var part in node.Designation.DescendantNodes())
        {
            if(!(part is SingleVariableDesignationSyntax) || !(_model.GetDeclaredSymbol(part) is ILocalSymbol local))
                continue;

            if(VariableTypeSafety.HasUnnamedPart(local.Type))
                return;

            if(isOpen || VariableTypeSafety.HasError(local.Type, _model, node.SpanStart))
            {
                isKnown = false;
            }
            else if(!VariableTypeSafety.CanSpell(local.Type, _model, node.SpanStart))
            {
                return;
            }
        }

        Ask(option, node.Type, isKnown && IsPartClosed(node.Type, value) ? true : null, reach);
    }

    /// <summary>
    /// The expression a part gets its value from: its own one as long as tuples are written out, else the one that holds it,
    /// as the collection of a loop does.
    /// </summary>
    private static ExpressionSyntax PartOf(ExpressionSyntax source, Stack<int> path)
    {
        foreach(var index in path)
        {
            if(!(VariableTypeSafety.WithoutParentheses(source) is TupleExpressionSyntax tuple) || index >= tuple.Arguments.Count)
                return source;

            source = tuple.Arguments[index].Expression;
        }

        return source;
    }

    /// <summary>
    /// Whether "var" gives a part of a deconstruction its written type.
    /// </summary>
    private bool? IsPartGiven(DeclarationExpressionSyntax node, ExpressionSyntax source, Stack<int> path, ITypeSymbol declared)
    {
        DeconstructionInfo info;
        ITypeSymbol given;

        if(source.Parent is ForEachVariableStatementSyntax loop)
        {
            info = _model.GetDeconstructionInfo(loop);
            given = _model.GetForEachStatementInfo(loop).ElementType;
        }
        else
        {
            info = _model.GetDeconstructionInfo((AssignmentExpressionSyntax)source.Parent);
            given = _model.GetTypeInfo(source).Type;
        }

        foreach(var index in path)
        {
            if(info.Nested.IsDefault || index >= info.Nested.Length)
                return null;

            if(VariableTypeSafety.WithoutParentheses(source) is TupleExpressionSyntax tuple && index < tuple.Arguments.Count)
            {
                source = tuple.Arguments[index].Expression;
                given = _model.GetTypeInfo(source).Type;

                // null, "new()", a lambda and the like have no type for "var"
                if(given == null || VariableTypeSafety.NeedsTarget(source))
                    return false;
            }
            else
            {
                given = VariableTypeChecks.PartOf(given, info, index);
            }

            info = info.Nested[index];
        }

        return IsGiven(declared, given, info.Conversion.HasValue && info.Conversion.Value.IsIdentity, node.SpanStart);
    }

    private bool UsesVariable(ExpressionSyntax value, DeclarationExpressionSyntax node)
    {
        return node.Designation is SingleVariableDesignationSyntax single && VariableTypeSafety.UsesName(value, single.Identifier.ValueText, _model);
    }

    private void CheckOut(DeclarationExpressionSyntax node, ArgumentSyntax argument)
    {
        var arguments = (ArgumentListSyntax)argument.Parent;
        var call = arguments.Parent;
        var info = _model.GetSymbolInfo(call);

        // a call that is only bound when it runs needs the type
        if(info.CandidateReason == CandidateReason.LateBound)
            return;

        var method = info.Symbol as IMethodSymbol;
        var declared = _model.GetTypeInfo(node).Type;

        if(node.Type.IsVar)
        {
            var wanted = OptionForType(node.Type, declared, IsCallOpen(arguments));

            if(wanted != null)
                AskOut(wanted, node, IsCallKept(node, call, method));

            return;
        }

        var option = OptionFor(declared, StylePreference.ImplicitType);

        if(option == null)
            return;

        var isUnknown = ErrorBinding.IsBoundWithError(method, _model, node.SpanStart, CancellationToken.None) || IsCallOpen(arguments);

        AskOut(option, node, isUnknown ? null : IsVarKept(node, call, method, declared));
    }

    // tells an "out" variable, and keeps it for those after it that help to choose the same
    private void AskOut(StyleOption option, DeclarationExpressionSyntax node, bool? isKept)
    {
        if(!isKept.HasValue)
            _result.RecordMissingBinding();

        if(!isKept.HasValue || !isKept.Value)
            return;

        Add(option, node.Type, node.Parent.Span);

        var arguments = (ArgumentListSyntax)node.Parent.Parent;
        var chosen = VariableTypeChecks.ChosenWith(arguments.Parent);

        // no other variable follows that helps to choose this call
        if(chosen == arguments.Parent && arguments.Arguments[arguments.Arguments.Count - 1] == node.Parent)
            return;

        Keep(node.Type, chosen);
    }

    private void Keep(SyntaxNode change, SyntaxNode chosen)
    {
        if(!_told.TryGetValue(chosen, out var changes))
        {
            changes = new List<SyntaxNode>();
            _told.Add(chosen, changes);
        }

        changes.Add(change);
    }

    // whether no method fits the call that some arguments are for, or something it is chosen by rests on such a call
    private bool IsCallOpen(SyntaxNode place)
    {
        var sources = SourcesOf(place);

        if(sources == null)
            return true;

        foreach(var source in sources)
        {
            if(IsOpen(source))
                return true;
        }

        // what "new(...)" is given to also gives it its type
        var target = place is BaseArgumentListSyntax ? VariableTarget.GivenTo(place.Parent) : null;

        return target != null && IsCallOpen(target);
    }

    /// <summary>
    /// Whether a call that resolves is still one of the same method, and the variable has the same type, with "var".
    /// </summary>
    private bool? IsVarKept(DeclarationExpressionSyntax node, SyntaxNode call, IMethodSymbol method, ITypeSymbol declared)
    {
        var argument = (ArgumentSyntax)node.Parent;
        var parameter = VariableTypeChecks.ParameterOf(method, argument);
        var isGiven = parameter == null ? false : IsGiven(declared, parameter.Type, true, node.SpanStart);

        if(isGiven.HasValue && !isGiven.Value)
            return false;

        // "var" has no type yet for the other arguments, and hides a type of the same name from the call
        if(call is ExpressionSyntax expression && UsesVariable(expression, node))
            return false;

        foreach(var other in ((ArgumentListSyntax)argument.Parent).Arguments)
        {
            if(other != argument && UsesVariable(other.Expression, node))
                return false;
        }

        var isKept = IsCallKept(node, call, method);

        return isGiven.HasValue || (isKept.HasValue && !isKept.Value) ? isKept : null;
    }

    /// <summary>
    /// Whether a call that resolves is still one of the same method, with the same type arguments, once a variable is changed
    /// from its type to "var" or the other way around.
    /// </summary>
    /// <returns>False when the model shows another method, and null when a file it does not hold can have one.</returns>
    private bool? IsCallKept(DeclarationExpressionSyntax node, SyntaxNode call, IMethodSymbol method)
    {
        if(!StaysAlike(node.Type, VariableTypeChecks.ChosenWith(call)))
            return false;

        // what is called through a function pointer has one signature
        if(method == null)
            return true;

        return _target.IsClosed(call, method, node.Type.IsVar && IsExact((ArgumentListSyntax)node.Parent.Parent, method)) ? true : null;
    }

    /// <summary>
    /// Whether a method takes all its arguments just as they are. A written type only adds generic methods to choose from, and
    /// of two methods of a type that take the same the one without type parameters wins. One that takes nothing has its type
    /// arguments written.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="member">The method, or the indexer.</param>
    public bool IsExact(BaseArgumentListSyntax arguments, ISymbol member)
    {
        var parameters = member is IPropertySymbol indexer ? indexer.Parameters : ((IMethodSymbol)member).Parameters;
        var isGeneric = member is IMethodSymbol method && method.IsGenericMethod;

        if(parameters.Length != arguments.Arguments.Count || (isGeneric && parameters.Length > 0))
            return false;

        foreach(var argument in arguments.Arguments)
        {
            var parameter = VariableTypeChecks.ParameterOf(member, argument);

            if(parameter == null || !IsTakenAsIs(argument.Expression, parameter.Type))
                return false;

            // "in" can be left out, and then a method without it is better
            if(parameter.RefKind != RefKind.None && argument.RefKindKeyword.IsKind(SyntaxKind.None))
                return false;
        }

        return true;
    }

    // null has no type, and fits a sealed class as well as it can: no other type converts to that
    private bool IsTakenAsIs(ExpressionSyntax value, ITypeSymbol type)
    {
        if(value.IsKind(SyntaxKind.NullLiteralExpression))
            return type.IsReferenceType && type.IsSealed;

        return VariableTypeSafety.SameType(type, _model.GetTypeInfo(value).Type);
    }

    /// <summary>
    /// Whether the calls around a variable stay the same with it changed, by itself and with those told before it that help to
    /// choose the same. One written type can be enough for "Fill(out int a, out int b)" to find its type argument, and none is
    /// too few. In "Find(x => x.Get(out int a) &amp;&amp; x.Get(out int b))" the two calls decide together what "x" is.
    /// </summary>
    private bool StaysAlike(SyntaxNode change, SyntaxNode chosen)
    {
        var changes = new List<SyntaxNode> { change };

        if(!BindsAlike(changes, chosen))
            return false;

        if(!_told.TryGetValue(chosen, out var earlier))
            return true;

        changes.InsertRange(0, earlier);

        return BindsAlike(changes, chosen);
    }

    /// <summary>
    /// Binds the code around some variables once more with their types changed, to "var" or from it. The file and its model
    /// stay as they are.
    /// </summary>
    /// <param name="changes">The types, in the order of the file. All but the last are known to change nothing.</param>
    /// <param name="chosen">What they help to choose.</param>
    /// <returns>Whether the calls around the last one are still of the same methods.</returns>
    private bool BindsAlike(List<SyntaxNode> changes, SyntaxNode chosen)
    {
        var root = VariableTypeChecks.RootOf(chosen);

        if(root == null)
            return false;

        var changed = root.ReplaceNodes(changes, Changed);

        if(changed is ExpressionSyntax expression)
            changed = SyntaxFactory.ExpressionStatement(expression);

        var model = VariableTypeChecks.ModelOf(_model, root.SpanStart, changed);

        if(model == null)
            return false;

        SyntaxNode last = null;

        foreach(var other in changed.GetAnnotatedNodes(_mark))
        {
            last = other;
        }

        // calls that are not around the last one get what they got without it, as long as those around it stay
        return last != null && AreAlike(changes[changes.Count - 1], root, last, model);
    }

    private SyntaxNode Changed(SyntaxNode original, SyntaxNode rewritten)
    {
        return VariableTypeChecks.Changed(original, _model).WithTriviaFrom(original).WithAdditionalAnnotations(_mark);
    }

    // compares everything around the type, up to the root, with what it became
    private bool AreAlike(SyntaxNode node, SyntaxNode root, SyntaxNode other, SemanticModel model)
    {
        while(node != root)
        {
            node = node.Parent;
            other = other.Parent;

            if(node is AnonymousFunctionExpressionSyntax)
            {
                if(!SymbolEqualityComparer.Default.Equals(_model.GetTypeInfo(node).ConvertedType, model.GetTypeInfo(other).ConvertedType))
                    return false;
            }
            else if(VariableTypeChecks.IsCall(node) && !SymbolEqualityComparer.Default.Equals(_model.GetSymbolInfo(node).Symbol, model.GetSymbolInfo(other).Symbol))
            {
                return false;
            }
        }

        return true;
    }
}