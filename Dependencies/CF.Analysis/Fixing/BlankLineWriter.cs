using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes whether an empty line stands above a statement: adds one above the statement and the comments that belong to it, or
/// takes away the empty lines between the statement and what comes before.
/// </summary>
internal sealed class BlankLineWriter : FlagWriter
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    public BlankLineWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    /// <inheritdoc />
    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = place.Node as StatementSyntax;

        if(statement == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        var layout = new FileLayout(statement.SyntaxTree);
        var first = statement.GetFirstToken();

        if(!layout.IsBlank(layout.LineOf(first.SpanStart).Start, first.SpanStart))
            return WriteResult.Refused(WriterReasons.StatementDoesNotStartItsLine());

        if(flag)
            return Add(layout, first);

        return TakeAway(layout, first);
    }

    // One empty line goes above the first comment that belongs to the statement, or above the statement.
    private static WriteResult Add(FileLayout layout, SyntaxToken first)
    {
        var position = layout.LineOf(first.SpanStart).Start;

        foreach(var trivia in first.LeadingTrivia)
        {
            if(!trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                position = layout.LineOf(trivia.SpanStart).Start;
                break;
            }
        }

        var before = position > 0 ? position - 1 : 0;
        var edits = new List<TextEdit>
        {
            new TextEdit(position, 0, layout.EndingAfter(before))
        };

        return WriteResult.Written(edits, NoTokens, NoTokens, null);
    }

    // Each line that holds only white space, among the lines between the statement and what comes before, goes.
    private static WriteResult TakeAway(FileLayout layout, SyntaxToken first)
    {
        var edits = new List<TextEdit>();
        var blankFrom = first.FullSpan.Start;

        foreach(var trivia in first.LeadingTrivia)
        {
            if(trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                var line = layout.LineOf(trivia.SpanStart);

                if(blankFrom <= line.Start)
                    AddLine(edits, line);
            }

            if(!trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                blankFrom = trivia.Span.End;
        }

        if(edits.Count == 0)
            return WriteResult.Refused(WriterReasons.NoEmptyLineToTakeAway());

        return WriteResult.Written(edits, NoTokens, NoTokens, null);
    }

    // A line that follows the one before it joins it, so that the changes do not touch.
    private static void AddLine(List<TextEdit> edits, TextLine line)
    {
        var length = line.EndIncludingLineBreak - line.Start;

        if(edits.Count > 0 && edits[edits.Count - 1].End == line.Start)
        {
            var previous = edits[edits.Count - 1];

            edits[edits.Count - 1] = new TextEdit(previous.Start, previous.Length + length, string.Empty);

            return;
        }

        edits.Add(new TextEdit(line.Start, length, string.Empty));
    }
}