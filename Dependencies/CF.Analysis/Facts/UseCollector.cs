using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>
/// Takes in the nodes of one syntax tree, one after the other, and keeps what the compiler says they use: the types and
/// members that are named or resolved, and the const fields that are needed as constants.
/// </summary>
internal sealed class UseCollector
{
    private readonly SemanticModel _model;
    private readonly CancellationToken _cancellation;
    private readonly ResolvedUses _resolved;

    public UseCollector(SemanticModel model, CancellationToken cancellation)
    {
        _model = model;
        _cancellation = cancellation;
        Uses = new UseFactWriter(model, cancellation);
        Constants = new ConstFactWriter(model, cancellation);
        _resolved = new ResolvedUses(model, Uses, cancellation);
    }

    /// <summary>The uses taken in so far.</summary>
    public UseFactWriter Uses { get; }

    /// <summary>The const fields declared and needed as constants, taken in so far.</summary>
    public ConstFactWriter Constants { get; }

    /// <summary>Takes in one node; the nodes of the tree are given in the order of the tree.</summary>
    public void Take(SyntaxNode node)
    {
        if(!Uses.TryAddWrittenUse(node))
            AddNamed(node);

        _resolved.Add(node);
    }

    private void AddNamed(SyntaxNode node)
    {
        if(node is SimpleNameSyntax name)
        {
            var symbol = _model.GetSymbolInfo(name, _cancellation).Symbol;

            Uses.Add(name, symbol);
            Constants.Add(name, symbol);
        }

        if(node is PredefinedTypeSyntax type)
            Uses.Add(type);

        if(node is TupleTypeSyntax tuple)
            Uses.Add(tuple);
    }
}