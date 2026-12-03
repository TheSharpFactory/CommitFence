using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it adds the empty line above a statement, and when it is asked a second time on the same
/// walked text it also changes a name that it never declared. Any one place alone is written well; two together are not.
/// </summary>
internal sealed class CrowdedRenamingWriter : FlagWriter
{
    private readonly Dictionary<SyntaxTree, int> _asked = new Dictionary<SyntaxTree, int>();

    public CrowdedRenamingWriter()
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

        if(CountAsked(statement.SyntaxTree) > 1)
            edits.Add(RenamingOf(statement));

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }

    private int CountAsked(SyntaxTree tree)
    {
        _asked.TryGetValue(tree, out var count);

        count++;
        _asked[tree] = count;

        return count;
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