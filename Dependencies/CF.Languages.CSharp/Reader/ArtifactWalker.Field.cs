using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitFieldDeclaration(FieldDeclarationSyntax node)
    {
        Enter(FieldType.Field, node, FieldProperties.Create(node), ArtifactReaches.ForMember(node, _lines));
        base.VisitFieldDeclaration(node);
        _parents.Pop();
    }
}