using System;
using System.Collections.Generic;
using System.Globalization;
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
/// There are three facts. K is a const field declaration: file, line and column where the declaration starts, and the
/// keys of the fields it declares, separated by semicolons. Q is a const field named where the language needs a
/// constant: file and key. E is a const field named in the initializer of another const field: file, the key of the
/// field that holds the initializer and the key of the field named. A key is the field written as Type.Member with full
/// names. The analyzer sees one syntax tree at a time, so the reader joins the facts of every tree: a field is needed as
/// a constant when a Q fact names it, or an E fact names it from a field that is needed itself. A name inside nameof or
/// typeof is not a use of the value and is left out. Only const fields declared in the source of the compilation are
/// followed: a use from another project is not seen.
/// </remarks>
internal sealed class ConstFactWriter
{
    private readonly SemanticModel _model;
    private readonly CancellationToken _cancellation;
    private readonly SortedSet<string> _references = new SortedSet<string>(StringComparer.Ordinal);
    private readonly SortedSet<string> _needed = new SortedSet<string>(StringComparer.Ordinal);
    private readonly List<ConstChain> _chains = new List<ConstChain>();

    public ConstFactWriter(SemanticModel model, CancellationToken cancellation)
    {
        _model = model;
        _cancellation = cancellation;
    }

    /// <summary>The K fact of a const field declaration, or nothing for any other field.</summary>
    public string WriteDeclaration(FieldDeclarationSyntax node)
    {
        var keys = KeysOf(node);

        if(keys == null)
            return null;

        var start = _model.SyntaxTree.GetLineSpan(node.Span, _cancellation).StartLinePosition;

        return FactText.Join(
            "K",
            _model.SyntaxTree.FilePath,
            (start.Line + 1).ToString(CultureInfo.InvariantCulture),
            (start.Character + 1).ToString(CultureInfo.InvariantCulture),
            string.Join(";", keys));
    }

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

    /// <summary>Each const field named in the initializer of another const field.</summary>
    public IReadOnlyList<ConstChain> Chains
    {
        get { return _chains; }
    }

    /// <summary>Takes in a simple name: when it names a const field where a constant is needed, a fact is kept for it.</summary>
    public void Add(SimpleNameSyntax name)
    {
        var symbol = _model.GetSymbolInfo(name, _cancellation).Symbol;

        if(symbol == null)
            symbol = FindInFixedBuffer(name);

        var field = symbol as IFieldSymbol;

        if(field == null || !IsSourceConst(field))
            return;

        var context = ConstContext.Find(name, _model, _cancellation, out var variable);

        if(context == ConstContextKind.Needed)
        {
            _references.Add(FactText.Join("Q", _model.SyntaxTree.FilePath, KeyOf(field)));
            _needed.Add(KeyOf(field));
        }

        if(context == ConstContextKind.Initializer && _model.GetDeclaredSymbol(variable, _cancellation) is IFieldSymbol holder)
        {
            _references.Add(FactText.Join("E", _model.SyntaxTree.FilePath, KeyOf(holder), KeyOf(field)));
            _chains.Add(new ConstChain(KeyOf(holder), KeyOf(field)));
        }
    }

    /// <summary>The Q and E facts, each once.</summary>
    public IEnumerable<string> ToFacts()
    {
        return _references;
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