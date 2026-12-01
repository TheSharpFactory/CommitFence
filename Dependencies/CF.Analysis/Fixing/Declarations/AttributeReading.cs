using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Reads the attribute lists of a declaration: each list as the text between its brackets, the way the model keeps it.
/// </summary>
internal static class AttributeReading
{
    /// <summary>The text of each attribute list, without the brackets, in the order written; nothing when there are none.</summary>
    /// <param name="lists">The attribute lists of the declaration.</param>
    public static List<string> Read(SyntaxList<AttributeListSyntax> lists)
    {
        if(lists.Count == 0)
            return null;

        var texts = new List<string>();

        foreach(var list in lists)
        {
            var inside = TextSpan.FromBounds(list.OpenBracketToken.Span.End, list.CloseBracketToken.SpanStart);

            texts.Add(SourceTexts.OfSpan(list, inside));
        }

        return texts;
    }
}