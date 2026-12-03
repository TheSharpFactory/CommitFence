using System.Collections.Generic;
using CF.Analysis.Fixing;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A plain form written for a test: it is there for a kind and changes nothing but white space, so the construct stays.
/// </summary>
internal sealed class WhiteSpacePlainForm : IPlainForm
{
    public WhiteSpacePlainForm(string kind)
    {
        Kind = kind;
    }

    public string Kind { get; }

    public WriteResult WriteWithout(Place place)
    {
        var edits = new List<TextEdit>
        {
            new TextEdit(place.Node.Span.End, 0, " ")
        };

        return WriteResult.Written(edits, new List<string>(), new List<string>(), null);
    }
}