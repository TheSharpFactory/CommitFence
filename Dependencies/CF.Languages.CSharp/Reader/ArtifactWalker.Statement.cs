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
        var method = node.Parent as MethodDeclarationSyntax;

        AddStatements(node.Statements, node.OpenBraceToken, method);
        base.VisitBlock(node);
    }

    /// <inheritdoc />
    public override void VisitSwitchSection(SwitchSectionSyntax node)
    {
        AddStatements(node.Statements, node.Labels[node.Labels.Count - 1].GetLastToken(), null);
        base.VisitSwitchSection(node);
    }

    private void AddStatements(SyntaxList<StatementSyntax> statements, SyntaxToken anchor, MethodDeclarationSyntax method)
    {
        var previous = (SyntaxNodeOrToken)anchor;
        var openingDeclarations = true;
        var startOfBlock = _lines.SpanOf(anchor);
        var before = startOfBlock;
        var awaitingAssert = method != null && StatementProperties.IsTestMethod(method);

        foreach(var statement in statements)
        {
            var includesFirstAssert = awaitingAssert && StatementProperties.ContainsAssert(statement);
            var own = _lines.SpanOf(statement);
            var gap = new SourceSpan(before.EndLine, before.EndColumn, own.StartLine, own.StartColumn);
            var firstAssert = includesFirstAssert && previous.IsNode;
            var dependencyStart = before;

            // Include the brace or label to cover a deletion just before the first surviving declaration.
            if(openingDeclarations && previous.IsNode)
                dependencyStart = startOfBlock;
            if(firstAssert && method != null)
                dependencyStart = _lines.SpanOf(method);

            var dependency = new SourceSpan(dependencyStart.StartLine, dependencyStart.StartColumn, own.StartLine, own.StartColumn);
            var reach = new ArtifactReach(own, new SourceSpan[] { dependency }, null);
            var properties = new StatementProperties(statement, previous, openingDeclarations).Create(own, gap, firstAssert);

            AddLeaf(StatementType.Name, statement, properties, reach);
            awaitingAssert &= !includesFirstAssert;
            openingDeclarations &= statement is LocalDeclarationStatementSyntax;
            previous = statement;
            before = own;
        }
    }
}