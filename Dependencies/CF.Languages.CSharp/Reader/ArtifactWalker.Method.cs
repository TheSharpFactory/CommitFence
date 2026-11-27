using CF.Languages.CSharp.Catalog;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        Enter(CSharpNames.Method, node, MethodProperties.Create(node, _lines), ArtifactReaches.ForMethod(node, _lines));
        base.VisitMethodDeclaration(node);
        _parents.Pop();
    }
}
