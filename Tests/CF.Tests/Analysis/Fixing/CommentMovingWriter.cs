using System;
using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it puts an empty line above the statement, and moves the comment that stood above the first
/// statement of the method to the line below the statement, keeping its characters.
/// </summary>
internal sealed class CommentMovingWriter : FlagWriter
{
    private static string Comment { get; } = "        // step 1\n";

    public CommentMovingWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var commentStart = place.Text.AsSpan().IndexOf(Comment.AsSpan());
        var lineStart = statement.SyntaxTree.GetText().Lines.GetLineFromPosition(statement.SpanStart).Start;
        var edits = new List<TextEdit>
        {
            new TextEdit(commentStart, Comment.Length, string.Empty),
            new TextEdit(lineStart, 0, "\n"),
            new TextEdit(statement.Span.End, 0, "\n        // step 1")
        };

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}