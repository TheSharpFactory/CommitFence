using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it says it adds an empty line and writes a brace that leaves the text unable to parse.
/// </summary>
internal sealed class BreakingSyntaxWriter : FlagWriter
{
    public BreakingSyntaxWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var edits = new List<TextEdit>
        {
            new TextEdit(statement.SpanStart, 0, "}")
        };

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}