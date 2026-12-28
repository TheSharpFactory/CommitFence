using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>
/// Collects the uses of one file: every type and every member of a type that the code refers to, by a name in the
/// source or only as the compiler resolved it.
/// </summary>
/// <remarks>
/// A use is told by the file, the member that uses, its namespace, what is used (the member, or the type itself), the type
/// that holds it, that type's namespace and assembly and the file that declares it (empty when it comes from a library);
/// it keeps its places, with the written name of each, whether it is a call (an invocation or an object creation), the
/// type arguments of the constructed type or generic method of each call, and the parameter types that receive an argument
/// at each call. The same use in the same member is one use with all its places. A name in a using directive is not a use. A use in a field's
/// initializer belongs to the variable it initializes. A tuple type has one place on a line however many names and calls on that line carry it: where the tuple is written when it is written
/// there, and the first of them otherwise.
/// </remarks>
internal sealed class UseFactWriter
{
    private static int DeepestTypeArgument { get; } = 8;

    private readonly SemanticModel _model;
    private readonly CancellationToken _cancellation;
    private readonly SortedDictionary<string, UsePlaces> _uses = new SortedDictionary<string, UsePlaces>(StringComparer.Ordinal);
    private readonly Dictionary<UseKey, UsePlaces> _placesOf = new Dictionary<UseKey, UsePlaces>();
    private readonly Dictionary<ISymbol, UseTarget> _targets = new Dictionary<ISymbol, UseTarget>(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, string> _memberTexts = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);

    public UseFactWriter(SemanticModel model, CancellationToken cancellation)
    {
        _model = model;
        _cancellation = cancellation;
    }

    /// <summary>
    /// Binds written types and reduced extension calls without repeatedly binding the surrounding initializer.
    /// </summary>
    /// <returns>
    /// True when the lookup is complete. Even an unresolved type name cannot refer to a constant field.
    /// </returns>
    public bool TryAddWrittenUse(SyntaxNode node)
    {
        if(node is PredefinedTypeSyntax keyword)
        {
            if(keyword.Keyword.IsKind(SyntaxKind.VoidKeyword) || !IsBoundAsType(keyword))
                return false;

            AddWrittenType(keyword, keyword.Keyword.Text);
            return true;
        }

        if(node is SimpleNameSyntax name)
        {
            if(!IsBoundAsType(name))
                return TryAddExtensionCall(name);

            AddWrittenType(name, name.Identifier.Text);
            return true;
        }

        return false;
    }

    private static bool IsBoundAsType(TypeSyntax type)
    {
        var isCastKeyword = type is PredefinedTypeSyntax && type.Parent is CastExpressionSyntax cast && cast.Type == type;
        var isTypeArgument = type.Parent is TypeArgumentListSyntax list && list.Parent is GenericNameSyntax generic && IsCreatedType(generic);

        if(!isCastKeyword && !isTypeArgument && !IsCreatedType(type))
            return false;

        return type.FirstAncestorOrSelf<UsingDirectiveSyntax>() == null;
    }

    private static bool IsCreatedType(TypeSyntax type)
    {
        return type is SimpleNameSyntax && type.Parent is ObjectCreationExpressionSyntax creation && creation.Type == type;
    }

    private void AddWrittenType(TypeSyntax type, string written)
    {
        var symbol = _model.GetSpeculativeSymbolInfo(type.SpanStart, type, SpeculativeBindingOption.BindAsTypeOrNamespace).Symbol;

        AddTarget(TargetOf(symbol, type.SpanStart), type, type.SpanStart, UsePlace.Written(written));
    }

    private bool TryAddExtensionCall(SimpleNameSyntax name)
    {
        var isMemberName = name.Parent is MemberAccessExpressionSyntax access && access.Name == name;

        if(!isMemberName || !(name.Parent.Parent is InvocationExpressionSyntax invocation) || invocation.Expression != name.Parent)
            return false;

        var method = _model.GetSymbolInfo(invocation, _cancellation).Symbol as IMethodSymbol;

        if(method == null || method.MethodKind != MethodKind.ReducedExtension)
            return false;

        AddTarget(TargetOf(method, name.SpanStart), name, name.SpanStart, UsePlace.Written(name.Identifier.Text));
        return true;
    }

    /// <summary>Records the target and spelling of a simple name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="symbol">What the compiler says the name refers to; null when it says nothing.</param>
    public void Add(SimpleNameSyntax name, ISymbol symbol)
    {
        if(name.FirstAncestorOrSelf<UsingDirectiveSyntax>() != null)
            return;

        AddTarget(TargetOf(symbol, name.SpanStart), name, name.SpanStart, UsePlace.Written(name.Identifier.Text));
    }

