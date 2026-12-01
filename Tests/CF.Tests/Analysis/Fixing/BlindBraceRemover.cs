using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it takes the braces off the body of an if without looking at what an else would then do.
/// </summary>
internal sealed class BlindBraceRemover : FlagWriter
{
    public BlindBraceRemover()
        : base(CSharpNames.IfStatement, CSharpNames.Braces)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var block = (BlockSyntax)((IfStatementSyntax)place.Node).Statement;
        var edits = new List<TextEdit>
        {
            new TextEdit(block.OpenBraceToken.SpanStart, 1, string.Empty),
            new TextEdit(block.CloseBraceToken.SpanStart, 1, string.Empty)
        };

        return WriteResult.Written(edits, new List<string>(), new List<string> { "{", "}" }, null);
    }
}