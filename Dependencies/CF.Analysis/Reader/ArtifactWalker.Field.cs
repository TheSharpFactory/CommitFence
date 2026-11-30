using CF.Analysis.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitFieldDeclaration(FieldDeclarationSyntax node)
    {
        Enter(FieldType.Field, node, WithNeededAsConstant(FieldProperties.Create(node), node), ArtifactReaches.ForMember(node, _lines));
        base.VisitFieldDeclaration(node);
        _parents.Pop();
    }
}