    /// <summary>
    /// Records a type written with its keyword (int, string, uint), including declarations without operations, with the keyword
    /// as its written name. A name in a using directive is not a use, and void is not a type that is used.
    /// </summary>
    public void Add(PredefinedTypeSyntax type)
    {
        if(type.Keyword.IsKind(SyntaxKind.VoidKeyword) || type.FirstAncestorOrSelf<UsingDirectiveSyntax>() != null)
            return;

        var symbol = _model.GetTypeInfo(type, _cancellation).Type;

        AddTarget(TargetOf(symbol, type.SpanStart), type, type.SpanStart, UsePlace.Written(type.Keyword.Text));
    }

    /// <summary>Records a written tuple type, including declarations with no operation.</summary>
    public void Add(TupleTypeSyntax tuple)
    {
        if(tuple.FirstAncestorOrSelf<UsingDirectiveSyntax>() != null)
            return;

        var type = _model.GetTypeInfo(tuple, _cancellation).Type;

        AddTarget(TargetOf(type, tuple.SpanStart), tuple, tuple.SpanStart, UsePlace.Reference);
    }

    /// <summary>
    /// A use that the compiler resolved.
    /// </summary>
    /// <remarks>
    /// A type counts with the types it is made of (type arguments, array elements, tuple elements); a method counts
    /// with its type arguments, inferred ones included; a local variable counts as its type; a lambda counts as the
    /// types of its parameters and of what it returns. Inferred built-in types are left out except for DateTime and UInt32.
    /// </remarks>
    public void AddSymbol(ISymbol symbol, SyntaxNode scope, int position)
    {
        AddSymbol(symbol, scope, position, UsePlace.Reference);
    }

    /// <summary>
    /// A use that the compiler resolved, with what is known of the occurrence: the symbol itself is called when the place
    /// says so, the types it is made of are only referred to.
    /// </summary>
    public void AddSymbol(ISymbol symbol, SyntaxNode scope, int position, UsePlace place)
    {
        if(symbol == null)
            return;

        if(symbol is ITypeSymbol type)
        {
            AddType(type, scope, position, 0);
            return;
        }

        if(symbol is ILocalSymbol local)
        {
            AddType(local.Type, scope, position, 0);
            return;
        }

        if(symbol is IMethodSymbol method)
        {
            AddMethod(method, scope, position, place);
            return;
        }

        AddTarget(TargetOf(symbol, position), scope, position, place);
        AddTypeArguments(symbol.ContainingType, scope, position, 0);
    }

    /// <summary>Every target used, with every place it is used, in the order of the keys.</summary>
    public IReadOnlyList<UseGroup> Groups()
    {
        var groups = new List<UseGroup>();

        foreach(var use in _uses)
        {
            groups.Add(new UseGroup(use.Value.Target, use.Value.Spots(_model.SyntaxTree, _cancellation)));
        }

        return groups;
    }

    private void AddMethod(IMethodSymbol method, SyntaxNode scope, int position, UsePlace place)
    {
        AddTarget(TargetOf(method, position), scope, position, place);
        AddTypeArguments(method.ContainingType, scope, position, 0);
        foreach(var argument in method.TypeArguments)
        {
            AddType(argument, scope, position, 0);
        }

        if(method.MethodKind != MethodKind.AnonymousFunction)
            return;

        AddType(method.ReturnType, scope, position, 0);
        foreach(var parameter in method.Parameters)
        {
            AddType(parameter.Type, scope, position, 0);
        }
    }

    private void AddType(ITypeSymbol type, SyntaxNode scope, int position, int depth)
    {
        if(type == null || depth > DeepestTypeArgument)
            return;

        if(type is IArrayTypeSymbol array)
        {
            AddType(array.ElementType, scope, position, depth + 1);
            return;
        }

        if(type is IPointerTypeSymbol pointer)
        {
            AddType(pointer.PointedAtType, scope, position, depth + 1);
            return;
        }

        if(type is INamedTypeSymbol named)
            AddNamedType(named, scope, position, depth);
    }

    private void AddNamedType(INamedTypeSymbol type, SyntaxNode scope, int position, int depth)
    {
        if(!IsOfTheLanguage(type))
            AddTarget(TargetOf(type, position), scope, position, UsePlace.Reference);

        AddTypeArguments(type, scope, position, depth);
    }

