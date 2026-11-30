using CF.Analysis.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

internal sealed partial class ArtifactWalker
{
    /// <inheritdoc />
    public override void VisitSwitchStatement(SwitchStatementSyntax node)
    {
        Enter(SwitchStatementType.Name, node, WithGoverningKind(SwitchStatementProperties.Create(node), node), ArtifactReaches.ForNode(node, _lines));
        base.VisitSwitchStatement(node);
        _parents.Pop();
    }
}