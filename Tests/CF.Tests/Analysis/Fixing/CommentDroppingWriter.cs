using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it puts an empty line where the comment above the statement was, so the comment is lost.
/// </summary>
internal sealed class CommentDroppingWriter : FlagWriter
{
    public CommentDroppingWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var lines = statement.SyntaxTree.GetText().Lines;
        var edits = new List<TextEdit>();

        foreach(var trivia in statement.GetFirstToken().LeadingTrivia)
        {
            if(trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                var line = lines.GetLineFromPosition(trivia.SpanStart);

                edits.Add(new TextEdit(line.Start, line.EndIncludingLineBreak - line.Start, "\n"));
                break;
            }
        }

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}