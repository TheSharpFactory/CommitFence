using System;
using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it is asked for an empty line and changes the line ending inside a string of the file from
/// a carriage return and line feed to a line feed. It looks at every string of the file.
/// </summary>
internal sealed class StringEndingWriter : FlagWriter
{
    public StringEndingWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var edits = new List<TextEdit>();

        foreach(var token in statement.SyntaxTree.GetRoot().DescendantTokens())
        {
            var at = token.Text.AsSpan().IndexOf("\r\n".AsSpan());

            if(at >= 0)
            {
                edits.Add(new TextEdit(token.SpanStart + at, 2, "\n"));
                break;
            }
        }

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}