using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitForStatement(ForStatementSyntax node)
    {
        VisitLoop(node);
        base.VisitForStatement(node);
        _parents.Pop();
    }

    public override void VisitForEachStatement(ForEachStatementSyntax node)
    {
        VisitLoop(node);
        base.VisitForEachStatement(node);
        _parents.Pop();
    }

    public override void VisitForEachVariableStatement(ForEachVariableStatementSyntax node)
    {
        VisitLoop(node);
        base.VisitForEachVariableStatement(node);
        _parents.Pop();
    }

    public override void VisitWhileStatement(WhileStatementSyntax node)
    {
        VisitLoop(node);
        base.VisitWhileStatement(node);
        _parents.Pop();
    }

    public override void VisitDoStatement(DoStatementSyntax node)
    {
        VisitLoop(node);
        base.VisitDoStatement(node);
        _parents.Pop();
    }

    private void VisitLoop(StatementSyntax node)
    {
        Enter(LoopType.Loop, node, LoopProperties.Create(node, _lines), ArtifactReaches.ForNode(node, _lines));
    }
}