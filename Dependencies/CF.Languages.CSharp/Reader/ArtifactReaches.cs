using System;
using System.Collections.Generic;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// Works out what each kind of artifact's properties were read from besides the artifact itself, so that a change there
/// counts as touching it.
/// </summary>
/// <remarks>
/// These are the header of the type a method or class is declared in, the documentation comment above it, and the else
/// a nested if follows.
/// </remarks>
internal static class ArtifactReaches
{
    /// <summary>
    /// The reach of an artifact read from its own text alone: its own span and nothing else.
    /// </summary>
    public static ArtifactReach ForNode(SyntaxNode node, SourceLines lines)
    {
        return ArtifactReach.OfSpan(lines.SpanOf(node));
    }

    /// <summary>
    /// The reach of a member declaration: its own span, the header of the type it is declared in and its documentation
    /// zone.
    /// </summary>
    public static ArtifactReach ForMember(MemberDeclarationSyntax node, SourceLines lines)
    {
        var spans = new List<SourceSpan>();
        var header = HeaderOf(DeclarationFacts.ContainingType(node), lines);

        if(header != null)
            spans.Add(header);

        return new ArtifactReach(lines.SpanOf(node), spans, DocumentationZoneOf(node, lines));
    }

    public static ArtifactReach ForMethod(MethodDeclarationSyntax node, SourceLines lines)
    {
        return ForMember(node, lines);
    }

    public static ArtifactReach ForClass(ClassDeclarationSyntax node, SourceLines lines)
    {
        return ForMember(node, lines);
    }

    public static ArtifactReach ForIfStatement(IfStatementSyntax node, SourceLines lines)
    {
        var spans = new List<SourceSpan>();

        if(node.Parent is ElseClauseSyntax elseClause)
            spans.Add(lines.SpanOf(elseClause.ElseKeyword));

        return new ArtifactReach(lines.SpanOf(node), spans, null);
    }

    /// <summary>
    /// From the first modifier (or the keyword) to the name of the type: everything the properties about the containing
    /// type are read from. Nothing when the artifact is not declared in a type.
    /// </summary>
    private static SourceSpan HeaderOf(TypeDeclarationSyntax type, SourceLines lines)
    {
        if(type == null)
            return null;

        var first = type.Modifiers.Count > 0 ? type.Modifiers[0] : type.Keyword;

        return lines.SpanBetween(TextSpan.FromBounds(first.SpanStart, type.Identifier.Span.End));
    }

    /// <summary>
    /// The documentation comments of the declaration, wherever the property reads them from; an empty place directly
    /// above the declaration when it has none.
    /// </summary>
    private static SourceSpan DocumentationZoneOf(MemberDeclarationSyntax node, SourceLines lines)
    {
        var comments = DeclarationFacts.DocumentationComments(node);

        if(comments.Count == 0)
            return lines.EmptyZoneAbove(node);

        var start = comments[0].SpanStart;
        var end = Math.Max(start, comments[comments.Count - 1].Span.End - 1);

        return lines.SpanBetween(TextSpan.FromBounds(start, end));
    }
}