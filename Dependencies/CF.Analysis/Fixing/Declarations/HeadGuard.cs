using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The guard: the declaration, written back unchanged by the writer of the model, must give the tokens of the head the code
/// has, kind and text, in order. When it does not, the reason names the first token that differs.
/// </summary>
internal static class HeadGuard
{
    private static string OpenBracket { get; } = "[";

    private static string CloseBracket { get; } = "]";

    /// <summary>The reason the model does not write the head back as it is, or nothing when it does.</summary>
    /// <param name="found">The tokens of the head in the file.</param>
    /// <param name="written">The tokens of the head as the writer of the model writes them.</param>
    /// <param name="source">The text of the file.</param>
    public static string Check(IReadOnlyList<HeadToken> found, IReadOnlyList<HeadToken> written, SourceText source)
    {
        var common = Math.Min(found.Count, written.Count);

        for(var i = 0; i < common; i++)
        {
            if(!found[i].IsSameAs(written[i]))
                return Differs(found, written, i, source);
        }

        if(found.Count > written.Count)
            return DeclarationReasons.WouldNotWrite(RunText(found, written.Count, found.Count - 1, source));

        if(written.Count > found.Count)
            return DeclarationReasons.WouldWriteMore(written[found.Count].Text);

        return null;
    }

    private static string Differs(IReadOnlyList<HeadToken> found, IReadOnlyList<HeadToken> written, int index, SourceText source)
    {
        var extraEnd = ExtraRunEnd(found, written, index);

        if(extraEnd >= 0)
            return DeclarationReasons.WouldNotWrite(RunText(found, index, FirstElementEnd(found, index, extraEnd), source));

        return DeclarationReasons.WouldWrite(written[index].Text, found[index].Text);
    }

    // When every token the writer writes from the index on is in the code, in order, the code has tokens the writer does not
    // write: the first run of them ends before the token the writer writes next. Nothing when the writer writes something else.
    private static int ExtraRunEnd(IReadOnlyList<HeadToken> found, IReadOnlyList<HeadToken> written, int index)
    {
        var matched = index;
        var runEnd = -1;

        for(var i = index; i < found.Count; i++)
        {
            if(matched < written.Count && found[i].IsSameAs(written[matched]))
            {
                matched++;

                if(runEnd < 0)
                    runEnd = i - 1;
            }
        }

        if(matched < written.Count)
            return -1;

        return runEnd;
    }

    // The run of tokens the code has more is named by its first element: an attribute list when the run starts with one, else the
    // whole run, which is one piece such as a default value.
    private static int FirstElementEnd(IReadOnlyList<HeadToken> found, int first, int runEnd)
    {
        if(string.CompareOrdinal(found[first].Text, OpenBracket) != 0)
            return runEnd;

        var depth = 0;

        for(var i = first; i <= runEnd; i++)
        {
            if(string.CompareOrdinal(found[i].Text, OpenBracket) == 0)
                depth++;

            if(string.CompareOrdinal(found[i].Text, CloseBracket) == 0)
                depth--;

            if(depth == 0)
                return i;
        }

        return runEnd;
    }

    private static string RunText(IReadOnlyList<HeadToken> found, int first, int last, SourceText source)
    {
        return source.ToString(TextSpan.FromBounds(found[first].Start, found[last].End));
    }
}