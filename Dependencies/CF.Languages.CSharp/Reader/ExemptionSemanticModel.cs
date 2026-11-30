using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// Lazily builds a single-file semantic model so constant expressions in SuppressMessage attributes can be evaluated
/// only when a non-literal check identifier is encountered.
/// </summary>
internal sealed class ExemptionSemanticModel
{
    private readonly SyntaxTree _tree;
    private readonly IReadOnlyList<MetadataReference> _references;
    private SemanticModel _model;

    public ExemptionSemanticModel(SyntaxTree tree, IReadOnlyList<MetadataReference> references)
    {
        _tree = tree;
        _references = references;
    }

    public SemanticModel Get()
    {
        if(_model == null)
            _model = CSharpCompilation.Create("Exemptions", new SyntaxTree[] { _tree }, _references).GetSemanticModel(_tree);

        return _model;
    }
}