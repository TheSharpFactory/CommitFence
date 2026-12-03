using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Works out what writing documentation at a place does. A declaration with no documentation comment gets a whole one, written
/// by the writers of the model with an empty summary. When completeness is asked for and the comment is there, only what it
/// lacks is added. A comment a person wrote is never changed, and what cannot be placed without doing so is left alone.
/// </summary>
internal static class DocumentationPlans
{
    /// <summary>The plan for the declaration at the place.</summary>
    /// <param name="type">The type of the declaration.</param>
    /// <param name="node">The syntax node of the place.</param>
    /// <param name="complete">True when the comment has to be complete, not only there.</param>
    public static DocumentationPlan Make(DeclarationType type, SyntaxNode node, bool complete)
    {
        if(!type.Accepts(node))
            return DocumentationPlan.Refused(DeclarationReasons.ThisKindCannotBeFixed());

        var site = CommentSite.Of(node);

        if(site.IsEmpty)
            return WholeComment(type, node);

        if(!complete)
            return DocumentationPlan.Nothing();

        return Completion(type, node, site);
    }

    private static DocumentationPlan WholeComment(DeclarationType type, SyntaxNode node)
    {
        var first = node.GetFirstToken();
        var layout = new FileLayout(node.SyntaxTree);

        if(!layout.IsBlank(layout.LineOf(first.SpanStart).Start, first.SpanStart))
            return DocumentationPlan.Refused(DeclarationReasons.DoesNotStartItsLine());

        var read = type.Read(node);

        if(read.Reason != null)
            return DocumentationPlan.Refused(read.Reason);

        var commentReason = type.CommentReason(node);

        if(commentReason != null)
            return DocumentationPlan.Refused(commentReason);

        var lines = type.Comment(node, read.Model).AllLines();

        return DocumentationPlan.Written(CommentEdits.Whole(first, lines, layout), lines, CommentSentences.WholeComment());
    }

    private static DocumentationPlan Completion(DeclarationType type, SyntaxNode node, CommentSite site)
    {
        if(site.InTwoPieces)
            return DocumentationPlan.Refused(DeclarationReasons.CommentInTwoPieces());

        if(site.HasBlock)
            return DocumentationPlan.Refused(DeclarationReasons.BlockComment());

        var elements = CommentElements.Read(site.Pieces);

        if(elements.IsMalformed)
            return DocumentationPlan.Refused(DeclarationReasons.CommentIsNotXml());

        if(elements.HasInheritDoc)
            return DocumentationPlan.Nothing();

        var read = type.Read(node);

        if(read.Reason != null)
            return DocumentationPlan.Refused(read.Reason);

        var gap = CommentGap.Between(type.Comment(node, read.Model), elements);

        if(gap.IsEmpty)
            return DocumentationPlan.Nothing();

        var commentReason = type.CommentReason(node);

        if(commentReason != null)
            return DocumentationPlan.Refused(commentReason);

        var edits = CommentEdits.Completion(site, elements, gap, out var reason);

        if(edits == null)
            return DocumentationPlan.Refused(reason);

        return DocumentationPlan.Written(edits, gap.AllLines(), CommentSentences.Adds(gap));
    }
}