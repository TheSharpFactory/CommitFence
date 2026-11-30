using CF.Analysis.Catalog;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        Enter(CSharpNames.Method, node, WithDeclaredAccess(MethodProperties.Create(node, _lines), node, true), ArtifactReaches.ForMethod(node, _lines));
        base.VisitMethodDeclaration(node);
        _parents.Pop();
    }
}