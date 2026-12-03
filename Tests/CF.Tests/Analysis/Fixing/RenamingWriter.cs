using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it adds the empty line, and also changes a name that it never declared.
/// </summary>
internal sealed class RenamingWriter : FlagWriter
{
    public RenamingWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var lineStart = statement.SyntaxTree.GetText().Lines.GetLineFromPosition(statement.SpanStart).Start;
        var edits = new List<TextEdit>
        {
            new TextEdit(lineStart, 0, "\n")
        };

        foreach(var token in statement.DescendantTokens())
        {
            if(token.IsKind(SyntaxKind.IdentifierToken))
            {
                edits.Add(new TextEdit(token.SpanStart, token.Span.Length, token.Text + "Renamed"));
                break;
            }
        }

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}