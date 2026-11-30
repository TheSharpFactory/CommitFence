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
/// A fact is U, file, the member that uses, its namespace, what is used (the member, or the type itself), the type that
/// holds it, that type's namespace and assembly and the file that declares it (empty when it comes from a library), and
/// the places, as line:column separated by commas. The last four fields are lists in the order of the places, each
/// leaving out its trailing empty entries: the written names, a 1 for each place that is a call (an invocation or an
/// object creation), the type arguments of the constructed type or generic method of each call, and the parameter types
/// that receive an argument at each call. The same use in the same member is one fact with all its places. A name in a using
/// directive is not a use. A use in a field's initializer belongs to the variable it initializes. A tuple type has one
/// place on a line however many names and calls on that line carry it: where the tuple is written when it is written
/// there, and the first of them otherwise.
/// </remarks>
internal sealed class UseFactWriter
{
    private static int DeepestTypeArgument { get; } = 8;

    private readonly SemanticModel _model;
    private readonly CancellationToken _cancellation;
    private readonly SortedDictionary<string, UsePlaces> _uses = new SortedDictionary<string, UsePlaces>(StringComparer.Ordinal);
    private readonly Dictionary<ISymbol, UseTarget> _targets = new Dictionary<ISymbol, UseTarget>(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, string> _memberTexts = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);

    public UseFactWriter(SemanticModel model, CancellationToken cancellation)
    {
        _model = model;
        _cancellation = cancellation;
    }

    /// <summary>Records the target and spelling of a simple name.</summary>
    public void Add(SimpleNameSyntax name)
    {
        if(name.FirstAncestorOrSelf<UsingDirectiveSyntax>() != null)
            return;

        var symbol = _model.GetSymbolInfo(name, _cancellation).Symbol;

        AddTarget(TargetOf(symbol, name.SpanStart), name, name.SpanStart, UsePlace.Written(name.Identifier.Text));
    }

    /// <summary>Records an explicitly written unsigned 32-bit type, including declarations without operations.</summary>
    public void Add(PredefinedTypeSyntax type)
    {
        if(type.Keyword.IsKind(SyntaxKind.UIntKeyword))
            AddTarget(TargetOf(_model.Compilation.GetSpecialType(SpecialType.System_UInt32), type.SpanStart), type, type.SpanStart, UsePlace.Reference);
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

    /// <summary>Writes a fact for every target used in each member.</summary>
    public IEnumerable<string> ToFacts()
    {
        foreach(var use in _uses)
        {
            yield return use.Key + "|" + use.Value.ToText(_model.SyntaxTree, _cancellation);
        }
    }

    /// <summary>Every target used, with every place it is used, in the order of the facts.</summary>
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

        if(target.IsTuple)
        {
            places.AddTuple(position, place, StartsTuple(scope, position));
        }
        else
        {
            places.Add(position, place);
        }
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