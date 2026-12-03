using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Places lines of documentation in the text of the file by their layout and nowhere else: each line takes the white space
/// of the line it stands beside, tabs included, and that line's own line ending. Nothing that is there is changed.
/// </summary>
internal static class CommentEdits
{
    /// <summary>The change that writes a whole comment right above the first token of a declaration, each line on a line of its own.</summary>
    /// <param name="first">The first token of the declaration, which is the first of its line.</param>
    /// <param name="lines">The lines of the comment.</param>
    /// <param name="layout">How the file is laid out.</param>
    public static List<TextEdit> Whole(SyntaxToken first, IReadOnlyList<string> lines, FileLayout layout)
    {
        var indent = layout.IndentOf(first.SpanStart);
        var ending = layout.EndingAfter(first.SpanStart);
        var text = new StringBuilder();

        foreach(var line in lines)
        {
            text.Append(line).Append(ending).Append(indent);
        }

        return new List<TextEdit> { new TextEdit(first.SpanStart, 0, text.ToString()) };
    }

    /// <summary>
    /// The changes that add what a comment lacks: the summary at its top, the typeparam and param elements right before its first
    /// returns element, else at its end, and the returns at its end.
    /// </summary>
    /// <param name="site">Where the comment stands.</param>
    /// <param name="elements">The elements the comment has.</param>
    /// <param name="gap">What the comment lacks.</param>
    /// <param name="reason">The reason the changes cannot be placed; nothing when they were.</param>
    public static List<TextEdit> Completion(CommentSite site, CommentElements elements, CommentGap gap, out string reason)
    {
        reason = null;

        var tree = site.Pieces[0].SyntaxTree;
        var layout = new FileLayout(tree);
        var middle = gap.MiddleLines();
        var top = new List<string>(gap.SummaryLines);
        var beforeReturns = new List<string>();
        var atEnd = new List<string>();
        var topPosition = site.Pieces[0].FullSpan.Start;
        var returnsPosition = ReturnsPosition(tree.GetText(), layout, elements);

        if(returnsPosition >= 0)
        {
            beforeReturns.AddRange(middle);
        }
        else
        {
            atEnd.AddRange(middle);
        }

        atEnd.AddRange(gap.Returns);

        if(returnsPosition == topPosition)
        {
            top.AddRange(beforeReturns);
            beforeReturns.Clear();
        }

        var edits = new List<TextEdit>();

        var last = site.Pieces[site.Pieces.Count - 1];

        if(!AddAbove(edits, layout, topPosition, top) || !AddAbove(edits, layout, returnsPosition, beforeReturns) || !AddAtEnd(edits, layout, last, atEnd))
        {
            reason = DeclarationReasons.CommentDoesNotStartItsLine();

            return null;
        }

        return edits;
    }

    // Where the line of the first returns element starts its comment: the position of its three slashes, when nothing but them
    // and white space stands before the element on that line; else nowhere.
    private static int ReturnsPosition(SourceText text, FileLayout layout, CommentElements elements)
    {
        if(!elements.HasReturns)
            return -1;

        var line = layout.LineOf(elements.ReturnsStart);
        var start = layout.ForwardOverBlanks(line.Start, line.End);
        var mark = DocumentationMark.Line;

        if(start + mark.Length > text.Length || string.CompareOrdinal(text.ToString(TextSpan.FromBounds(start, start + mark.Length)), mark) != 0)
            return -1;

        if(!layout.IsBlank(start + mark.Length, elements.ReturnsStart))
            return -1;

        return start;
    }

    // The lines go right before the three slashes at the position, each line followed by the ending and the white space the line has.
    private static bool AddAbove(List<TextEdit> edits, FileLayout layout, int position, List<string> lines)
    {
        if(lines.Count == 0)
            return true;

        if(!layout.IsBlank(layout.LineOf(position).Start, position))
            return false;

        var indent = layout.IndentOf(position);
        var ending = layout.EndingAfter(position);
        var text = new StringBuilder();

        foreach(var line in lines)
        {
            text.Append(line).Append(ending).Append(indent);
        }

        edits.Add(new TextEdit(position, 0, text.ToString()));

        return true;
    }

    // The lines go after the last line of the comment, before its line ending: each is an ending, the white space and the line. They
    // take the white space of that line, so the comment has to start it, as above.
    private static bool AddAtEnd(List<TextEdit> edits, FileLayout layout, SyntaxTrivia last, List<string> lines)
    {
        if(lines.Count == 0)
            return true;

        if(!layout.IsBlank(layout.LineOf(last.FullSpan.Start).Start, last.FullSpan.Start))
            return false;

        var lastLine = layout.LineOf(last.FullSpan.End - 1);
        var indent = layout.IndentOf(lastLine.Start);
        var ending = layout.EndingAfter(lastLine.Start);
        var text = new StringBuilder();

        foreach(var line in lines)
        {
            text.Append(ending).Append(indent).Append(line);
        }

        edits.Add(new TextEdit(lastLine.End, 0, text.ToString()));

        return true;
    }
}