using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    /// <inheritdoc/>
    public override void VisitPropertyDeclaration(PropertyDeclarationSyntax node)
    {
        Enter(PropertyType.Name, node, PropertyDeclarationProperties.Create(node, _lines), ArtifactReaches.ForMember(node, _lines));
        base.VisitPropertyDeclaration(node);
        _parents.Pop();
    }

    /// <inheritdoc/>
    public override void VisitIndexerDeclaration(IndexerDeclarationSyntax node)
    {
        Enter(PropertyType.Name, node, PropertyDeclarationProperties.Create(node, _lines), ArtifactReaches.ForMember(node, _lines));
        base.VisitIndexerDeclaration(node);
        _parents.Pop();
    }
}