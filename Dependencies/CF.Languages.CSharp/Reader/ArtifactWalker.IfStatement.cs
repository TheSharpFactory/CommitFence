using CF.Languages.CSharp.Catalog;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitIfStatement(IfStatementSyntax node)
    {
        Enter(CSharpNames.IfStatement, node, IfStatementProperties.Create(node, _lines), ArtifactReaches.ForIfStatement(node, _lines));
        base.VisitIfStatement(node);
        _parents.Pop();
    }
}
