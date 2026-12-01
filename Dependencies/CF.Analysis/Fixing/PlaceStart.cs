using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// Where a place starts in the text after a fix. A fix that takes out the first token of a declaration, or puts one in at its
/// start, leaves the position the place moved to in white space or in a comment: the place starts at the next token.
/// </summary>
internal static class PlaceStart
{
    /// <summary>
    /// The position taken forward over white space and comments to the next token; the position itself when a token starts there
    /// or the position is inside one.
    /// </summary>
    /// <param name="tree">The syntax tree of the text.</param>
    /// <param name="position">The position the place moved to.</param>
    public static int NextToken(SyntaxTree tree, int position)
    {
        var root = tree.GetRoot();

        if(position < 0 || position > root.FullSpan.End)
            return position;

        var token = root.FindToken(position);

        if(token.SpanStart >= position || token.Span.End > position)
            return Math.Max(position, token.SpanStart);

        var next = token.GetNextToken();

        if(next.IsKind(SyntaxKind.None))
            return position;

        return next.SpanStart;
    }
}