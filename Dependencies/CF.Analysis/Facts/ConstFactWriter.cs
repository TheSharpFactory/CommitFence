using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>
/// Collects, for one file, what tells whether a const field is needed as a constant: the const fields it declares, and
/// where it names a const field in a place that needs a constant.
/// </summary>
/// <remarks>
/// A const field is needed where the language needs a constant, or where the initializer of another const field names it;
/// a chain records each such naming from a holder. A key is the field written as Type.Member with full names. One syntax
/// tree is seen at a time, so the chains of every file are joined afterwards: a field is needed as a constant when it is
/// needed directly, or a chain names it from a field that is needed itself. A field whose need turns on something the code
/// that is read does not declare is chained to UnseenTarget, whose need nobody knows. A name inside nameof or typeof is not
/// a use of the value and is left out. Only const fields declared in the source of the compilation are followed: a use from
/// another project is not seen.
/// </remarks>
internal sealed class ConstFactWriter
{
    private readonly SemanticModel _model;
    private readonly CancellationToken _cancellation;
    private readonly SortedSet<string> _needed = new SortedSet<string>(StringComparer.Ordinal);
    private readonly List<ConstChain> _chains = new List<ConstChain>();

    public ConstFactWriter(SemanticModel model, CancellationToken cancellation)
    {
        _model = model;
        _cancellation = cancellation;
    }

    /// <summary>The holder of each chain whose field has a need that the code that is read does not tell; no field has this key.</summary>
    public static string UnseenTarget { get; } = "?";

    /// <summary>The keys of the fields a const field declaration declares, or nothing for any other field.</summary>
    public IReadOnlyList<string> KeysOf(FieldDeclarationSyntax node)
    {
        if(!node.Modifiers.Any(SyntaxKind.ConstKeyword))
            return null;

        var keys = new List<string>();

        foreach(var variable in node.Declaration.Variables)
        {
            if(_model.GetDeclaredSymbol(variable, _cancellation) is IFieldSymbol field)
                keys.Add(KeyOf(field));
        }

        return keys;
    }

    /// <summary>The key of each const field named where the language needs a constant.</summary>
    public IReadOnlyCollection<string> NeededKeys
    {
        get { return _needed; }
    }

    /// <summary>Each const field named in the initializer of another const field, or of a need that is not seen.</summary>
    public IReadOnlyList<ConstChain> Chains
    {
        get { return _chains; }
    }

    /// <summary>Takes in a simple name: when it names a const field where a constant is needed, that field is kept as needed.</summary>
    /// <param name="name">The name.</param>
    /// <param name="symbol">What the compiler says the name refers to; null when it says nothing.</param>
    public void Add(SimpleNameSyntax name, ISymbol symbol)
    {
        if(symbol == null)
            symbol = FindInFixedBuffer(name);

        var field = symbol as IFieldSymbol;

        if(field == null || !IsSourceConst(field))
            return;

        var context = ConstContext.Find(name, _model, _cancellation, out var variable);

        if(context == ConstContextKind.Needed)
        {
            _needed.Add(KeyOf(field));

            return;
        }

        if(ConstContext.IsNeedUnseen(name, _model, _cancellation))
            _chains.Add(new ConstChain(UnseenTarget, KeyOf(field)));

        if(context == ConstContextKind.Initializer && _model.GetDeclaredSymbol(variable, _cancellation) is IFieldSymbol holder)
            _chains.Add(new ConstChain(KeyOf(holder), KeyOf(field)));
    }

    /// <summary>
    /// What a name in the size of a fixed-size buffer refers to. The compiler does not say for a name written there, so the
    /// expression is bound again where the field is declared.
    /// </summary>
    private ISymbol FindInFixedBuffer(SimpleNameSyntax name)
    {
        var field = name.FirstAncestorOrSelf<FieldDeclarationSyntax>();
        var size = name.FirstAncestorOrSelf<BracketedArgumentListSyntax>();

        if(field == null || size == null || !(size.Parent is VariableDeclaratorSyntax) || !field.Modifiers.Any(SyntaxKind.FixedKeyword))
            return null;

        var written = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : (ExpressionSyntax)name;
        var expression = SyntaxFactory.ParseExpression(written.ToString());

        return _model.GetSpeculativeSymbolInfo(field.SpanStart, expression, SpeculativeBindingOption.BindAsExpression).Symbol;
    }

    /// <summary>
    /// The key of a field: its declaration's own name, so a field named through a constructed type (G of int) has the same
    /// key as the field the declaration of the generic type wrote (G of T).
    /// </summary>
    private static string KeyOf(IFieldSymbol field)
    {
        return SymbolText.MemberName(field.OriginalDefinition);
    }

    private static bool IsSourceConst(IFieldSymbol field)
    {
        if(!field.IsConst || field.ContainingType.TypeKind == TypeKind.Enum)
            return false;

        foreach(var location in field.Locations)
        {
            if(location.IsInSource)
                return true;
        }

        return false;
    }
}