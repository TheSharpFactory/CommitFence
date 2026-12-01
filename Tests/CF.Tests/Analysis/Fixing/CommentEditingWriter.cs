using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it is asked for an empty line and changes one character inside the comment above the statement.
/// </summary>
internal sealed class CommentEditingWriter : FlagWriter
{
    public CommentEditingWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var edits = new List<TextEdit>();

        foreach(var trivia in statement.GetFirstToken().LeadingTrivia)
        {
            if(trivia.ToString()[0] == '/')
            {
                edits.Add(new TextEdit(trivia.SpanStart + 3, 1, "#"));
                break;
            }
        }

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}