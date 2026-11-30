using CF.Analysis.Catalog;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        Enter(CSharpNames.Class, node, ClassProperties.Create(node, _lines, _file.Path), ArtifactReaches.ForClass(node, _lines));
        base.VisitClassDeclaration(node);
        _parents.Pop();
    }
}