    private void AddTypeArguments(INamedTypeSymbol type, SyntaxNode scope, int position, int depth)
    {
        if(type == null)
            return;

        foreach(var argument in type.TypeArguments)
        {
            AddType(argument, scope, position, depth + 1);
        }

        AddTypeArguments(type.ContainingType, scope, position, depth);
    }

    private static bool IsOfTheLanguage(INamedTypeSymbol type)
    {
        return type.SpecialType != SpecialType.None && type.SpecialType != SpecialType.System_DateTime && type.SpecialType != SpecialType.System_UInt32;
    }

    private UseTarget TargetOf(ISymbol symbol, int position)
    {
        if(symbol == null)
            return null;

        // a generic type written without its type arguments was bound with an error: no use, even when the model hands back a type
        if(ErrorBinding.IsGenericWithoutArguments(symbol, _model, position, _cancellation))
            return null;

        if(_targets.TryGetValue(symbol, out var known))
            return known;

        var target = UseTarget.From(symbol);

        _targets[symbol] = target;
        return target;
    }

    private void AddTarget(UseTarget target, SyntaxNode scope, int position, UsePlace place)
    {
        if(target == null)
            return;

        var enclosing = FindEnclosingMember(scope);
        var use = new UseKey(enclosing, target);

        if(!_placesOf.TryGetValue(use, out var places))
        {
            places = PlacesOf(enclosing, target);
            _placesOf.Add(use, places);
        }

        if(target.IsTuple)
        {
            places.AddTuple(position, place, StartsTuple(scope, position));
        }
        else
        {
            places.Add(position, place);
        }
    }

    /// <summary>
    /// The places of a use met for the first time. Different symbols can have the same text: they are one use.
    /// </summary>
    private UsePlaces PlacesOf(ISymbol enclosing, UseTarget target)
    {
        var enclosingNamespace = enclosing == null ? null : enclosing.ContainingNamespace;
        var key = FactText.Join(
            "U",
            _model.SyntaxTree.FilePath,
            enclosing == null ? string.Empty : MemberText(enclosing),
            SymbolText.NamespaceName(enclosingNamespace),
            target.Used,
            target.TypeName,
            target.Namespace,
            target.Assembly,
            target.File);

        if(!_uses.TryGetValue(key, out var places))
        {
            places = new UsePlaces(target);
            _uses[key] = places;
        }

        return places;
    }

    private static bool StartsTuple(SyntaxNode scope, int position)
    {
        var isTupleSyntax = scope is TupleTypeSyntax || scope is TupleExpressionSyntax;

        return isTupleSyntax && scope.SpanStart == position;
    }

    private string MemberText(ISymbol member)
    {
        if(_memberTexts.TryGetValue(member, out var text))
            return text;

        text = SymbolText.Signature(member);
        _memberTexts[member] = text;
        return text;
    }

    /// <summary>
    /// The member whose declaration holds the node, a signature or an initializer included, so that the return type of
    /// a method is a use by the method.
    /// </summary>
    /// <remarks>
    /// A node outside any member belongs to what the compiler says encloses it.
    /// </remarks>
    private ISymbol FindEnclosingMember(SyntaxNode node)
    {
        var declaration = FindEnclosingDeclaration(node);
        var symbol = declaration == null ? null : DeclaredSymbolOf(declaration, node);

        if(symbol != null)
            return symbol;

        return _model.GetEnclosingSymbol(node.SpanStart, _cancellation);
    }

    private static MemberDeclarationSyntax FindEnclosingDeclaration(SyntaxNode node)
    {
        foreach(var ancestor in node.Ancestors())
        {
            if(ancestor is MemberDeclarationSyntax member)
                return member;
        }

        return null;
    }

    private ISymbol DeclaredSymbolOf(MemberDeclarationSyntax declaration, SyntaxNode node)
    {
        if(declaration is BaseFieldDeclarationSyntax field)
            return _model.GetDeclaredSymbol(DeclaratorOf(field, node), _cancellation);

        if(declaration is BaseNamespaceDeclarationSyntax)
            return null;

        return _model.GetDeclaredSymbol(declaration, _cancellation);
    }

    /// <summary>
    /// The variable of a field declaration that the node belongs to: the one whose initializer holds it. The type
    /// written once for all the variables belongs to the first.
    /// </summary>
    private static VariableDeclaratorSyntax DeclaratorOf(BaseFieldDeclarationSyntax field, SyntaxNode node)
    {
        foreach(var ancestor in node.AncestorsAndSelf())
        {
            if(ancestor is VariableDeclaratorSyntax declarator && declarator.Parent is VariableDeclarationSyntax declaration && declaration.Parent == field)
                return declarator;
        }

        return field.Declaration.Variables[0];
    }
}