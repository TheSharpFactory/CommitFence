using System.Collections.Generic;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the runs of blank lines the SDK reports as IDE2000 in a parsed file.
/// </summary>
/// <remarks>
/// Only an empty line counts: one that holds spaces or tabs ends a run. Each token's leading trivia gives at most one
/// run, so a second run behind the same comment or directive is not reported. Lines inside a literal, a comment or code
/// the compiler leaves out are never line breaks of the trivia. As the SDK does, it reports nothing in a file the parser
/// has an error or a warning for. Each span holds the run's empty lines and nothing of the code around them.
/// </remarks>
internal static class MultipleBlankLines
{
    public static IReadOnlyList<SourceSpan> Find(SyntaxTree tree)
    {
        var runs = new List<SourceSpan>();
        var root = tree.GetRoot();

        // a syntax error, #error or #warning anywhere in the file
        if(root.ContainsDiagnostics)
            return runs;

        var text = tree.GetText();

        foreach(var token in root.DescendantTokens())
        {
            var place = PlaceOf(token.LeadingTrivia);

            if(place >= 0)
                runs.Add(RunAt(text, place));
        }

        return runs;
    }

    /// <summary>
    /// Where the SDK puts its report in this trivia, or -1 when it has none.
    /// </summary>
    private static int PlaceOf(SyntaxTriviaList trivia)
    {
        for(var i = 0; i + 1 < trivia.Count; i++)
        {
            if(!IsLineBreak(trivia[i]) || !IsLineBreak(trivia[i + 1]))
                continue;

            // at the start, or after a directive or documentation comment, two line breaks are enough
            if(i == 0 || trivia[i - 1].HasStructure)
                return trivia[i].SpanStart;

            // otherwise the first line break ends the line before the run
            if(i + 2 < trivia.Count && IsLineBreak(trivia[i + 2]))
                return trivia[i + 1].SpanStart;
        }

        return -1;
    }

    private static bool IsLineBreak(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.EndOfLineTrivia);
    }

    private static SourceSpan RunAt(SourceText text, int place)
    {
        var line = text.Lines.GetLineFromPosition(place);
        var first = line.LineNumber;

        // a documentation comment written with stars leaves the SDK's place at the end of its own last line
        if(place > line.Start)
            first++;

        var last = first;

        while(last + 1 < text.Lines.Count && IsEmptyLine(text, text.Lines[last + 1]))
            last++;

        return new SourceSpan(first + 1, 1, last + 1, 1);
    }

    private static bool IsEmptyLine(SourceText text, TextLine line)
    {
        // the text model ends a file that ends in a line break with an empty line the file does not have
        return line.Start == line.End && line.Start < text.Length;
    }
}