using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    /// <inheritdoc />
    public override void VisitBlock(BlockSyntax node)
    {
        var awaitingAssert = node.Parent is MethodDeclarationSyntax method && StatementProperties.IsTestMethod(method);

        AddStatements(node.Statements, node.OpenBraceToken, awaitingAssert);
        base.VisitBlock(node);
    }

    /// <inheritdoc />
    public override void VisitSwitchSection(SwitchSectionSyntax node)
    {
        AddStatements(node.Statements, node.Labels[node.Labels.Count - 1].GetLastToken(), false);
        base.VisitSwitchSection(node);
    }

    private void AddStatements(SyntaxList<StatementSyntax> statements, SyntaxToken anchor, bool awaitingAssert)
    {
        var previous = (SyntaxNodeOrToken)anchor;
        var openingDeclarations = true;
        var before = _lines.SpanOf(anchor);

        foreach(var statement in statements)
        {
            var includesFirstAssert = awaitingAssert && StatementProperties.ContainsAssert(statement);
            var own = _lines.SpanOf(statement);
            var gap = new SourceSpan(before.EndLine, before.EndColumn, own.StartLine, own.StartColumn);
            var reach = new ArtifactReach(own, new[] { gap }, null);
            var properties = new StatementProperties(statement, previous, openingDeclarations)
                .Create(own, gap, includesFirstAssert && previous.IsNode);

            AddLeaf(StatementType.Name, statement, properties, reach);
            awaitingAssert &= !includesFirstAssert;
            openingDeclarations &= statement is LocalDeclarationStatementSyntax;
            previous = statement;
            before = own;
        }
    }
}