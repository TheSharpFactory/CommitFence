using System;
using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Reader;

internal sealed partial class ArtifactWalker
{
    /// <inheritdoc/>
    public override void VisitConditionalAccessExpression(ConditionalAccessExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.ConditionalAccessExpression))
            AddConstruct(node, ConstructKinds.ConditionalAccess);

        base.VisitConditionalAccessExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.CoalesceExpression))
            AddConstruct(node, ConstructKinds.Coalesce);

        if(IsNullComparison(node))
            AddConstruct(node, ConstructKinds.NullComparison);

        base.VisitBinaryExpression(node);
    }

    /// <summary>A == or != with the null literal on either side.</summary>
    private static bool IsNullComparison(BinaryExpressionSyntax node)
    {
        if(!node.IsKind(SyntaxKind.EqualsExpression) && !node.IsKind(SyntaxKind.NotEqualsExpression))
            return false;

        return node.Left.IsKind(SyntaxKind.NullLiteralExpression) || node.Right.IsKind(SyntaxKind.NullLiteralExpression);
    }

    /// <inheritdoc/>
    public override void VisitAssignmentExpression(AssignmentExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.CoalesceAssignmentExpression))
            AddConstruct(node, ConstructKinds.CoalesceAssignment);

        base.VisitAssignmentExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitThrowExpression(ThrowExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.ThrowExpression))
            AddConstruct(node, ConstructKinds.ThrowExpression);

        base.VisitThrowExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitSwitchExpression(SwitchExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.SwitchExpression))
            AddConstruct(node, ConstructKinds.SwitchExpression);

        base.VisitSwitchExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitRecursivePattern(RecursivePatternSyntax node)
    {
        if(node.IsKind(SyntaxKind.RecursivePattern))
            AddConstruct(node, ConstructKinds.RecursivePattern);

        base.VisitRecursivePattern(node);
    }

    /// <inheritdoc/>
    public override void VisitRelationalPattern(RelationalPatternSyntax node)
    {
        if(node.IsKind(SyntaxKind.RelationalPattern))
            AddConstruct(node, ConstructKinds.RelationalPattern);

        base.VisitRelationalPattern(node);
    }

    /// <inheritdoc/>
    public override void VisitUnaryPattern(UnaryPatternSyntax node)
    {
        if(node.IsKind(SyntaxKind.NotPattern))
            AddConstruct(node, ConstructKinds.NotPattern);

        base.VisitUnaryPattern(node);
    }

    /// <inheritdoc/>
    public override void VisitBinaryPattern(BinaryPatternSyntax node)
    {
        if(node.IsKind(SyntaxKind.AndPattern))
            AddConstruct(node, ConstructKinds.AndPattern);

        if(node.IsKind(SyntaxKind.OrPattern))
            AddConstruct(node, ConstructKinds.OrPattern);

        base.VisitBinaryPattern(node);
    }

    /// <inheritdoc/>
    public override void VisitListPattern(ListPatternSyntax node)
    {
        if(node.IsKind(SyntaxKind.ListPattern))
            AddConstruct(node, ConstructKinds.ListPattern);

        base.VisitListPattern(node);
    }

    /// <inheritdoc/>
    public override void VisitConstantPattern(ConstantPatternSyntax node)
    {
        if(node.Parent is IsPatternExpressionSyntax)
            AddConstruct(node, ConstructKinds.ConstantPattern);

        base.VisitConstantPattern(node);
    }

    /// <inheritdoc/>
    public override void VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.IndexExpression))
            AddConstruct(node, ConstructKinds.IndexFromEnd);

        base.VisitPrefixUnaryExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitRangeExpression(RangeExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.RangeExpression))
            AddConstruct(node, ConstructKinds.Range);

        base.VisitRangeExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.SimpleLambdaExpression))
            AddConstruct(node, ConstructKinds.Lambda);

        base.VisitSimpleLambdaExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.ParenthesizedLambdaExpression))
            AddConstruct(node, ConstructKinds.Lambda);

        base.VisitParenthesizedLambdaExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitAnonymousMethodExpression(AnonymousMethodExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.AnonymousMethodExpression))
            AddConstruct(node, ConstructKinds.AnonymousMethod);

        base.VisitAnonymousMethodExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        if(node.IsKind(SyntaxKind.LocalFunctionStatement))
            AddConstruct(node, ConstructKinds.LocalFunction);

        base.VisitLocalFunctionStatement(node);
    }

    /// <inheritdoc/>
    public override void VisitQueryExpression(QueryExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.QueryExpression))
            AddConstruct(node, ConstructKinds.QueryExpression);

        base.VisitQueryExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitImplicitObjectCreationExpression(ImplicitObjectCreationExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.ImplicitObjectCreationExpression))
            AddConstruct(node, ConstructKinds.TargetTypedNew);

        base.VisitImplicitObjectCreationExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitCollectionExpression(CollectionExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.CollectionExpression))
            AddConstruct(node, ConstructKinds.CollectionExpression);

        base.VisitCollectionExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitParameterList(ParameterListSyntax node)
    {
        if(node.Parent is TypeDeclarationSyntax && !node.Parent.IsKind(SyntaxKind.ExtensionBlockDeclaration))
            AddConstruct(node, ConstructKinds.PrimaryConstructor);

        base.VisitParameterList(node);
    }

    /// <inheritdoc/>
    public override void VisitLocalDeclarationStatement(LocalDeclarationStatementSyntax node)
    {
        if(node.UsingKeyword.IsKind(SyntaxKind.UsingKeyword))
            AddConstruct(node, ConstructKinds.UsingDeclaration);

        if(node.Declaration.Variables.Count > 1)
            AddConstruct(node, ConstructKinds.MultipleVariables);

        base.VisitLocalDeclarationStatement(node);
    }

    /// <inheritdoc/>
    public override void VisitTupleType(TupleTypeSyntax node)
    {
        if(node.IsKind(SyntaxKind.TupleType))
            AddConstruct(node, ConstructKinds.TupleType);

        base.VisitTupleType(node);
    }

    /// <inheritdoc/>
    public override void VisitTupleExpression(TupleExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.TupleExpression))
            AddConstruct(node, ConstructKinds.TupleLiteral);

        base.VisitTupleExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitParenthesizedVariableDesignation(ParenthesizedVariableDesignationSyntax node)
    {
        if(node.IsKind(SyntaxKind.ParenthesizedVariableDesignation))
            AddConstruct(node, ConstructKinds.Deconstruction);

        base.VisitParenthesizedVariableDesignation(node);
    }

    /// <inheritdoc/>
    public override void VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
    {
        if(node.Expression.IsKind(SyntaxKind.ThisExpression))
            AddConstruct(node, ConstructKinds.ThisAccess);

        base.VisitMemberAccessExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitPostfixUnaryExpression(PostfixUnaryExpressionSyntax node)
    {
        if(node.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            AddConstruct(node, ConstructKinds.NullForgiving);

        base.VisitPostfixUnaryExpression(node);
    }

    /// <inheritdoc/>
    public override void VisitAttributeList(AttributeListSyntax node)
    {
        if(node.Parent is MemberDeclarationSyntax || node.Parent is AccessorDeclarationSyntax)
            AddAttributeConstructs(node);

        base.VisitAttributeList(node);
    }

    /// <summary>Reads nullable directives without walking structured trivia unrelated to directives.</summary>
    private partial void VisitDirectives(CompilationUnitSyntax node)
    {
        foreach(var trivia in node.DescendantTrivia(descendIntoChildren: ContainsDirectives))
        {
            if(trivia.IsKind(SyntaxKind.NullableDirectiveTrivia) && trivia.GetStructure() is NullableDirectiveTriviaSyntax directive)
                AddConstruct(directive, ConstructKinds.NullableDirective);
        }
    }

    /// <summary>Skips subtrees that cannot contain a directive.</summary>
    private static bool ContainsDirectives(SyntaxNode node)
    {
        return node.ContainsDirectives;
    }

    /// <summary>Reports attribute layout at the attribute list, where the layout can be corrected.</summary>
    private void AddAttributeConstructs(AttributeListSyntax node)
    {
        var nextToken = node.CloseBracketToken.GetNextToken();

        if(nextToken.RawKind == 0)
            return;

        if(_lines.TokensFitOnOneLine(node.CloseBracketToken, nextToken))
            AddConstruct(node, ConstructKinds.InlineAttribute);

        if(node.Parent is MemberDeclarationSyntax)
            AddDocumentationBelowAttribute(node, nextToken);
    }

    /// <summary>Reports the misplaced documentation at the attribute and includes the comment in changed-line checks.</summary>
    private void AddDocumentationBelowAttribute(AttributeListSyntax node, SyntaxToken token)
    {
        var comments = new List<SourceSpan>();

        foreach(var trivia in token.LeadingTrivia)
        {
            if(!trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                continue;

            var span = trivia.Span;
            var end = Math.Max(span.Start, span.End - 1);

            comments.Add(_lines.SpanBetween(TextSpan.FromBounds(span.Start, end)));
        }

        if(comments.Count == 0)
            return;

        var reach = new ArtifactReach(_lines.SpanOf(node), comments, null);

        AddConstruct(node, ConstructKinds.DocBelowAttribute, reach);
    }

    /// <summary>Adds one construct covering the span of the syntax that triggered it.</summary>
    private void AddConstruct(SyntaxNode node, string kind)
    {
        AddConstruct(node, kind, ArtifactReaches.ForNode(node, _lines));
    }

    /// <summary>Adds a construct with any additional syntax it depends on during changed-line review.</summary>
    private void AddConstruct(SyntaxNode node, string kind, ArtifactReach reach)
    {
        var properties = new PropertyList()
            .Syntax(ConstructType.Kind, kind)
            .Syntax(CSharpNames.Lines, reach.Own.EndLine - reach.Own.StartLine + 1);

        AddConstructMeaning(properties, node, kind);
        AddLeaf(ConstructType.Name, node, properties.ToList(), reach);
    }
}