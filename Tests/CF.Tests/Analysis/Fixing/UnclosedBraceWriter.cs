using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it opens a brace after the condition of an if statement and never closes it, so the text it
/// leaves does not parse. It writes over the whole body, so it touches the writes of the if statements inside.
/// </summary>
internal sealed class UnclosedBraceWriter : FlagWriter
{
    public UnclosedBraceWriter()
        : base(CSharpNames.IfStatement, CSharpNames.Braces)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (IfStatementSyntax)place.Node;
        var start = statement.CloseParenToken.Span.End;
        var edits = new List<TextEdit>
        {
            new TextEdit(start, statement.Statement.Span.End - start, " {" + statement.Statement.ToFullString())
        };

        return WriteResult.Written(edits, new List<string> { "{" }, new List<string>(), null);
    }
}