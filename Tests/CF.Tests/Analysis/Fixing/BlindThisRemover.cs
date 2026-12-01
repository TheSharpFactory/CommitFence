using System.Collections.Generic;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A plain form written for a test: it takes this. off a member access without asking what the name alone would mean.
/// </summary>
internal sealed class BlindThisRemover : IPlainForm, INameRewriting
{
    public string Kind { get; } = "this-access";

    public WriteResult WriteWithout(Place place)
    {
        var access = (MemberAccessExpressionSyntax)place.Node;
        var edits = new List<TextEdit>
        {
            new TextEdit(access.SpanStart, access.Name.SpanStart - access.SpanStart, string.Empty)
        };

        return WriteResult.Written(edits, new List<string>(), new List<string> { "this", "." }, null);
    }
}