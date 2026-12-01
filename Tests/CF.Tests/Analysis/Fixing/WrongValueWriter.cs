using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it is asked for an empty line and writes a space at the end of the statement, which gives the
/// property no other value.
/// </summary>
internal sealed class WrongValueWriter : FlagWriter
{
    public WrongValueWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var edits = new List<TextEdit>
        {
            new TextEdit(statement.Span.End, 0, " ")
        };

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}