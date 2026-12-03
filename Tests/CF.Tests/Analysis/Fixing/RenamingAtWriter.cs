using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it adds the empty line above every statement, and at the one statement whose text it was
/// given it also changes a name that it never declared.
/// </summary>
internal sealed class RenamingAtWriter : FlagWriter
{
    private readonly string _statementText;

    public RenamingAtWriter(string statementText)
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
        _statementText = statementText;
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var statement = (StatementSyntax)place.Node;
        var lineStart = statement.SyntaxTree.GetText().Lines.GetLineFromPosition(statement.SpanStart).Start;
        var edits = new List<TextEdit>
        {
            new TextEdit(lineStart, 0, "\n")
        };

        if(string.CompareOrdinal(statement.ToString(), _statementText) == 0)
            edits.Add(RenamingOf(statement));

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }

    private static TextEdit RenamingOf(StatementSyntax statement)
    {
        foreach(var token in statement.DescendantTokens())
        {
            if(token.IsKind(SyntaxKind.IdentifierToken))
                return new TextEdit(token.SpanStart, token.Span.Length, token.Text + "Renamed");
        }

        return new TextEdit(statement.SpanStart, 0, string.Empty);
    }
}