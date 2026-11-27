using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    {
        Enter(ConstructorType.Constructor, node, ConstructorProperties.Create(node, _lines), ArtifactReaches.ForMember(node, _lines));
        base.VisitConstructorDeclaration(node);
        _parents.Pop();
    }
}